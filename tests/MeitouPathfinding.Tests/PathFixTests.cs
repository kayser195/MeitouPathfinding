using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The path fixes (3.0.0): they install on this MeitouClient, each does its work on a made-up navmesh or pier and nothing with its switch off, and
/// the settings, older files included, reach the world.
/// </summary>
static class PathFixTests
{
    /// <summary>Calls one of the fixes' hooks as the game does; the arguments hold what it changed.</summary>
    static object? Hook(string name, params object?[] args) =>
        typeof(PathFixes).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);

    static (World World, NavmeshWalkability Nav) WorldOf(Synth s)
    {
        var nav = new NavmeshWalkability((_, _) => -50f);
        typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [NavWorld.Empty.With(s.Build())]);
        var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(new PathService(nav, true))]);
        world.TellReady(false);
        return (world, nav);
    }

    static (World World, NavmeshWalkability Nav, Synth S) Made(PathFix on, Action<Synth> floors)
    {
        PathFixes.Install(new Harmony("tests.pathfixes"), _ => { });
        var s = new Synth(new ZoneCoordinate(3, 3));
        floors(s);
        var (world, nav) = WorldOf(s);
        PathFixes.SetTuning(world, on);
        return (world, nav, s);
    }

    /// <summary>The position after the game's Place with the hook, for a walker on <paramref name="path"/> that stood at <paramref name="was"/>.</summary>
    static (Vector3 At, int Cursor) Place(World world, Vector3 was, Vector3 now, int cursor, params Vector3[] path)
    {
        var cold = new CharacterCold { Name = "walker", Path = path, PathStart = path[0], PathExact = int.MaxValue };
        var p = new CharacterHot { Position = was, Alive = true, PathCursor = cursor, Flags = (ushort)MoveFlags.HasPath };
        object?[] args = [world, p, p with { Position = now }, cold];
        Hook("PlacePostfix", args);
        var n = (CharacterHot)args[2]!;
        return (n.Position, n.PathCursor);
    }

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("path fixes: install on this version", c =>
        {
            var log = new List<string>();
            var available = PathFixes.Install(new Harmony("tests.pathfixes"), log.Add);
            c.That(available == PathFix.All, "every fix installed", PathFixes.Missing);
            c.That(PathFixes.Missing is null, "nothing left out", PathFixes.Missing);
            c.That(PathFixes.Install(new Harmony("tests.pathfixes.again"), log.Add) == available && log.Count == 1, "installed once per process");
            Console.WriteLine("  " + log[0]);
            c.That(Gate.GameVersion != KnownPrints.Version || log[0].Contains("methods are as on MeitouClient "), "the code they patch is a checked version's", log[0]);
            c.That(PathFixes.Snapshot().Count == 4 * PathFixes.Each.Length && PathFixes.Snapshot()["installed.piers"] == 1, "the snapshot for telemetry");
        }),
        ("path fixes: one that keeps failing turns off alone, with a notice", c =>
        {
            var before = PathFixes.Available;
            c.That(InForce.PathFixNotice(PathFix.All, before) is null, "no notice while every fix is there");
            for (int i = 0; i < PathFixes.FaultLimit; i++) PathFixes.FaultForTests(PathFix.Loops, new InvalidOperationException("made up"));
            c.That(PathFixes.Available == (before & ~PathFix.Loops), "that fix off, the others on", PathFixes.Available.ToString());
            string? notice = InForce.PathFixNotice(PathFix.All, PathFixes.Available);
            c.That(notice?.Contains("off: no loops. It does not fit") == true, "the notice", notice);
            c.That(InForce.PathFixNotice(PathFix.All & ~PathFix.Loops, PathFixes.Available) is null, "none for a fix the settings have off");
            PathFixes.RestoreForTests(before);
        }),
        ("path fixes: a walker put on the floor above its path is set on the path's own", c =>
        {
            var (world, _, s) = Made(PathFix.Floors, s =>
            {
                s.Rect(300, 300, 400, 400, 0);
                s.Rect(340, 300, 370, 400, 20);
            });
            using var _ = world;
            Vector3 At(float x, float y) => new(s.Ox + x, y, s.Oz + 350);
            long acted = PathFixes.Acted(PathFix.Floors);
            var up = Place(world, At(349, 0), At(350, 20), 1, At(310, 0), At(390, 0));
            c.That(up.At == At(350, 0) && PathFixes.Acted(PathFix.Floors) == acted + 1, "set down again, and counted", up.ToString());
            c.That(Place(world, At(349, 0), At(350, 0), 1, At(310, 0), At(390, 0)).At == At(350, 0), "on its path's floor: left alone");
            c.That(Place(world, At(349, 20), At(350, 20), 1, At(342, 20), At(368, 20)).At == At(350, 20), "its path leads over the upper floor: left there");
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Floors);
            c.That(Place(world, At(349, 0), At(350, 20), 1, At(310, 0), At(390, 0)).At == At(350, 20), "the switch off: the game's own step");
        }),
        ("path fixes: a step off a ledge beside a level path stays on the path", c =>
        {
            var (world, _, s) = Made(PathFix.Floors, s =>
            {
                s.Rect(300, 340, 400, 360, 0);
                s.Rect(300, 360, 400, 400, -20);
            });
            using var _ = world;
            Vector3 At(float x, float y, float z) => new(s.Ox + x, y, s.Oz + z);
            var kept = Place(world, At(350, 0, 359), At(350.5f, -20, 361), 1, At(310, 0, 350), At(390, 0, 350));
            c.That(MathF.Abs(kept.At.Y) < 1 && kept.At.Z < s.Oz + 359 && kept.At.X > s.Ox + 350, "it goes on along its path, back from the edge", kept.ToString());
            var down = Place(world, At(350, 0, 359), At(350.5f, -20, 361), 1, At(350, 0, 350), At(350, -20, 390));
            c.That(down.At.Y < -19, "its path leads down there: it goes", down.ToString());
        }),
        ("path fixes: a walker rubbing at a wall goes back to the corner and touches it", c =>
        {
            var (world, nav, s) = Made(PathFix.Corners, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, 0, s.Oz + z);
            var cold = new CharacterCold { Name = "walker", Path = [At(350, 350), At(390, 390)], PathStart = At(310, 350), PathExact = int.MaxValue };
            var hot = new CharacterHot { Position = At(345, 356), MaxSpeed = 90, Alive = true, PathCursor = 1, Flags = (ushort)MoveFlags.HasPath };
            CharacterHot Turn()
            {
                object?[] args = [world, hot, cold];
                Hook("HoldPostfix", args);
                return (CharacterHot)args[1]!;
            }
            void Rub() => Hook("WallPostfix", nav, hot.Position, hot, cold, Vector2.Zero, 1 / 30f, false);
            for (int i = 0; i < 7; i++) Rub();
            c.That(Turn().PathCursor == 1, "seven steps: not yet");
            Rub();
            hot = Turn();
            c.That(hot.PathCursor == 0, "eight steps that got nowhere: back to the corner before", hot.PathCursor.ToString());
            bool Passed(float distance)
            {
                object?[] args = [nav, hot, cold, distance, true];
                Hook("CornerPostfix", args);
                return (bool)args[4]!;
            }
            c.That(!Passed(6), "the corner is not passed from afar");
            c.That(Passed(1), "but once touched");
        }),
        ("path fixes: a walker held off the navmesh walks the ground to it, whichever way the game counts its blocks", c =>
        {
            var (world, _, s) = Made(PathFix.Slopes, s => s.Rect(300, 300, 400, 400, -50));
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, -50, s.Oz + z);
            (bool Game, Vector3 At) Held(byte mesh, byte rough)
            {
                var cold = new CharacterCold { Name = "trader", Path = [At(900, 350)], PathStart = At(430, 350), PathExact = 0, BlockedRepaths = mesh, ProvisionalBlocked = rough };
                object?[] args = [world, 0, new CharacterHot { Position = At(430, 350), Alive = true, MaxSpeed = 90, Flags = (ushort)MoveFlags.HasPath }, cold];
                bool game = (bool)Hook("HoldPrefix", args)!;
                return (game, ((CharacterHot)args[2]!).Position);
            }
            c.That(Held(0, 1) is (true, _), "the first blocks are the game's");
            var held = Held(0, 3);
            c.That(!held.Game && held.At.X < s.Ox + 430, "held on the rough part of its path: toward the walkable ground", held.ToString());
            c.That(!Held(3, 0).Game, "held on the searched part: as well");
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Slopes);
            c.That(Held(0, 3) is (true, _), "the switch off: the game's own");
        }),
        ("path fixes: corners keep more room, and less never", c =>
        {
            var (world, _, _) = Made(PathFix.Room, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            float Room(float radius) => (float)Hook("RoomOf", radius)!;
            c.That(Room(4) == 7 && Room(20) == 24 && Room(1) == 1.75f, "a human 7, a giant 4 more", $"{Room(4)} {Room(20)} {Room(1)}");
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Room);
            c.That(Room(4) == 4, "the switch off: the footprint");
        }),
        ("path fixes: a leader on its way takes no push from its own squad", c =>
        {
            c.That(Hook("NotePushPrefix", new CharacterCold { SquadId = 3 }) is true, "nobody leads on this thread: the game's own");
            var leads = typeof(PathFixes).GetField("t_leadsPlusOne", BindingFlags.NonPublic | BindingFlags.Static)!;
            leads.SetValue(null, 4);
            c.That(Hook("NotePushPrefix", new CharacterCold { SquadId = 3 }) is false, "one of its squad makes way");
            c.That(Hook("NotePushPrefix", new CharacterCold { SquadId = 2 }) is true, "a stranger does not");
            c.That(Hook("NotePushPrefix", new CharacterCold { SquadId = 3, InCombat = true }) is true, "nor one that fights");
            Hook("StepBodyFinalizer");
            c.That(Hook("NotePushPrefix", new CharacterCold { SquadId = 3 }) is true, "after its step: the game's own");
        }),
        ("path fixes: a walker thrown to and fro for eight seconds follows its path's line, one that gets on never", c =>
        {
            var (world, nav, s) = Made(PathFix.Free, s => s.Rect(300, 300, 900, 400, 0));
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, 0, s.Oz + z);
            CharacterHot Hot(float x, float speed) => new()
            {
                Position = At(x, 350), Velocity = new(speed, 0, 0), MaxSpeed = 30, Alive = true, Goal = new(s.Ox + 890, s.Oz + 350), Flags = (ushort)MoveFlags.HasPath,
            };
            long FreedAt(Func<int, float> x, float speed)
            {
                var cold = new CharacterCold { Name = "turtle", Path = [At(890, 350)], PathStart = At(310, 350), PathExact = int.MaxValue };
                var until = typeof(PathFixes).GetNestedType("Memo", BindingFlags.NonPublic)!.GetField("FreeUntil")!;
                for (int t = 0; t < 1200; t++)
                {
                    Hook("Watch", (long)t, 1 / 30f, 1, Hot(x(t), speed), Hot(x(t), speed), cold);
                    if ((long)until.GetValue(Hook("MemoOf", cold, At(x(t), 350)))! > t) return t;
                }
                return -1;
            }
            long swings = FreedAt(t => 500 + 4 * MathF.Sin(t / 20f), 15);
            c.That(swings is > 200 and < 400, "to and fro on the spot: freed after 8 s and a little", swings.ToString());
            c.Equal(-1L, FreedAt(t => 310 + t * 0.25f, 15), "a slow one that gets on: never");
            c.Equal(-1L, FreedAt(_ => 500, 0), "one that waits: never");

            // At the foot of the roof its goal was drawn on: over after 15 s, but not for one of the player's or a goal given with its height.
            long OverAt(float x, bool player, float height)
            {
                var cold = new CharacterCold { Name = "guard", IsPlayer = player, Path = [At(890, 350)], PathStart = At(310, 350), PathExact = 0 };
                (cold.GoalHeight, cold.GoalHeightAt) = (height, new(s.Ox + 890, s.Oz + 350));
                for (int t = 0; t < 1200; t++)
                {
                    var hot = Hot(x + 2 * MathF.Sin(t / 20f), 10);
                    hot.Task = (byte)CharacterTask.GoTo;
                    if (Hook("Watch", (long)t, 1 / 30f, 1, hot, hot, cold) is true) return t;
                }
                return -1;
            }
            c.That(OverAt(886, false, float.NaN) is > 440 and < 560, "at its goal's foot: over after 15 s", OverAt(886, false, float.NaN).ToString());
            c.Equal(-1L, OverAt(886, true, float.NaN), "the player's: never");
            c.Equal(-1L, OverAt(886, false, 200), "a goal with a height: never");
            c.Equal(-1L, OverAt(700, false, float.NaN), "far from its goal: never");

            var free = typeof(PathFixes).GetField("t_free", BindingFlags.NonPublic | BindingFlags.Static)!;
            var walker = new CharacterCold { Name = "turtle", Path = [At(890, 350)], PathStart = At(310, 350), PathExact = int.MaxValue };
            (bool, Vector2) Line(float z)
            {
                object?[] args = [nav, At(500, z), Hot(500, 15), walker, Vector2.Zero, 1 / 30f];
                return ((bool)Hook("AlongOwnLine", args)!, (Vector2)args[4]!);
            }
            c.That(!Line(350).Item1, "not freed: the game's own step");
            free.SetValue(null, true);
            try
            {
                c.That(Line(350) is (true, { X: > 0.4f and < 0.6f, Y: 0 }), "freed: half its speed along the line", Line(350).ToString());
                c.That(Line(355) is (true, { X: > 0, Y: < 0 }), "beside the line: back onto it", Line(355).ToString());
                c.That(!Line(390).Item1, "far beside it: the game's own step");
            }
            finally
            {
                free.SetValue(null, false);
            }
        }),
        ("path fixes: a walker given path after path on its island walks the ground to the next one", c =>
        {
            var (world, nav, s) = Made(PathFix.Free, s => { s.Rect(300, 300, 400, 400, -50); s.Rect(460, 300, 1000, 400, -50); });
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, -50, s.Oz + z);
            CharacterHot Hot(float x) => new()
            {
                Position = At(x, 350), MaxSpeed = 90, Alive = true, Goal = new(s.Ox + 990, s.Oz + 350), Flags = (ushort)MoveFlags.HasPath,
            };
            object Memo(CharacterCold cold) => Hook("MemoOf", cold, At(398, 350))!;
            object? Field(object memo, string name) => memo.GetType().GetField(name)!.GetValue(memo);
            int Plans(CharacterCold cold, Func<int, float> x, int apart, int most = 30)
            {
                for (int i = 1; i <= most; i++)
                {
                    cold.Path = [At(i % 2 == 0 ? 305 : 398, 350), At(990, 350)];
                    Hook("PocketPath", (long)i * apart, 1 / 30f, nav, Hot(x(i)), cold, Memo(cold));
                    if (Field(Memo(cold), "Out") is not null) return i;
                }
                return -1;
            }
            CharacterCold Cold() => new() { Name = "patrol", Path = [], PathStart = At(398, 350), PathExact = 1 };

            var cold = Cold();
            int plans = Plans(cold, i => i % 2 == 0 ? 398 : 305, 180);
            c.That(plans is >= 9 and <= 11, "after 50 seconds of such paths it is sent out, at the end the gap is near", plans.ToString());
            c.Equal(-1, Plans(Cold(), _ => 398, 20), "paths asked for quickly one after the other: not yet");
            c.Equal(-1, Plans(Cold(), i => 398 - i * 400, 180), "each somewhere else: never");

            var memo = Memo(cold);
            var hot = Hot(398);
            int ticks = 0;
            while (ticks < 600 && memo!.GetType().GetField("Out")!.GetValue(memo) is not null)
            {
                object?[] args = [2000L + ticks++, 1 / 30f, nav, hot, hot, cold, memo];
                Hook("StepOut", args);
                hot = (CharacterHot)args[4]!;
            }
            c.That(hot.Position.X > s.Ox + 459 && hot.Position.X < s.Ox + 480 && MathF.Abs(hot.Position.Y + 50) < 2, "it is on the other side", $"{hot.Position} after {ticks}");
            c.That(ticks is > 50 and < 120, "on foot, 30 units a second", ticks.ToString());
            c.That((hot.Flags & (ushort)MoveFlags.NeedPath) != 0, "and asks for its path from there");

            // Its follower, at the island's other end: first to where the leader left it, then across.
            Vector3 left = At(398, 350), over = At(464, 350);
            var way = (Vector3[]?)Hook("WayAlong", nav, At(305, 320), left, over);
            c.That(way is { Length: > 1 } && way[^1] == over && Vector3.Distance(way[^2], left) < 15, "a follower goes by where its leader left", way is null ? "none" : string.Join(" ", way));
            c.That(Hook("WayAlong", nav, At(700, 350), left, over) is null, "one not on the island: no way");
            memo = Memo(Cold());
            hot = Hot(305);
            Hook("Send", 1L, 1 / 30f, way, hot, memo);
            memo!.GetType().GetField("Along")!.SetValue(memo, true);
            for (ticks = 0; ticks < 900 && Field(memo, "Out") is not null; ticks++)
            {
                object?[] args = [2L + ticks, 1 / 30f, nav, hot, hot, cold, memo];
                Hook("StepOut", args);
                hot = (CharacterHot)args[4]!;
            }
            c.That(Vector2.Distance(new(hot.Position.X, hot.Position.Z), new(over.X, over.Z)) < 2, "and is across as well", $"{hot.Position} after {ticks}");
        }),
        ("path fixes: only a large animal's short hop is searched less", c =>
        {
            var (world, _, _) = Made(PathFix.Hops, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            int Limit(float radius, float far, long deadline = 0)
            {
                Hook("SearchPrefix", Vector3.Zero, new Vector3(far, 0, 0), new NavAgent { Radius = radius }, deadline, null);
                return (int)Hook("SearchLimit")!;
            }
            c.Equal(6000, Limit(30, 60), "a turtle 60 off its place");
            c.Equal(100000, Limit(30, 2000), "its patrol");
            c.Equal(100000, Limit(4, 60), "a human");
            c.Equal(100000, Limit(30, 60, 5), "a search with a deadline of its own");
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Hops);
            c.Equal(100000, Limit(30, 60), "the switch off");
            c.Equal(100001, (int)Hook("PastLimit")!, "one past it says the limit was met");
        }),
        ("path fixes: a trip across the map that has no route is not searched again at once", c =>
        {
            var (world, nav, _) = Made(PathFix.Hops, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            bool Searched(float x, float goal, bool route)
            {
                object?[] args = [nav, new Vector3(x, 0, 0), new Vector3(goal, 0, 0), null, null];
                if (Hook("DeadPrefix", args) is false) return ((List<Vector3>)args[4]!).Count != 0;
                Hook("DeadPostfix", nav, args[1], args[2], route ? new List<Vector3> { Vector3.Zero, Vector3.One } : []);
                return true;
            }
            c.That(Searched(100, 90000, true) && Searched(100, 90000, true), "one with a route: searched each time");
            c.That(Searched(0, 200000, false) && !Searched(0, 200000, false) && !Searched(300, 195000, false), "none: the next ones from and to close by are answered at once");
            c.That(Searched(5000, 200000, false) && Searched(0, 150000, false), "from or to elsewhere: searched");
            c.That(Searched(0, 30000, false) && Searched(0, 30000, false), "a shorter trip: each time");
            int asks = 0;
            while (!Searched(0, 200000, false) && asks < 500) asks++;
            c.Equal(98, asks, "after 100 asks the game looks again");
        }),
        ("path fixes: an NPC stuck off the walkable ground is put back on it, once a minute", c =>
        {
            var (world, _, s) = Made(PathFix.Recover, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            Vector3 At(float x, float z, float y = 0) => new(s.Ox + x, y, s.Oz + z);
            (Vector3 At, int Blocked) Blocked(CharacterCold cold, Vector3 at, int tries)
            {
                cold.BlockedRepaths = (byte)tries;
                object?[] args = [world, new CharacterHot { Position = at, Alive = true, PathCursor = 1, Flags = (ushort)MoveFlags.HasPath }, cold];
                Hook("BlockedPrefix", args);
                return (((CharacterHot)args[1]!).Position, cold.BlockedRepaths);
            }
            CharacterCold Npc(bool player = false) => new() { Name = "npc", IsPlayer = player, Path = [At(395, 350), At(390, 390)], PathStart = At(310, 350), PathExact = int.MaxValue };
            var stuck = At(412, 350);
            var npc = Npc();
            c.That(Blocked(npc, stuck, 2).At == stuck, "tries left: the game's own");
            var back = Blocked(npc, stuck, 3);
            c.That(back.At == At(395, 350) && back.Blocked == 0, "tries used up: on the last point it passed, its tries given back", back.ToString());
            c.That(Blocked(npc, stuck, 3).At == stuck, "not twice within a minute");
            c.That(Blocked(Npc(player: true), stuck, 3).At == stuck, "never the player's");
            c.That(Blocked(Npc(), At(350, 350), 3).At == At(350, 350), "one on the ground stays");
            var beside = Blocked(Npc(), At(403, 380), 3).At;
            c.That(beside.X < s.Ox + 400 && beside.X > s.Ox + 398 || beside == At(395, 350), "one just beside it is back on it", beside.ToString());
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Recover);
            c.That(Blocked(Npc(), stuck, 3).At == stuck, "the switch off: the game's own");
        }),
        ("path fixes: a walker beside the start of its path steps over onto it, not into a hillside", c =>
        {
            var (world, nav, s) = Made(PathFix.Corners, s => s.Rect(300, 300, 400, 400, 0));
            using var _ = world;
            Vector3 At(float x) => new(s.Ox + x, 0, s.Oz + 350);
            Vector2 Over(PathFix on)
            {
                PathFixes.SetTuning(world, on);
                var cold = new CharacterCold { Name = "walker", Path = [At(310), At(390)], PathStart = At(310), PathExact = int.MaxValue };
                var hot = new CharacterHot { Position = At(290), MaxSpeed = 90, Alive = true, Flags = (ushort)MoveFlags.HasPath };
                object?[] args = [nav, At(290), hot, cold, Vector2.Zero, 1 / 30f, false];
                for (int i = 0; i < 9; i++) (args[4], args[6]) = (Vector2.Zero, Hook("WallPostfix", args) is var _ && args[6] is true);
                (args[4], args[6]) = (Vector2.Zero, false);
                Hook("WallPostfix", args);
                return (Vector2)args[4]!;
            }
            var step = Over(PathFix.Corners);
            c.That(step.X > 1 && step.Y == 0, "toward the path's first point", step.ToString());
            c.That(Over(PathFix.None) == Vector2.Zero, "the switch off: held as by the game");
        }),
        ("path fixes: a route's loop is left out", c =>
        {
            var (world, nav, s) = Made(PathFix.Loops, s => s.Rect(0, 0, 800, 800, 0));
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, 0, s.Oz + z);
            PathResult Cut(PathFix on, params Vector3[] points)
            {
                PathFixes.SetTuning(world, on);
                object?[] args = [nav, new PathResult(points)];
                Hook("RoadPostfix", args);
                return (PathResult)args[1]!;
            }
            Vector3[] spur = [At(100, 100), At(200, 100), At(200, 400), At(210, 400), At(210, 100), At(400, 100)];
            var cut = Cut(PathFix.Loops, spur);
            c.That(cut.Points.All(p => p.Z < s.Oz + 110) && cut.Points[0] == spur[0] && cut.Points[^1] == spur[^1], "out and back again: gone",
                string.Join(" ", cut.Points.Select(p => $"{p.X - s.Ox:0},{p.Z - s.Oz:0}")));
            c.That(Cut(PathFix.Loops, At(100, 100), At(200, 100), At(200, 400), At(400, 400)).Points.Count == 4, "a route without one stays");
            c.That(Cut(PathFix.None, spur).Points.Count == spur.Length, "the switch off: the game's route");
        }),
        ("path fixes: small kinks are walked straight", c =>
        {
            var (world, nav, s) = Made(PathFix.Straight, s => s.Rect(0, 0, 800, 800, 0));
            using var _ = world;
            Vector3 At(float x, float z) => new(s.Ox + x, 0, s.Oz + z);
            PathResult Go(params Vector3[] points)
            {
                object?[] args = [nav, new PathResult(points)];
                Hook("FindPathPostfix", args);
                return (PathResult)args[1]!;
            }
            var straight = Go(At(100, 100), At(200, 108), At(300, 95), At(400, 106), At(500, 100));
            c.That(straight.Points.Count == 2, "a pier's zigzag: one line", straight.Points.Count.ToString());
            c.That(Go(At(100, 100), At(200, 150), At(300, 100)).Points.Count == 3, "a real corner stays");
            PathFixes.SetTuning(world, PathFix.None);
            c.That(Go(At(100, 100), At(200, 108), At(300, 95)).Points.Count == 3, "the switch off: the game's path");
        }),
        ("path fixes: a follower far behind asks less often", c =>
        {
            var (world, _, _) = Made(PathFix.Followers, s => s.Rect(0, 0, 800, 800, 0));
            using var _ = world;
            bool Asks(bool busy, float moved, float away)
            {
                Hook("ThinkFollowPrefix", world);
                return (bool)Hook("AskFollowPrefix", new CharacterHot { Goal = new(0, 0) }, busy, new Vector2(moved, 0), away)!;
            }
            c.That(!Asks(true, 30, 1000), "its place moved 30 with 1000 to go: not yet");
            c.That(Asks(true, 200, 1000), "moved 200: yes");
            c.That(Asks(true, 30, 100), "near its place: as the game");
            c.That(Asks(false, 30, 1000), "not on its way: as the game");
            PathFixes.SetTuning(world, PathFix.None);
            c.That(Asks(true, 30, 1000), "the switch off: as the game");
        }),
        ("path fixes: the leader waits for the last of its followers", c =>
        {
            c.Equal(100, PathFixes.Eased(100, 100, 50), "a follower close behind: its own speed");
            c.Equal(50, PathFixes.Eased(100, 120, 50), "12 m behind: that one's speed");
            c.Equal(30, PathFixes.Eased(100, 600, 50), "far behind: 40 percent slower");
            c.Equal(40, PathFixes.Eased(40, 200, 50), "never faster");
            c.Equal(100, PathFixes.Eased(100, 5000, 50), "lost: not waited for");

            var (world, _, s) = Made(PathFix.Wait, s => s.Rect(0, 0, 800, 800, 0));
            using var _ = world;
            CharacterId Put(float x, float speed, CharacterId follows, bool player = true) => world.Characters.Spawn(
                new CharacterHot { Position = new(s.Ox + x, 0, s.Oz + 100), MaxSpeed = speed, Alive = true },
                new CharacterCold { Name = "walker", IsPlayer = player, FollowOrder = follows }, world.Tick);
            var leader = Put(700, 100, CharacterId.None);
            Put(600, 90, leader);
            Put(100, 50, leader);
            var npc = Put(500, 100, CharacterId.None, player: false);
            world.RunTick();
            float Speed(CharacterId who)
            {
                object?[] args = [world, who.Slot, world.Characters.Cold(who.Slot), 100f];
                Hook("SpeedPostfix", args);
                return (float)args[3]!;
            }
            c.That(Speed(leader) is > 29 and < 51, "in the world: slowed by the one 60 m back", Speed(leader).ToString());
            c.Equal(100, Speed(npc), "never an NPC");
            PathFixes.SetTuning(world, PathFix.All & ~PathFix.Wait);
            c.Equal(100, Speed(leader), "the switch off: its own speed");
        }),
        ("path fixes: a far route takes a pier that is not loaded", Pier),
        ("path fixes: what they remember enters the state hash only while one is on", c =>
        {
            var (world, _, _) = Made(PathFix.None, s => s.Rect(0, 0, 800, 800, 0));
            using var _ = world;
            ulong Of()
            {
                var hasher = new StateHasher();
                PathFixes.Hash(world, ref hasher);
                return Convert.ToUInt64(hasher.Value);
            }
            ulong off = Of();
            c.That(off == Convert.ToUInt64(new StateHasher().Value), "off: nothing added");
            PathFixes.SetTuning(world, PathFix.Wait);
            c.That(Of() != off, "on: the switches");
        }),
        ("path fixes: the switches cross the wire, the host's only", c =>
        {
            var settings = new PathfindingSettings { WaitForFollowers = false };
            c.That(PathFixLink.From(settings) == (PathFix.All & ~PathFix.Wait), "every switch on but one", PathFixLink.From(settings).ToString());
            foreach (string key in SavedSettings.PathFixKeys)
            {
                var one = new PathfindingSettings();
                typeof(PathfindingSettings).GetProperty(key)!.SetValue(one, false);
                c.That(BitOperations.PopCount((uint)PathFixLink.From(one)) == PathFixes.Each.Length - 1, key + " is one fix's switch");
            }
            var codec = new PathFixCodec();
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) codec.Write(w, new PathFixCommand(PathFix.Wait | PathFix.Piers) { Tick = 7 });
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            c.That(codec.Read(r, 7) is { Fixes: PathFix.Wait | PathFix.Piers, Tick: 7 }, "unchanged");
            c.That(!PathFixLink.Allow(null!, new PathFixCommand(PathFix.All) { Seat = 1, Tick = 0 }) && PathFixLink.Allow(null!, new PathFixCommand(PathFix.All) { Tick = 0 }), "the host's only");
        }),
        ("path fixes: a 2.4.1 file gets them by its profile", c =>
        {
            foreach (var profile in new[] { PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive })
            {
                var old = new Dictionary<string, string> { ["SettingsLayout"] = "5", ["Profile"] = profile.ToString() };
                var defaults = new PathfindingSettings();
                foreach (string key in ProfileSync.Governed.Except(SavedSettings.PathFixKeys).Append(nameof(PathfindingSettings.RecoverOffMesh)).Append(nameof(PathfindingSettings.WallFloorBand)))
                {
                    object value = key == nameof(PathfindingSettings.WallFloorBand) ? profile != PathProfile.VanillaSafe : ProfileSync.PresetValue(key, profile);
                    if (!Equals(value, typeof(PathfindingSettings).GetProperty(key)!.GetValue(defaults))) old[key] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!;
                }
                var (group, settings, refused) = SettingsTests.Game(old);
                var profiles = new ProfileSync(group, settings);
                var plan = SavedSettings.Plan(settings);
                profiles.Upgrade(plan.Changes);
                profiles.Reconcile();
                c.That(refused.Count == 0 && settings.Profile == profile, $"{profile}: still {profile}", settings.Profile.ToString());
                c.That(PathFixLink.From(settings) == (profile == PathProfile.VanillaSafe ? PathFix.None : PathFix.All), $"{profile}: its fixes", PathFixLink.From(settings).ToString());
                c.That(!plan.Notice && SavedSettings.Plan(settings) == SavedSettings.Migration.None, $"{profile}: once, no notice");
            }
            var custom = SavedSettings.FromJson(SettingsTests.Json(new() { ["SettingsLayout"] = "5", ["Profile"] = "Custom", ["Acceleration"] = "27",
                ["WallFloorBand"] = "false" }), "MeitouPathfinding");
            c.That(custom.Profile == PathProfile.Custom && custom.Acceleration == 27 && PathFixLink.From(custom) == PathFix.All && custom.WallFloorBand,
                "Custom: its values kept, the fixes on");
            var without = SavedSettings.FromJson(SettingsTests.Json(new() { ["SettingsLayout"] = "5", ["Profile"] = "Custom", ["RecoverOffMesh"] = "false" }), "MeitouPathfinding");
            c.That(PathFixLink.From(without) == (PathFix.All & ~PathFix.Recover), "Custom with the recovery off: it stays off", PathFixLink.From(without).ToString());
        }),
    ];

    static void Pier(Checks c)
    {
        // Water from x = 0 to 2000 all along z; a pier 48 wide from shore to shore at z = 0, its west end a ramp up from the beach.
        static float Ground(double x, double z) => x is > 0 and < 2000 ? 40 : 104;
        static Vector3[] Slab(float x0, float y0, float x1, float y1) =>
            [new(x0, y0, -24), new(x1, y1, -24), new(x1, y1, 24), new(x0, y0, -24), new(x1, y1, 24), new(x0, y0, 24)];
        var tops = new Dictionary<(int X, int Z), float>();
        PathFixes.AddTops(tops, [.. Slab(-60, 104, 0, 112), .. Slab(0, 112, 1000, 112)], Quaternion.Identity, Vector3.Zero);
        PathFixes.AddTops(tops, [.. Slab(-500, 0, 560, 0)], Quaternion.Identity, new(1500, 112, 0));
        var decks = PathFixes.Join(tops, Ground);
        c.That(decks.Length == 1 && decks[0].Ends.Count == 2, "three pieces: one deck with a way off at both ends", $"{decks.Length}: {string.Join(",", decks.Select(d => d.Ends.Count))}");
        c.That(PathFixes.Join(tops, (_, _) => 110).Length == 0, "on dry ground it is no deck");

        var all = new PathFixes.Decks(decks, Ground);
        Vector3 west = new(-1500, 104, 900), east = new(3500, 104, 900);
        List<Vector3> Straight(Vector3 a, Vector3 b) => [a, b];
        var over = PathFixes.OverDecks(all, west, east, 7, [west, east], Straight);
        c.That(over is not null && over[0] == west && over[^1] == east && over.Count(p => p.X is > 0 and < 2000 && MathF.Abs(p.Z) < 24 && p.Y == 112) >= 10,
            "the far route goes over it", over is null ? "null" : string.Join(" ", over.Select(p => $"{p.X:0},{p.Y:0},{p.Z:0}")));
        c.That(PathFixes.OverDecks(all, west, west with { Z = -3000 }, 7, [west, west with { Z = -3000 }], Straight) is null, "a dry route stays");
        c.That(PathFixes.OverDecks(all, west with { Z = 20000 }, east with { Z = 20000 }, 7, [west with { Z = 20000 }, east with { Z = 20000 }], Straight) is null, "too far off: not tried");
        Vector3 on = new(1000, 112, 0);
        c.That(PathFixes.OverDecks(all, on, west, 7, [on, west], Straight) is { } off && off.Skip(1).SkipLast(1).All(p => MathF.Abs(p.Z) < 24), "from on the pier: along it to the shore");

        // Through the game's own far route: a navmesh with nothing loaded, and this pier.
        PathFixes.Install(new Harmony("tests.pathfixes"), _ => { });
        var nav = new NavmeshWalkability((x, z) => Ground(x, z));
        using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(new PathService(nav, true))]);
        PathFixes.DecksForTests.AddOrUpdate(nav, all);
        PathFixes.SetTuning(world, PathFix.Piers);
        float Wet(PathResult r)
        {
            float sum = 0;
            for (int i = 1; i < r.Points.Count; i++)
                for (float k = 0.01f; k < 1; k += 0.02f)
                    if (Vector3.Lerp(r.Points[i - 1], r.Points[i], k) is var p && p.X is > 0 and < 2000 && MathF.Abs(p.Z) > 30) sum += Vector3.Distance(r.Points[i - 1], r.Points[i]) / 50;
            return sum;
        }
        long acted = PathFixes.Acted(PathFix.Piers);
        var with = nav.FindPath(west, east);
        c.That(with.Found && Wet(with) < 100 && PathFixes.Acted(PathFix.Piers) > acted, "the game's far route takes the pier", $"{Wet(with):0} wet, {with.Points.Count} points");
        PathFixes.SetTuning(world, PathFix.None);
        var without = nav.FindPath(west, east);
        c.That(without.Found && Wet(without) > 1500, "the switch off: it swims", $"{Wet(without):0} wet");
        c.That(PathFixes.Faults(PathFix.Piers) == 0, "no faults");
        c.That(PathFixes.LookedUp.ContainsKey("NavSystem.UpdatePlayerRoute"), "the game's own reading of the player's buildings is hooked");
    }
}
