using Meitou.Simulation;
using Meitou.Simulation.Network;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Routes;

/// <summary>The host's path-fix switches for the world (3.0.0), applied by <see cref="PathFixSystem"/> on every machine that runs it.</summary>
sealed record PathFixCommand(PathFix Fixes) : SimCommand;

/// <summary>Writes <see cref="PathFixCommand"/> for the wire and reads it back.</summary>
sealed class PathFixCodec : ICommandCodec<PathFixCommand>
{
    /// <inheritdoc/>
    public void Write(BinaryWriter writer, PathFixCommand command) => writer.Write((int)command.Fixes);

    /// <inheritdoc/>
    public PathFixCommand Read(BinaryReader reader, long tick) => new((PathFix)reader.ReadInt32() & PathFix.All) { Tick = tick };
}

/// <summary>
/// The host's side of the path-fix switches: once a frame, sends the settings' fixes when they changed or a new world became ready (the same world
/// count as the route link). The world applies only the host's (seat 0).
/// </summary>
sealed class PathFixLink(PathfindingSettings settings, WorldCounter worlds, Action<SimCommand> enqueue, Func<long> tick)
{
    int _sentFor = -1;

    /// <summary>The fixes the running world was sent, or null when none were.</summary>
    public PathFix? Sent { get; private set; }

    /// <summary>The fixes <paramref name="s"/> switches on.</summary>
    public static PathFix From(PathfindingSettings s) =>
        (s.PiersOnFarRoutes ? PathFix.Piers : 0) |
        (s.KeepToPathFloor ? PathFix.Floors : 0) |
        (s.CutRouteLoops ? PathFix.Loops : 0) |
        (s.FreeAtWalls ? PathFix.Corners : 0) |
        (s.DownSteepGround ? PathFix.Slopes : 0) |
        (s.FollowersAskLess ? PathFix.Followers : 0) |
        (s.StraighterPaths ? PathFix.Straight : 0) |
        (s.WaitForFollowers ? PathFix.Wait : 0) |
        (s.RecoverOffMesh ? PathFix.Recover : 0) |
        (s.KeepFromEdges ? PathFix.Room : 0) |
        (s.LeadersGetThrough ? PathFix.Lead : 0) |
        (s.FreeStuckWalkers ? PathFix.Free : 0) |
        (s.ShortHerdSearches ? PathFix.Hops : 0);

    /// <summary>Whether a world takes a command received from another machine: only the host's.</summary>
    public static bool Allow(World world, PathFixCommand command) => command.Seat == 0;

    /// <summary>Once a frame: sends the fixes when they changed or a world became ready since the last. True when it sent.</summary>
    public bool Frame(bool titleOpen)
    {
        if (titleOpen)
        {
            Sent = null;
            return false;
        }

        var wanted = From(settings);
        int world = worlds.Value;
        if (world == _sentFor && wanted == Sent) return false;

        enqueue(new PathFixCommand(wanted) { Tick = tick() });
        _sentFor = world;
        Sent = wanted;
        return true;
    }
}

/// <summary>
/// Gives the world the host's path fixes (<see cref="PathFixes.SetTuning"/>) in the inputs phase and adds their state to the state hash while one
/// is on. Until the host's first command a world runs without them.
/// </summary>
sealed class PathFixSystem : IWorldReady, IStateHashed
{
    World? _world;

    /// <summary>Each world starts without the fixes until the host's command (sent again for every world).</summary>
    public void Ready(World world, bool fromSave)
    {
        _world = world;
        PathFixes.SetTuning(world, null);
    }

    /// <summary>Takes the last path-fix command of the tick.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _world = world;
        if (commands.OfType<PathFixCommand>().LastOrDefault() is { } command) PathFixes.SetTuning(world, command.Fixes);
    }

    /// <inheritdoc/>
    public void Hash(ref StateHasher hasher)
    {
        if (_world is { } world) PathFixes.Hash(world, ref hasher);
    }
}
