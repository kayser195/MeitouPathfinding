using System.Diagnostics;
using System.Numerics;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Network;
using Meitou.Simulation.Population;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The host's hazard-layer settings for the world (2.1.0): hostile towns and their factor, acid water and its factor, the cap, the pre-test's
/// margin, and whether player towns count. <see cref="Vanilla"/> (both off) leaves every search as the game's.
/// </summary>
readonly record struct HazardTuning(bool Towns, float Town, bool Acid, float AcidFactor, float Cap, float Margin, bool PlayerTowns)
{
    /// <summary>The layer off.</summary>
    public static HazardTuning Vanilla => default;

    /// <summary>Whether the layer does anything.</summary>
    public bool On => Towns || Acid;

    /// <summary>The hazard tuning of <paramref name="s"/>.</summary>
    public static HazardTuning From(PathfindingSettings s) => new(s.AvoidHostileTowns, s.HostileTownFactor, s.AvoidAcidWater, s.AcidWaterFactor,
        s.HazardCostCap, s.HazardMargin, s.PlayerOutpostsHostile);

    /// <summary>The engine's settings record for this tuning.</summary>
    public HazardSettings Settings => !On ? HazardSettings.Off : new(true, Towns, Acid, Town, AcidFactor, Cap, Margin, PlayerTowns);

    /// <summary>The tuning in words.</summary>
    public string Describe() => !On ? "hostile towns and acid water off"
        : (Towns ? "hostile towns x" + BodyTuning.Num(Town) : "hostile towns off") + ", " + (Acid ? "acid water x" + BodyTuning.Num(AcidFactor) : "acid water off")
          + ", cap " + (Cap > 0 ? BodyTuning.Num(Cap) : "none") + ", margin " + BodyTuning.Num(Margin) + (PlayerTowns ? ", player towns count" : "");
}

/// <summary>
/// The host's hazard settings as a networked command (docs/modding.md "Networked commands"), applied by <see cref="HazardSystem"/> on every
/// machine that runs the world. A command of its own, so the route and walker commands and the worlds of 2.0.0 are unchanged.
/// </summary>
sealed record HazardTuningCommand(HazardTuning Tuning) : SimCommand;

/// <summary>Writes <see cref="HazardTuningCommand"/> for the wire and reads it back.</summary>
sealed class HazardTuningCodec : ICommandCodec<HazardTuningCommand>
{
    /// <inheritdoc/>
    public void Write(BinaryWriter writer, HazardTuningCommand command)
    {
        var t = command.Tuning;
        writer.Write(t.Towns);
        writer.Write(t.Town);
        writer.Write(t.Acid);
        writer.Write(t.AcidFactor);
        writer.Write(t.Cap);
        writer.Write(t.Margin);
        writer.Write(t.PlayerTowns);
    }

    /// <inheritdoc/>
    public HazardTuningCommand Read(BinaryReader reader, long tick) =>
        new(new HazardTuning(reader.ReadBoolean(), reader.ReadSingle(), reader.ReadBoolean(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadBoolean())) { Tick = tick };
}

/// <summary>
/// The host's side of the hazard settings: once a frame, sends the settings' <see cref="HazardTuning"/> when it changed or a new world became
/// ready (the same world count as the route link). The world applies only the host's (seat 0).
/// </summary>
sealed class HazardLink(PathfindingSettings settings, WorldCounter worlds, Action<SimCommand> enqueue, Func<long> tick)
{
    int _sentFor = -1;
    HazardTuning? _sent;

    /// <summary>The tuning the running world was sent, or null when none was.</summary>
    public HazardTuning? Sent => _sent;

    /// <summary>Whether a world takes a command received from another machine: only the host's.</summary>
    public static bool Allow(World world, HazardTuningCommand command) => command.Seat == 0;

    /// <summary>Once a frame: sends the tuning when it changed or a world became ready since the last. True when it sent.</summary>
    public bool Frame(ModFrame frame) => Frame(frame.TitleOpen);

    /// <summary><see cref="Frame(ModFrame)"/> without the frame view (the tests' host).</summary>
    public bool Frame(bool titleOpen)
    {
        if (titleOpen)
        {
            _sent = null;
            return false;
        }

        var wanted = HazardTuning.From(settings);
        int world = worlds.Value;
        if (world == _sentFor && wanted == _sent) return false;

        enqueue(new HazardTuningCommand(wanted) { Tick = tick() });
        _sentFor = world;
        _sent = wanted;
        return true;
    }
}

/// <summary>
/// The hazard layer's world side: takes the host's <see cref="HazardTuning"/> in the inputs phase and, in the serial slow-world phase, makes the
/// immutable snapshot the path threads read (<see cref="HazardSnapshot"/>: who is hostile to which site now, and every character's class) and
/// publishes it for the world's path service. The snapshot is made again when the tuning, a relation, a site's owner, a character's faction,
/// squad or player flag, or (player towns counting) the player's buildings change, and every <see cref="Refresh"/> ticks. Adds the tuning to
/// the state hash while the layer is on (nothing while off, so a world hashes as with 2.0.0). Until the host's first command a world runs without
/// the layer.
/// </summary>
sealed class HazardSystem(PopulationData data) : IWorldReady, IStateHashed
{
    /// <summary>Ticks between two snapshots made without a change seen (ten seconds at 30 Hz).</summary>
    public const int Refresh = 300;

