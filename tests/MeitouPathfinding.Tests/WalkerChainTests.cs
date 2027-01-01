using System.Numerics;
using System.Reflection;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>
/// Ground that is open everywhere, but whose region beyond x = <see cref="Fence"/> no path reaches from outside it: a path request into it is
/// answered Unreachable (as the game's navmesh answers a goal on a cut-off roof). Counts the requests into it.
/// </summary>
sealed class FencedGround : IWalkability
{
    public const float Fence = 200f;

    int _intoFence, _all;

    public int IntoFence => Volatile.Read(ref _intoFence);

    public int All => Volatile.Read(ref _all);

    public float GroundHeight(float x, float z) => 0f;

    public bool IsWalkable(float x, float z) => true;

    public PathResult FindPath(Vector3 from, Vector3 to)
    {
        Interlocked.Increment(ref _all);
        if (to.X > Fence && from.X <= Fence)
        {
            Interlocked.Increment(ref _intoFence);
            return PathResult.ShutOff;
        }
        return new PathResult([from, to]);
    }
}

/// <summary>
/// The 1.3.2 rules run through the game's own code: a real World with the game's MovementSystem (synchronous paths), so the follower's asks go
/// through ThinkFollow, AskFollowPath, the path service, ApplyAnswers and NoPathFound with the fixes' patches in place; and the off-mesh
/// recovery through the patched MovementSystem.AsksAgainBlocked on a made-up navmesh.
/// </summary>
static class WalkerChainTests
{
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("walkers chain: an NPC follower backs off from a leader it cannot reach (1.3.2)", FollowerBacksOff),
        ("walkers chain: a follower keeps up when its leader walks somewhere reachable (1.3.2)", FollowerKeepsUp),
        ("walkers chain: never a player follower or a follower of a player (1.3.2)", FollowerPlayers),
        ("walkers chain: a walker just beside the navmesh is put on it at the block limit (1.3.2)", Beside),
        ("walkers chain: the floor band leaves out an unjoined seam in an NPC's own move, never a real wall or for a player (1.3.3)", Seam),
        ("walkers chain: the cursor-back tests the previous waypoint in the floor band (1.3.3)", CursorBackInBand),
        ("walkers chain: without the game's CanCut only the step back is left out (2.4.1)", WithoutCanCut),
    ];

    /// <summary>One follower run in a fresh world: the leader stands at <paramref name="leaderAt"/>; returns the world's requests into the fence
    /// in the first <paramref name="seconds"/>, then (when <paramref name="moveTo"/> is given) moves the leader there and returns the ticks until
    /// the follower's next path ask.</summary>
    sealed record Run(int Asks, int AllAsks, int ArrivedAfter, WalkerCounters Counters, bool BackOffInWorld)
    {
        public string Audit { get; init; } = "";
        public float EndDistance { get; init; }
    }

    static Run Follow(bool backOff, Vector3 leaderAt, float seconds, Vector3? moveTo = null, bool followerPlayer = false, bool leaderPlayer = false)
    {
        var ground = new FencedGround();
        using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, ground, [new MovementSystem(new PathService(ground, true))]);
        world.TellReady(false);
        var table = world.Characters;
        var leader = table.Spawn(new CharacterHot { Position = leaderAt, Alive = true }, new CharacterCold { Name = "leader", IsPlayer = leaderPlayer }, world.Tick);
        var cold = new CharacterCold { Name = "follower", IsPlayer = followerPlayer, FollowOrder = leader };
        var follower = table.Spawn(new CharacterHot { Position = new(0, 0, 0), Alive = true }, cold, world.Tick);
        table.Place(follower.Slot, new(0, 0, 0), 0f, CharacterTask.Follow);
        Walkers.SetTuning(world, new WalkerTuning(backOff, false, false, false));
        var before = Walkers.Counters;
        var audit = new Dictionary<string, int>();
        var keep = Walkers.Audit;
        Walkers.Audit = (fix, who, _) => { if (ReferenceEquals(who, cold)) lock (audit) audit[fix] = audit.GetValueOrDefault(fix) + 1; };

        int ticks = (int)MathF.Ceiling(seconds / world.TickSeconds);
        for (int t = 0; t < ticks; t++) world.RunTick();
        int asks = ground.IntoFence, all = ground.All;
        int arrived = -1;
        if (moveTo is { } to)
        {
            // The follower's first path ask after the leader moved (this test world has no walking speeds, so the ask is what is compared).
            table.Place(leader.Slot, to, 0f);
            int seen = ground.All;
            for (int t = 0; t < 1800 && arrived < 0; t++)
            {
                world.RunTick();
                if (ground.All > seen) arrived = t;
            }
        }
        Walkers.Audit = keep;
        var end = table.Next[follower.Slot].Position;
        float endDistance = Vector2.Distance(new(end.X, end.Z), moveTo is { } m ? new(m.X, m.Z) : new(leaderAt.X, leaderAt.Z));
        var after = Walkers.Counters;
        return new Run(asks, all, arrived, after with
        {
            FollowerWaits = after.FollowerWaits - before.FollowerWaits, FollowerAsksHeld = after.FollowerAsksHeld - before.FollowerAsksHeld,
            FollowerRunsEnded = after.FollowerRunsEnded - before.FollowerRunsEnded,
        }, Walkers.TuningOf(world).BackOff) { Audit = string.Join(", ", audit.Select(kv => $"{kv.Key} {kv.Value}")), EndDistance = endDistance };
    }

    static readonly Vector3 CutOff = new(400, 0, 0);

    static void FollowerBacksOff(Checks c)
    {
        var off = Follow(false, CutOff, 120);
        var on = Follow(true, CutOff, 120);
        // The game: an ask every 2 s (its TaskTime after a no-path) for 2 minutes. The back-off: 2, 4, 8, 16, 32, 60 s.
        c.That(off.Asks is >= 50 and <= 62, "the game alone asks every 2 s (about 60 in 2 minutes)", off.Asks.ToString());
        c.That(on.Asks is >= 5 and <= 9, "with the back-off: waits of 2, 4, 8, 16, 32, 60 s (about 7 asks)", on.Asks.ToString());
        c.That(on.Counters.FollowerWaits == on.Asks - 1 || on.Counters.FollowerWaits == on.Asks - 2,
            "each no-path after the first made it wait longer than the game", $"{on.Counters.FollowerWaits} waits, {on.Asks} asks");
        c.That(on.Counters.FollowerAsksHeld >= off.Asks - on.Asks - 8 && on.Counters.FollowerAsksHeld <= off.Asks, "the asks the game would have made, counted as held",
            $"{on.Counters.FollowerAsksHeld} held; audit {on.Audit}");
        c.That(on.Counters.BackOffFaults == 0 && on.Counters.Faults == 0, "no faults");
        var snapshot = Walkers.Snapshot();
        c.That(snapshot["backoff.followerWaits"] >= on.Counters.FollowerWaits && snapshot.ContainsKey("backoff.followerAsksHeld")
            && snapshot.ContainsKey("backoff.followerRunsEnded"), "the follower counters are in Snapshot()");
    }

    static void FollowerKeepsUp(Checks c)
    {
        // After a minute of no-paths (the back-off is then at a 32 s wait), the leader steps somewhere reachable: the run ends at once and the
        // follower asks no later than the game would have.
        var reach = new Vector3(120, 0, 30);
        var off = Follow(false, CutOff, 60, reach);
        var on = Follow(true, CutOff, 60, reach);
        c.That(off.ArrivedAfter >= 0 && on.ArrivedAfter >= 0, "both ask for a path to the leader again", $"off {off.ArrivedAfter}, on {on.ArrivedAfter}; end {off.EndDistance:0.0}/{on.EndDistance:0.0}; audit {on.Audit}");
        c.That(on.ArrivedAfter <= off.ArrivedAfter + 2, "no later than without the fix (ticks after the leader moved)", $"off {off.ArrivedAfter}, on {on.ArrivedAfter}");
        c.That(on.Counters.FollowerRunsEnded >= 1, "the leader's move ended the run", on.Counters.FollowerRunsEnded.ToString());

        // A reachable leader from the start: the follower gets its paths, the back-off never acts, and it follows exactly as without the fix.
        var near = new Vector3(150, 0, 0);
        var plainOff = Follow(false, near, 30, new Vector3(160, 0, 60));
        var plainOn = Follow(true, near, 30, new Vector3(160, 0, 60));
        c.That(plainOn.Counters.FollowerWaits == 0 && plainOn.AllAsks == plainOff.AllAsks && plainOn.ArrivedAfter == plainOff.ArrivedAfter,
            "a follower with a reachable leader: no wait, the same asks", $"asks {plainOff.AllAsks}/{plainOn.AllAsks}, arrived {plainOff.ArrivedAfter}/{plainOn.ArrivedAfter}");
    }

    static void FollowerPlayers(Checks c)
    {
        var off = Follow(false, CutOff, 60);
        var player = Follow(true, CutOff, 60, followerPlayer: true);
        var ofPlayer = Follow(true, CutOff, 60, leaderPlayer: true);
        c.That(player.Asks == off.Asks && player.Counters.FollowerWaits == 0, "a player follower asks as the game makes it", $"{player.Asks} vs {off.Asks}");
        c.That(ofPlayer.Asks == off.Asks && ofPlayer.Counters.FollowerWaits == 0, "an NPC following a player character asks as the game makes it",
            $"{ofPlayer.Asks} vs {off.Asks}");
        c.That(off.BackOffInWorld == false && player.BackOffInWorld, "the switch is what the world says");
    }

    static readonly MethodInfo AsksAgainBlocked = typeof(MovementSystem).GetMethod("AsksAgainBlocked", BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>The game's AsksAgainBlocked (with the fixes' prefix) for a walker at the block limit: whether the walk goes on, where it stands.</summary>
    static (bool GoesOn, Vector3 At, int Blocked) Blocked(World world, Vector3 at, bool player = false)
    {
        var cold = new CharacterCold { Name = "walker", IsPlayer = player, BlockedRepaths = Walkers.BlockedLimit, Path = [at + new Vector3(0, 0, 40)],
            PathStart = at, PathExact = int.MaxValue };
        var hot = new CharacterHot { Position = at, Alive = true };
        var id = world.Characters.Spawn(hot, cold, world.Tick);
        object[] args = [world, world.Characters.Next[id.Slot], cold];
        bool goesOn = (bool)AsksAgainBlocked.Invoke(null, args)!;
        return (goesOn, ((CharacterHot)args[1]).Position, cold.BlockedRepaths);
    }

    static void Beside(Checks c)
    {
        var s = new Synth(new ZoneCoordinate(3, 3));
        s.Rect(300, 300, 400, 400);
        var nav = new NavmeshWalkability((_, _) => -50f);
        typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [NavWorld.Empty.With(s.Build())]);
        using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(new PathService(nav, true))]);
        world.TellReady(false);
        Vector3 Out(float by) => new(s.Ox + 400 + by, 0, s.Oz + 350);

        Walkers.SetTuning(world, new WalkerTuning(false, false, false, false));
        var off = Blocked(world, Out(1.7f));
        c.That(!off.GoesOn && off.At == Out(1.7f), "the game alone: 1.7 beside the mesh at the block limit, the walk is given up", off.ToString());

        Walkers.SetTuning(world, new WalkerTuning(false, true, false, false));
        long before = Walkers.Counters.BesideRecoveries;
        var on = Blocked(world, Out(1.7f));
        c.That(on.GoesOn && MathF.Abs(on.At.X - (s.Ox + 400 - Walkers.BesideInset)) < 0.01f && MathF.Abs(on.At.Z - (s.Oz + 350)) < 0.01f && on.At.Y == 0f,
            "with the fix: put just inside the nearest polygon, and the game asks again", on.ToString());
        c.That(Walkers.Counters.BesideRecoveries - before == 1 && Walkers.Snapshot().ContainsKey("recover.beside"), "counted as recover.beside");

        var three = Blocked(world, Out(3.5f));
        c.That(three.GoesOn && three.At.X < s.Ox + 400, "3.5 beside (past the game's edge tolerance, no waypoint on the mesh): put on it too", three.ToString());
        var far = Blocked(world, Out(6f));
        c.That(!far.GoesOn && far.At == Out(6f), "6 away: not beside (more than 5), the game gives up as before", far.ToString());
        var player = Blocked(world, Out(1.7f), player: true);
        c.That(!player.GoesOn && player.At == Out(1.7f), "never a player character", player.ToString());
        c.That(Walkers.Counters.RecoverFaults == 0, "no faults");
    }

    static readonly MethodInfo MovePrefix = typeof(Walkers).GetMethod("MovePrefix", BindingFlags.NonPublic | BindingFlags.Static)!;
    static readonly MethodInfo MovePostfix = typeof(Walkers).GetMethod("MovePostfix", BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>The game's Slide (radius 0.05, as MovementSystem.CrossesWall) inside the fixes' MoveCharacter hooks for <paramref name="cold"/>.</summary>
    static Vector2 SlideInMove(World world, NavmeshWalkability nav, CharacterCold cold, Vector3 at, Vector2 step)
    {
        MovePrefix.Invoke(null, [world, cold]);
        try
        {
            return nav.Slide(at, step, 0.05f);
        }
        finally
        {
            MovePostfix.Invoke(null, null);
        }
    }

    static (World World, NavmeshWalkability Nav) WorldOf(Synth s)
    {
        var nav = new NavmeshWalkability((_, _) => -50f);
        typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [NavWorld.Empty.With(s.Build())]);
        var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(new PathService(nav, true))]);
        world.TellReady(false);
        return (world, nav);
    }

    static void Seam(Checks c)
    {
        // Two floors at nearly the same height overlapping by 5 along x = 395..400, sharing no corners (an unjoined seam): the walker stands 0.05
        // inside the first one's edge at x = 400, over both, and steps +x onto the second.
        var s = new Synth(new ZoneCoordinate(3, 3));
        s.Rect(300, 300, 400, 400, 0);
        s.Rect(395, 300, 500, 400, 0.5f);
        var (world, nav) = WorldOf(s);
        using var _ = world;
        var at = new Vector3(s.Ox + 399.95f, 0, s.Oz + 350);
        var step = new Vector2(2, 0);
        var npc = new CharacterCold { Name = "npc" };
        var player = new CharacterCold { Name = "player", IsPlayer = true };

        Walkers.SetTuning(world, new WalkerTuning(true, true, true, false));
        c.That(SlideInMove(world, nav, npc, at, step) != step, "band off: the game's wall test holds the step at the seam");
        Walkers.SetTuning(world, new WalkerTuning(true, true, true, true));
        long before = Walkers.Counters.SeamDrops;
        c.That(SlideInMove(world, nav, npc, at, step) == step, "band on, an NPC's own move: the seam is no wall, the step goes on");
        c.That(Walkers.Counters.SeamDrops > before && Walkers.Snapshot()["floorband.seamDropped"] == Walkers.Counters.SeamDrops,
            "counted as floorband.seamDropped", (Walkers.Counters.SeamDrops - before).ToString());
        c.That(SlideInMove(world, nav, player, at, step) != step, "never a player character");
        c.That(nav.Slide(at, step, 0.05f) != step, "outside a move (combat, animation): the game's own test");
        Walkers.Lab133Off = true;
        bool labOff = SlideInMove(world, nav, npc, at, step) != step;
        Walkers.Lab133Off = false;
        c.That(labOff, "the lab's 1.3.3-off flag gives 1.3.2's answer");

        // The same overlap with the second floor 3 above: a real step, not a seam (more than 1.5 from the first floor's surface).
        var t = new Synth(new ZoneCoordinate(3, 3));
        t.Rect(300, 300, 400, 400, 0);
        t.Rect(395, 300, 500, 400, 3f);
        var (world2, nav2) = WorldOf(t);
        using var __ = world2;
        Walkers.SetTuning(world2, new WalkerTuning(true, true, true, true));
        c.That(SlideInMove(world2, nav2, npc, new Vector3(t.Ox + 399.95f, 0, t.Oz + 350), step) != step, "3 apart: the wall stays");
        c.That(Walkers.Counters.FloorBandFaults == 0, "no faults");
    }

    static void CursorBackInBand(Checks c)
    {
        // The walker's floor (y 0) ends at x = 400; a lower floor (y -3) starts at x = 399.8 under it. The walker at x = 399.9: its current
        // waypoint (x 420) is past its own floor's edge (a real wall), its previous one (x 380) behind the lower floor's edge, 0.1 away, 3 below.
        var s = new Synth(new ZoneCoordinate(3, 3));
        s.Rect(300, 300, 400, 400, 0);
        s.Rect(399.8f, 300, 500, 400, -3f);
        var (world, _) = WorldOf(s);
        using var __ = world;
        var at = new Vector3(s.Ox + 399.9f, 0, s.Oz + 350);
        (bool GoesOn, int Cursor) Run(WalkerTuning tuning, bool player = false)
        {
            Walkers.SetTuning(world, tuning);
            var cold = new CharacterCold { Name = "walker", IsPlayer = player, BlockedRepaths = Walkers.BlockedLimit,
                Path = [new(s.Ox + 380, 0, s.Oz + 350), new(s.Ox + 420, 0, s.Oz + 350)], PathStart = at, PathExact = int.MaxValue };
            var id = world.Characters.Spawn(new CharacterHot { Position = at, Alive = true, PathCursor = 1, Flags = 4 }, cold, world.Tick);
            object[] args = [world, world.Characters.Next[id.Slot], cold];
            bool goesOn = (bool)AsksAgainBlocked.Invoke(null, args)!;
            return (goesOn, ((CharacterHot)args[1]).PathCursor);
        }
        var noBand = Run(new WalkerTuning(false, true, false, false));
        c.That(!noBand.GoesOn && noBand.Cursor == 1, "recovery without the band (1.3.2's test): the previous waypoint looks walled off, the walk is given up",
            noBand.ToString());
        long before = Walkers.Counters.CursorBacks;
        var band = Run(new WalkerTuning(false, true, false, true));
        c.That(band.GoesOn && band.Cursor == 0 && Walkers.Counters.CursorBacks - before == 1,
            "with the band: the lower floor's edge is not the walker's, the cursor steps back and the walk goes on", band.ToString());
        var player = Run(new WalkerTuning(false, true, false, true), player: true);
        c.That(!player.GoesOn && player.Cursor == 1, "never a player character", player.ToString());
        c.That(Walkers.Counters.RecoverFaults == 0, "no faults");
    }

    static void WithoutCanCut(Checks c)
    {
        var field = typeof(Walkers).GetField("s_canCut", BindingFlags.NonPublic | BindingFlags.Static)!;
        var canCut = field.GetValue(null);
        c.That(canCut is not null, "the game's CanCut was found");
        field.SetValue(null, null);
        try
        {
            Beside(c);
            var s = new Synth(new ZoneCoordinate(3, 3));
            s.Rect(300, 300, 400, 400, 0);
            s.Rect(399.8f, 300, 500, 400, -3f);
            var (world, _) = WorldOf(s);
            using var __ = world;
            Walkers.SetTuning(world, new WalkerTuning(false, true, false, true));
            var at = new Vector3(s.Ox + 399.9f, 0, s.Oz + 350);
            var cold = new CharacterCold { Name = "walker", BlockedRepaths = Walkers.BlockedLimit,
                Path = [new(s.Ox + 380, 0, s.Oz + 350), new(s.Ox + 420, 0, s.Oz + 350)], PathStart = at, PathExact = int.MaxValue };
            var id = world.Characters.Spawn(new CharacterHot { Position = at, Alive = true, PathCursor = 1, Flags = 4 }, cold, world.Tick);
            object[] args = [world, world.Characters.Next[id.Slot], cold];
            bool goesOn = (bool)AsksAgainBlocked.Invoke(null, args)!;
            c.That(!goesOn && ((CharacterHot)args[1]).PathCursor == 1, "no step back: the game's own answer", goesOn.ToString());
            c.That(Walkers.Counters.Faults == 0, "no faults");
        }
        finally
        {
            field.SetValue(null, canCut);
        }
    }
}
