using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The host's walker-fix switches for the world (1.3.0, docs/modding.md "Networked commands"), applied by <see cref="WalkerSystem"/> on every
/// machine that runs the world. A command of its own, so the route tuning's command and the worlds of 1.2.2 are unchanged.
/// </summary>
sealed record WalkerTuningCommand(WalkerTuning Tuning) : SimCommand;

/// <summary>Writes <see cref="WalkerTuningCommand"/> for the wire and reads it back.</summary>
sealed class WalkerTuningCodec : ICommandCodec<WalkerTuningCommand>
{
    /// <inheritdoc/>
    public void Write(BinaryWriter writer, WalkerTuningCommand command)
    {
        var t = command.Tuning;
        writer.Write(t.BackOff);
        writer.Write(t.Recover);
        writer.Write(t.LongSteps);
        writer.Write(t.FloorBand);
    }

    /// <inheritdoc/>
    public WalkerTuningCommand Read(BinaryReader reader, long tick) =>
        new(new WalkerTuning(reader.ReadBoolean(), reader.ReadBoolean(), reader.ReadBoolean(), reader.ReadBoolean())) { Tick = tick };
}

/// <summary>
/// The host's side of the walker switches: once a frame, sends the settings' <see cref="WalkerTuning"/> when it changed or a new world became ready
/// (the same world count as the route link). The world applies only the host's (seat 0).
/// </summary>
sealed class WalkerLink(PathfindingSettings settings, WorldCounter worlds, Action<SimCommand> enqueue, Func<long> tick)
{
    int _sentFor = -1;
    WalkerTuning? _sent;

    /// <summary>The tuning the running world was sent, or null when none was.</summary>
    public WalkerTuning? Sent => _sent;

    /// <summary>The walker tuning of <paramref name="s"/>.</summary>
    public static WalkerTuning From(PathfindingSettings s) => new(s.BackOffUnreachable, s.RecoverOffMesh, s.LongStepsInPieces, s.WallFloorBand);

    /// <summary>Whether a world takes a command received from another machine: only the host's.</summary>
    public static bool Allow(World world, WalkerTuningCommand command) => command.Seat == 0;

    /// <summary>Once a frame: sends the tuning when it changed or a world became ready since the last. True when it sent.</summary>
    public bool Frame(ModFrame frame) => Frame(frame.TitleOpen);

    /// <summary>
    /// <see cref="Frame(ModFrame)"/> without the frame view (the tests' host): <paramref name="titleOpen"/> as the frame says.
    /// </summary>
    public bool Frame(bool titleOpen)
    {
        if (titleOpen)
        {
            _sent = null;
            return false;
        }

        var wanted = From(settings);
        int world = worlds.Value;
        if (world == _sentFor && wanted == _sent) return false;

        enqueue(new WalkerTuningCommand(wanted) { Tick = tick() });
        _sentFor = world;
        _sent = wanted;
        return true;
    }
}

/// <summary>
/// Gives the world the host's walker tuning (<see cref="Walkers.SetTuning"/>) in the inputs phase and adds the fixes' state to the state hash
/// while one is on (nothing while all are off, so a world hashes as with 1.2.2). Until the host's first command a world runs without the fixes.
/// </summary>
sealed class WalkerSystem : IWorldReady, IStateHashed
{
    /// <summary>Each world starts without the fixes until the host's command (sent again for every world).</summary>
    public void Ready(World world, bool fromSave)
    {
        _world = world;
        Walkers.SetTuning(world, default);
        Walkers.NoteReady(world);
    }

    /// <summary>Takes the last walker command of the tick.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _world = world;
        var command = commands.OfType<WalkerTuningCommand>().LastOrDefault();
        if (command is not null) Walkers.SetTuning(world, command.Tuning);
        Walkers.NoteInputs(world, command?.Tuning);
    }

    /// <inheritdoc/>
    public void Hash(ref StateHasher hasher)
    {
        if (_world is { } world) Walkers.Hash(world, ref hasher);
    }

    /// <summary>The world this system runs in (from its readiness and inputs; the hash is given none).</summary>
    World? _world;
}