    HazardTuning _tuning = HazardTuning.Vanilla;
    World? _world;
    PathService? _paths;
    HazardGeometry? _geometry;
    WeatherData? _weather;
    bool _dirty;
    long _builtTick = long.MinValue, _relations = -1, _buildings = -1;
    int[] _siteFactions = [];
    int _characters;

    /// <summary>The snapshot published last, or null (layer off, or no world yet).</summary>
    public HazardSnapshot? Published { get; private set; }

    /// <summary>The tuning in force.</summary>
    public HazardTuning Tuning => _tuning;

    /// <inheritdoc/>
    public void Ready(World world, bool fromSave)
    {
        _world = world;
        _paths = world.Systems.OfType<MovementSystem>().FirstOrDefault()?.Paths;
        _tuning = HazardTuning.Vanilla;
        _geometry = null;
        Publish(null, 0);
    }

    /// <summary>Takes the last hazard command of the tick.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _world = world;
        if (commands.OfType<HazardTuningCommand>().LastOrDefault() is not { } command || command.Tuning == _tuning) return;
        _tuning = command.Tuning;
        _dirty = true;
    }

    /// <summary>Makes and publishes the snapshot when something it holds changed, or every <see cref="Refresh"/> ticks.</summary>
    public void SlowWorld(World world)
    {
        _world = world;
        _paths ??= world.Systems.OfType<MovementSystem>().FirstOrDefault()?.Paths;
        if (!_tuning.On || !HazardLayer.Running)
        {
            if (Published is not null || _dirty) Publish(null, 0);
            _dirty = false;
            return;
        }
        if (!_dirty && world.Tick - _builtTick < Refresh && !Changed(world)) return;
        Build(world);
    }

    /// <summary>Whether a relation, a site's owner, a character's class or (player towns counting) the player's buildings changed since the last snapshot.</summary>
    bool Changed(World world)
    {
        if (data.Relations.Changes != _relations) return true;
        if (_tuning.PlayerTowns && world.Buildings.Revision != _buildings) return true;
        var sites = data.SiteFactions;
        if (sites.Count != _siteFactions.Length) return true;
        for (int i = 0; i < _siteFactions.Length; i++)
            if (sites[i] != _siteFactions[i]) return true;
        return CharacterSignature(world) != _characters;
    }

    /// <summary>A hash of every character's faction, squad, player flag and life: a spawn, death, recruitment or a player taking one over changes it.</summary>
    static int CharacterSignature(World world)
    {
        var table = world.Characters;
        var h = new HashCode();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } c) continue;
            h.Add(slot);
            h.Add(c.Faction);
            h.Add(c.SquadId);
            h.Add(c.IsPlayer);
        }
        return h.ToHashCode();
    }

    void Build(World world)
    {
        long t0 = Stopwatch.GetTimestamp();
        try
        {
            _weather ??= WeatherDataReader.Read(data.Db);
            var towns = new List<(int, Vector3, float)>();
            var owners = new Dictionary<int, int>();
            if (_tuning.PlayerTowns)
                foreach (var t in world.Buildings.Towns)
                    if (!t.Twin)
                    {
                        towns.Add((t.Number, t.Position, t.Radius));
                        owners[t.Number] = t.Owner;
                    }
            _geometry = HazardGeometry.From(data, data.Biomes, _weather, towns, _geometry);
            var snapshot = HazardSnapshot.Build(world, data, _geometry, _tuning.Settings, owners);
            _relations = data.Relations.Changes;
            _buildings = world.Buildings.Revision;
            _siteFactions = [.. data.SiteFactions];
            _characters = CharacterSignature(world);
            _builtTick = world.Tick;
            _dirty = false;
            Publish(snapshot, Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
        }
        catch (Exception e)
        {
            _dirty = false;
            _builtTick = world.Tick;
            HazardLayer.Fault("the hostility snapshot", e);
            Publish(null, 0);
        }
    }

    void Publish(HazardSnapshot? snapshot, double ms)
    {
        Published = snapshot;
        if (_paths is { } paths) HazardLayer.Publish(paths, snapshot, ms);
    }

    /// <inheritdoc/>
    public void Hash(ref StateHasher hasher)
    {
        if (!_tuning.On) return;
        hasher.Add(_tuning.Towns);
        hasher.Add(_tuning.Town);
        hasher.Add(_tuning.Acid);
        hasher.Add(_tuning.AcidFactor);
        hasher.Add(_tuning.Cap);
        hasher.Add(_tuning.Margin);
        hasher.Add(_tuning.PlayerTowns);
    }
}
