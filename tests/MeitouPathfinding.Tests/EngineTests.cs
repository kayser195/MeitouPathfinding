using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Navigation;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>
/// A zone mesh made of axis-aligned rectangles (each a polygon, corners counter-clockwise seen from above: edge 0 faces -Z, 1 +X, 2 +Z, 3 -X)
/// with shared corners, so wall corners are found as the game finds them; rectangles that share a whole edge are neighbours.
/// </summary>
sealed class Synth(ZoneCoordinate zone)
{
    readonly List<Vector3> _vertices = [];
    readonly Dictionary<(float, float, float), int> _index = [];
    readonly List<int[]> _polygons = [];
    readonly List<byte> _areas = [];
    readonly List<string?> _doors = [];
    public readonly ZoneCoordinate Zone = zone;
    public readonly float Ox = (float)WorldLayout.ZoneOrigin(zone).X, Oz = (float)WorldLayout.ZoneOrigin(zone).Z;

    /// <summary>A rectangle (zone-relative), height <paramref name="y"/>; returns its polygon.</summary>
    public int Rect(float x0, float z0, float x1, float z1, float y = 0, byte area = NavArea.Ground, string? door = null)
    {
        _polygons.Add([V(x0, y, z0), V(x1, y, z0), V(x1, y, z1), V(x0, y, z1)]);
        _areas.Add(area);
        _doors.Add(door);
        return _polygons.Count - 1;
    }

    /// <summary>A room split at the given cuts (zone-relative); returns its polygons.</summary>
    public List<int> Room(float[] xs, float[] zs, float y = 0)
    {
        var cells = new List<int>();
        for (int j = 0; j + 1 < zs.Length; j++)
            for (int i = 0; i + 1 < xs.Length; i++) cells.Add(Rect(xs[i], zs[j], xs[i + 1], zs[j + 1], y));
        return cells;
    }

    int V(float x, float y, float z)
    {
        var key = (Ox + x, y, Oz + z);
        if (_index.TryGetValue(key, out int i)) return i;
        _vertices.Add(new(Ox + x, y, Oz + z));
        return _index[key] = _vertices.Count - 1;
    }

    /// <summary>The middle of polygon <paramref name="p"/> (world position).</summary>
    public Vector3 Middle(int p) => (_vertices[_polygons[p][0]] + _vertices[_polygons[p][2]]) / 2;

    /// <summary>The mesh: neighbours where two rectangles share a whole edge (same two corners).</summary>
    public ZoneNavMesh Build()
    {
        var edges = new Dictionary<(int, int), (int Polygon, int Edge)>();
        var neighbours = _polygons.Select(p => new[] { -1, -1, -1, -1 }).ToArray();
        for (int p = 0; p < _polygons.Count; p++)
            for (int k = 0; k < 4; k++)
            {
                int a = _polygons[p][k], b = _polygons[p][(k + 1) % 4];
                if (edges.TryGetValue((b, a), out var other))
                {
                    neighbours[p][k] = other.Polygon;
                    neighbours[other.Polygon][other.Edge] = p;
                }
                else edges[(a, b)] = (p, k);
            }

        var mesh = new ZoneNavMesh
        {
            ZoneX = Zone.X,
            ZoneZ = Zone.Y,
            Vertices = [.. _vertices],
            Polygons = [.. _polygons],
            Neighbours = neighbours,
            Areas = [.. _areas],
            Kept = Enumerable.Repeat(true, _polygons.Count).ToArray(),
            BoundsMin = new(Ox, Oz),
            BoundsMax = new(Ox + WorldLayout.ZoneSize, Oz + WorldLayout.ZoneSize),
        };
        var ids = _doors.Where(d => d is not null).Distinct().ToArray();
        if (ids.Length > 0)
        {
            Set(mesh, nameof(ZoneNavMesh.DoorIds), ids);
            Set(mesh, nameof(ZoneNavMesh.DoorOf), _doors.Select(d => d is null ? -1 : Array.IndexOf(ids, d)).ToArray());
        }
        return mesh;
    }

    static void Set(object o, string property, object value) => o.GetType().GetProperty(property)!.GetSetMethod(true)!.Invoke(o, [value]);
}

/// <summary>
/// The test town: room A (35 cells) with a neck 10 wide to room B, a neck 6 wide to room C, a door 20 wide to room E (building "house"), and a
/// room D on its own. At radius class 4 (8 needed): A, B, E and the necks to them are one region, C and its neck others; at 6 (12): B apart too;
/// above 10: E apart too.
/// </summary>
sealed class Town
{
    public readonly ZoneNavMesh Mesh;
    public readonly NavWorld World;
    public readonly List<int> A, B, C, D, E;
    public readonly int N1, N2, Door;
    readonly Synth _s;

    public Town(float neck2 = 6)
    {
        var s = _s = new Synth(new ZoneCoordinate(3, 3));
        float h = neck2 / 2;
        // A: x 300..400, z 300..400; cuts at the necks' sides.
        A = s.Room([300, 320, 340, 345, 355, 360, 380, 400], [300, 310, 330, 350 - h, 350 + h, 370, 400]);
        N1 = s.Rect(345, 400, 355, 420);
        B = s.Room([300, 320, 340, 345, 355, 360, 380, 400], [420, 440, 460, 480, 500, 520]);
        N2 = s.Rect(400, 350 - h, 420, 350 + h);
        C = s.Room([420, 440, 460, 480, 500, 520], [300, 320, 340, 350 - h, 350 + h, 360, 380, 400]);
        Door = s.Rect(280, 310, 300, 330, area: NavArea.Door, door: "house");
        E = s.Room([180, 200, 220, 240, 260, 280], [300, 310, 330, 350, 400]);
        D = s.Room([700, 720, 740, 760, 780, 800], [700, 720, 740, 760, 780, 800]);
        Mesh = s.Build();
        World = NavWorld.Empty.With(Mesh);
    }

    public Vector3 At(int p) => _s.Middle(p);
}

/// <summary>
/// The engine guards (1.2.0): region labels on small made-up meshes, the radius ladder, doors, a world swapped for a new one, the memo, the
/// fall-through while labels are not ready, the refusal when a target differs, faults, the settings keys, threads, and running beside
/// MeitouPathTelemetry's probes. Every guarded answer is compared with the game's own (guards off).
/// </summary>
static class EngineTests
{
    public static IEnumerable<(string, Action<Checks>)> All =>
    [
        ("engine: radius ladder", Ladder),
        ("engine: only what is gone turns a guard off, and only that guard", Refused),
        ("engine: any one target's code changed: both guards stay on, no notice, answers checked", Mutated),
        ("engine: installs on this version", Installs),
        ("engine: labels per radius class", Labels),
        ("engine: labels across a zone border", Border),
        ("engine: hopeless searches skipped, answers the same", Skips),
        ("engine: a start the search squeezes out of is not skipped", Squeeze),
        ("engine: doors (labels open, answers the same shut)", Doors),
        ("engine: labels not ready fall through", NotReady),
        ("engine: a new world gets new labels", Swap),
        ("engine: memo hit, miss, invalidation", MemoHits),
        ("engine: memo bound", MemoBound),
        ("engine: changed code: answers checked against the game's own search, right ones keep the guards on", SelfCheck),
        ("engine: changed code: one wrong answer turns that guard off and the game's own answer is used", SelfCheckWrong),
        ("engine: a reader of the search the guards do not know gets the game's own state", UnknownReader),
        ("engine: scratch readers see the game's state", Scratch),
        ("engine: the scratch's flags and key ranges the game's", FlagsAndRanges),
        ("engine: settings keys", SettingsKeys),
        ("engine: thread stress", Threads),
        ("engine: beside MeitouPathTelemetry's probes", Telemetry),
        ("engine: faults turn the guards off", Faults),
    ];

    static Harmony? s_harmony;
    static readonly NavAgent Human = NavAgent.Human;

    static void Ensure()
    {
        if (EngineGuards.Guard.State == GuardState.Active && EngineGuards.Remember.State == GuardState.Active) return;
        EngineGuards.ResetForTests();
        EngineGuards.Install(s_harmony ??= new Harmony("tests.engine"), new EngineOptions(), _ => { });
        SearchMemo.MinIterations = 1;
    }

    /// <summary>A path's points bit for bit, with its outcome.</summary>
    static string Key(PathResult p) =>
        $"{p.Found}|{p.Unreachable}|{(p.Found ? p.Exact : -1)}|" + string.Join(";", p.Points.Select(v =>
            $"{BitConverter.SingleToInt32Bits(v.X)},{BitConverter.SingleToInt32Bits(v.Y)},{BitConverter.SingleToInt32Bits(v.Z)}"));

    /// <summary>The answer with the guards off and with both on (labels ready, memo cleared).</summary>
    static (string Off, string On) Both(Func<PathResult> ask, NavWorld world, float radius)
    {
        EngineGuards.Switch(false, false);
        string off = Key(ask());
        EngineGuards.Labels!.BuildNow(world, RadiusClasses.For(radius));
        EngineGuards.Memo!.Clear();
        EngineGuards.Switch(true, true);
        string on = Key(ask());
        EngineGuards.Switch(false, false);
        return (off, on);
    }

    static void Ladder(Checks c)
    {
        c.That(RadiusClasses.For(4) == Array.IndexOf(RadiusClasses.All, 4f), "radius 4 takes class 4");
        c.That(RadiusClasses.For(4.5f) == Array.IndexOf(RadiusClasses.All, 4.5f), "radius 4.5 (the squeeze retry) takes class 4.5");
        c.That(RadiusClasses.All[RadiusClasses.For(3.99f)] == 3, "3.99 takes class 3 (never one above the radius)");
        c.That(RadiusClasses.All[RadiusClasses.For(6.25f)] == 6, "6.25 (a Bonedog under Aggressive) takes class 6");
        c.That(RadiusClasses.All[RadiusClasses.For(22.8f)] == 22, "22.8 takes class 22");
        c.That(RadiusClasses.All[RadiusClasses.For(400)] == 36, "a huge radius takes the largest class");
        c.That(RadiusClasses.For(1.9f) == -1 && RadiusClasses.For(float.NaN) == -1, "below the first class or NaN: no class (no guard)");
        for (int i = 1; i < RadiusClasses.All.Length; i++) c.That(RadiusClasses.All[i] > RadiusClasses.All[i - 1], "classes ascend");
    }

    static void Refused(Checks c)
    {
        // The real install first: the patches are made once per process, for the targets it finds then.
        Ensure();
        var current = Targets.Current;
        (GuardState Skip, GuardState Memo, List<string> Log) Try(TargetSet set)
        {
            var log = new List<string>();
            EngineGuards.ResetForTests();
            EngineGuards.Install(s_harmony ??= new Harmony("tests.engine"), new EngineOptions(), log.Add, set);
            return (EngineGuards.Guard.State, EngineGuards.Remember.State, log);
        }

        // The search's entry gone: neither guard can run.
        var (skip, memo, log) = Try(current with { FindCorridor = current.FindCorridor with { Name = "FindCorridorRenamed" } });
        c.That(skip == GuardState.Refused && memo == GuardState.Refused && EngineGuards.Set is null, "the entry gone: both off", $"{skip} {memo}");
        c.That(EngineGuards.Guard.Why == "NavQuery.FindCorridorRenamed is gone", "the reason names it", EngineGuards.Guard.Why);
        c.That(log.Count(l => l.Contains("left out")) == 1, "logged once", string.Join(" / ", log));
        EngineGuards.Switch(true, true);
        c.That(!EngineGuards.Running.Guard && !EngineGuards.Running.Memo, "a refused guard cannot be switched on");
        string? notice = Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember);
        Console.WriteLine("  notice (both gone): " + notice);
        c.That(GateTests.DoesNotFit(notice, "skip hopeless searches and remember repeated requests"), "the notice", notice);

        // Another parameter in it: the same.
        (skip, memo, _) = Try(current with { FindCorridor = current.FindCorridor with { Parameters = [.. current.FindCorridor.Parameters, "Single"] } });
        c.That(skip == GuardState.Refused && memo == GuardState.Refused && EngineGuards.Guard.Why == "NavQuery.FindCorridor no longer fits", "another parameter: both off",
            EngineGuards.Guard.Why);

        // The A* loop gone (its iteration count): only the memo is off.
        (skip, memo, log) = Try(current with { Search = current.Search with { Name = "SearchRenamed" } });
        c.That(skip == GuardState.Active && memo == GuardState.Refused && EngineGuards.Running is (true, false), "the iteration count gone: only the memo off",
            $"{skip} {memo}");
        notice = Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember);
        c.That(GateTests.DoesNotFit(notice, "remember repeated requests") && !notice!.Contains("skip"), "the notice names the memo only", notice);
        var shown = new InForceTexts();
        Ui.EngineRows.Fill(shown, EngineGuards.Counters with { Checked = 0 }, EngineGuards.Guard, EngineGuards.Remember);
        c.That(shown.Engine.StartsWith("skip hopeless searches active; remember repeated requests off: does not fit this MeitouClient (see the log); ") && shown.Engine.Length <= 300,
            "the row", shown.Engine);

        // What neither guard needs: both stay on.
        (skip, memo, _) = Try(current with { LastSearchReached = current.LastSearchReached with { Name = "Gone1" }, ReachedRanges = current.ReachedRanges with { Name = "Gone2" },
            NextStart = current.NextStart with { Name = "Gone3" } });
        c.That(skip == GuardState.Active && memo == GuardState.Active && Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember) is null,
            "readers gone: both on, no notice", $"{skip} {memo}");

        var inline = new TargetSpec("Meitou.Simulation.Navigation.NavQuery", "Fits", ["NavRef", "Int32", "NavRef", "Single"], 36, Patched: true);
        c.That(Targets.Check(inline).Problem?.Contains("inlined") == true, "a small patched target is refused as inlinable", Targets.Check(inline).Problem);
        EngineGuards.ResetForTests();
        EngineGuards.Install(s_harmony!, new EngineOptions(false, false), log.Add);
        c.That(EngineGuards.Guard.State == GuardState.Off && EngineGuards.Remember.State == GuardState.Off, "both off in the settings: nothing installed");
        EngineGuards.ResetForTests();
    }

    /// <summary>
    /// Every target, one at a time, with another fingerprint, as on a MeitouClient whose method changed: both guards install and run, there is no
    /// notice, the log names the method, and the guards check their answers.
    /// </summary>
    static void Mutated(Checks c)
    {
        var current = Targets.Current;
        int on = 0;
        foreach (var target in current.All)
        {
            var log = new List<string>();
            EngineGuards.ResetForTests();
            EngineGuards.Install(s_harmony!, new EngineOptions(), log.Add, GateTests.Reprinted(current, target));
            bool ok = EngineGuards.Running is (true, true) && EngineGuards.Checking && EngineGuards.Changed.Any(n => n.EndsWith("." + target.Name))
                && Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember) is null && log.Count == 1 && log[0].Contains(target.Name) && log[0].Contains("stay on");
            c.That(ok, $"{target} changed: both on, checked, no notice", string.Join(" / ", log));
            if (ok) on++;
        }
        c.That(on == current.All.Length, $"all {current.All.Length} targets", on.ToString());
        EngineGuards.ResetForTests();
        Ensure();
    }

    /// <summary>The whole answers with the check on: every one of the first 32 a guard gives is run for real, then one in 16.</summary>
    static void SelfCheck(Checks c)
    {
        Ensure();
        var t = new Town();
        EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));
        EngineGuards.Memo!.Clear();
        EngineGuards.Switch(false, false);
        string noWay = Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human)), way = Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.B[^1]), Human));
        EngineGuards.Checking = true;
        try
        {
            EngineGuards.Switch(true, true);
            var before = EngineGuards.Counters;
            int wrong = 0;
            for (int i = 0; i < 64; i++)
            {
                if (Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human)) != noWay) wrong++;
                if (Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.B[^1]), Human)) != way) wrong++;
            }
            var k = EngineGuards.Counters;
            c.That(wrong == 0, "every answer the game's own", wrong.ToString());
            // Skips: 64 answers, 32 + 2 checked. The memo: the first search is stored, 63 answers, 32 + 1 checked.
            c.That(k.Checked - before.Checked == 34 + 33 && k.Skipped - before.Skipped == 30 && k.MemoHits - before.MemoHits == 30, "the first 32 of each, then one in 16",
                $"{k.Checked - before.Checked} {k.Skipped - before.Skipped} {k.MemoHits - before.MemoHits}");
            c.That(EngineGuards.Running is (true, true) && k.Faults == before.Faults, "both guards still on");
        }
        finally
        {
            EngineGuards.Checking = false;
            EngineGuards.Switch(false, false);
        }
    }

    static NavQuery.Corridor? s_made;

    static void MadeUp(ref NavQuery.Corridor? __result)
    {
        if (s_made is not null) __result = s_made;
    }

    /// <summary>The game's search made to answer otherwise (a patch before the guards' own postfix), as after a change the guards' proof no longer holds for.</summary>
    static void SelfCheckWrong(Checks c)
    {
        var find = Targets.Method(Targets.Check(Targets.FindCorridor));
        var other = new Harmony("tests.engine.madeup");
        var made = typeof(EngineTests).GetMethod(nameof(MadeUp), BindingFlags.NonPublic | BindingFlags.Static)!;
        other.Patch(find, postfix: new HarmonyMethod(made) { priority = Priority.High });
        try
        {
            foreach (bool skip in new[] { true, false })
            {
                EngineGuards.ResetForTests();
                Ensure();
                var t = new Town();
                EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));
                EngineGuards.Memo!.Clear();
                EngineGuards.Switch(true, true);
                PathResult Ask() => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(skip ? t.D[0] : t.B[^1]), Human);
                if (!skip) Ask();
                EngineGuards.Checking = true;
                var goal = t.At(t.A[3]);
                s_made = new NavQuery.Corridor([new(0, t.A[0]), new(0, t.A[1])], t.At(t.A[0]), t.At(t.A[1]), 2);
                var answer = Ask();
                s_made = null;
                c.That(answer.Found && Vector3.Distance(answer.Points[^1], t.At(t.A[1])) < 1, "the game's own answer is the one used", Key(answer));
                c.That(EngineGuards.Running == (!skip, skip), $"only {(skip ? "skipping" : "the memo")} is off", EngineGuards.Running.ToString());
                c.That((skip ? EngineGuards.Guard : EngineGuards.Remember).State == GuardState.Faulted, "for the session");
                string? notice = Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember);
                if (skip) Console.WriteLine("  notice (wrong answer): " + notice);
                c.That(notice?.Contains(skip ? ": skip hopeless searches off: one of its answers" : ": remember repeated requests off: one of its answers") == true, "the notice says why", notice);
            }
        }
        finally
        {
            s_made = null;
            other.Unpatch(find, made);
            EngineGuards.ResetForTests();
            Ensure();
        }
    }

    /// <summary>
    /// The reader hook: which of the game's methods it takes when the reader list or a reader's code is not the known one. The methods it takes are
    /// the ones that read the scratch by a member too small to hook, never the search's own steps.
    /// </summary>
    static void UnknownReader(Checks c)
    {
        var current = Targets.Current;
        var next = Targets.Check(current.NextStart).Method;
        // Every reader known on the version of the table; on another the new ones only.
        var known = EngineGuards.UnknownReaders(current, next);
        c.That(known.All(m => m.DeclaringType!.Name == "GateCodeFlood"), "no reader but the gate flood's is unknown", string.Join(", ", known.Select(m => m.Name)));
        // No reader known: all are hooked.
        var all = EngineGuards.UnknownReaders(current with { Readers = [] }, null).Select(m => m.Name).Order().ToList();
        c.That(all.Contains("LongRoute") && all.Contains("TryPartialRoadStep") && all.Contains("NextStart") && all.Contains("AddSearched"), "all the readers", string.Join(", ", all));
        c.That(!all.Contains("FindCorridor") && !all.Contains("Search") && !all.Contains("TryFindCorridor"), "never the search itself", string.Join(", ", all));
        // One known reader's code changed: it is hooked.
        var longRoute = current.All.First(s => s.Name == "LongRoute");
        c.That(EngineGuards.UnknownReaders(GateTests.Reprinted(current, longRoute), next).Any(m => m.Name == "LongRoute"), "a known reader whose code changed");
        EngineGuards.ResetForTests();
        Ensure();
    }

    static void Installs(Checks c)
    {
        Ensure();
        c.That(EngineGuards.Set == Targets.Current && EngineGuards.Changed.Count == 0 && !EngineGuards.Checking, "the known code: nothing to check",
            string.Join(", ", EngineGuards.Changed));
        c.That(EngineGuards.Guard.State == GuardState.Active && EngineGuards.Remember.State == GuardState.Active, "both active");
    }

    static void Labels(Checks c)
    {
        Ensure();
        var t = new Town();
        WorldLabels L(float r) => EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(r));
        NavRef P(int p) => new(0, p);
        var l3 = L(3);
        c.That(l3.Same(P(t.A[0]), P(t.B[^1])) && l3.Same(P(t.A[0]), P(t.C[^1])) && l3.Same(P(t.A[0]), P(t.E[0])), "class 3: A, B, C, E one region");
        c.That(!l3.Same(P(t.A[0]), P(t.D[0])), "class 3: D apart");
        var l4 = L(4);
        c.That(l4.Same(P(t.A[0]), P(t.B[^1])) && l4.Same(P(t.A[0]), P(t.E[0])), "class 4: A, B, E one region (neck 10, door 20)");
        c.That(!l4.Same(P(t.A[0]), P(t.C[0])) && !l4.Same(P(t.A[0]), P(t.N2)), "class 4: the 6-wide neck and C apart");
        c.That(l4.SizeOf(l4.Of(P(t.A[0]))) == t.A.Count + t.B.Count + t.E.Count + 2, "class 4: A's region size", l4.SizeOf(l4.Of(P(t.A[0]))).ToString());
        c.That(L(4.5f).Same(P(t.A[0]), P(t.B[0])), "class 4.5: neck 10 still passes (9 needed)");
        var l6 = L(6);
        c.That(!l6.Same(P(t.A[0]), P(t.B[0])) && l6.Same(P(t.A[0]), P(t.E[0])), "class 6: B apart, E still joined through the door");
        var l10 = L(10);
        c.That(l10.Same(P(t.A[0]), P(t.E[0])), "class 10: the 20-wide door passes exactly");
        c.That(!L(12).Same(P(t.A[0]), P(t.E[0])), "class 12: E apart");
        c.That(l4.Of(new NavRef(5, 0)) == -1 && l4.Of(new NavRef(0, 99999)) == -1, "a polygon outside the world has no region");
    }

    static void Border(Checks c)
    {
        Ensure();
        var west = new Synth(new ZoneCoordinate(10, 10));
        var east = new Synth(new ZoneCoordinate(11, 10));
        float edge = WorldLayout.ZoneSize;
        var a = west.Room([edge - 100, edge - 50, edge], [1000, 1050, 1100]);
        var b = east.Room([0, 50, 100], [1000, 1050, 1100]);
        var high = east.Room([0, 50, 100], [2000, 2050, 2100], y: 20);
        west.Room([edge - 100, edge - 50, edge], [2000, 2050, 2100]);
        var world = NavWorld.Empty.With(west.Build()).With(east.Build());
        var labels = EngineGuards.Labels!.BuildNow(world, RadiusClasses.For(4));
        int sw = world.Mesh(0).ZoneX == 10 ? 0 : 1, se = 1 - sw;
        c.That(labels.Same(new NavRef(sw, a[0]), new NavRef(se, b[^1])), "rooms either side of the border at one height: one region");
        c.That(!labels.Same(new NavRef(sw, a[0]), new NavRef(se, high[0])), "a room 20 higher across the border: apart (not linked)");
        EngineGuards.Switch(false, false);
        var q = new NavQuery(world);
        var off = Key(q.FindPath(west.Middle(a[0]), east.Middle(b[^1]), Human));
        c.That(off.StartsWith("True"), "the game finds the way across the border", off[..Math.Min(20, off.Length)]);
        var (o, on) = Both(() => new NavQuery(world).FindPath(west.Middle(a[0]), east.Middle(high[0]), Human), world, 4);
        c.That(o == on, "the hopeless search across the border: same answer");
    }

    static void Skips(Checks c)
    {
        Ensure();
        var t = new Town();
        var before = EngineGuards.Counters;
        foreach (var (name, from, to) in new[] { ("A to B", t.A[0], t.B[^1]), ("A to C", t.A[0], t.C[^1]), ("A to D", t.A[3], t.D[5]), ("B to E", t.B[2], t.E[1]) })
        {
            var (off, on) = Both(() => new NavQuery(t.World).FindPath(t.At(from), t.At(to), Human), t.World, 4);
            c.That(off == on, $"{name}: same answer", $"{on} vs {off}");
            var (offT, onT) = Both(() => new NavQuery(t.World).FindPathToward(t.At(from), t.At(to), Human), t.World, 4);
            c.That(offT == onT, $"{name}, nearest point: same answer");
        }
        var k = EngineGuards.Counters;
        c.That(k.Skipped - before.Skipped == 2, "A to C and A to D skipped (2)", (k.Skipped - before.Skipped).ToString());
        c.That(k.SkippedPolygons - before.SkippedPolygons == 2L * (t.A.Count + t.B.Count + t.E.Count + 2), "polygons saved: A's region twice",
            (k.SkippedPolygons - before.SkippedPolygons).ToString());
        var wide = Human with { Radius = 6.25f };
        var (o6, n6) = Both(() => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.B[^1]), wide), t.World, 6.25f);
        c.That(o6 == n6 && o6.StartsWith("False"), "radius 6.25 to B (neck 10 too narrow): same answer, none");
    }

    static void Squeeze(Checks c)
    {
        Ensure();
        var t = new Town();
        var before = EngineGuards.Counters;
        // A walker in the 6-wide neck at radius 4: its region at class 4 is the neck alone, but the game's search squeezes out of a dead end of
        // at most 32 polygons, so it reaches A: never skipped.
        var (off, on) = Both(() => new NavQuery(t.World).FindPath(t.At(t.N2), t.At(t.A[0]), Human), t.World, 4);
        c.That(off == on && off.StartsWith("True"), "out of the narrow neck: the game's path, found", off[..Math.Min(30, off.Length)]);
        var k = EngineGuards.Counters;
        c.That(k.Skipped == before.Skipped && k.KeptSqueeze > before.KeptSqueeze, "not skipped: kept for the squeeze",
            $"skipped {k.Skipped - before.Skipped}, squeeze {k.KeptSqueeze - before.KeptSqueeze}");
    }

    static void Doors(Checks c)
    {
        Ensure();
        var t = new Town();
        var doors = new NavDoors();
        var labels = EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));
        doors.Close("house");
        c.That(labels.Same(new NavRef(0, t.A[0]), new NavRef(0, t.E[0])), "labels keep the shut door open (sound whatever the doors do)");
        var (offShut, onShut) = Both(() => new NavQuery(t.World, doors).FindPath(t.At(t.A[0]), t.At(t.E[0]), Human), t.World, 4);
        c.That(offShut == onShut && offShut.StartsWith("False"), "through the shut door: same answer, none");
        doors.Open("house");
        var (offOpen, onOpen) = Both(() => new NavQuery(t.World, doors).FindPath(t.At(t.A[0]), t.At(t.E[0]), Human), t.World, 4);
        c.That(offOpen == onOpen && offOpen.StartsWith("True"), "through the open door: same answer, found");
        var shut = Human with { DoorsClosed = true };
        var before = EngineGuards.Counters;
        var (offC, onC) = Both(() => new NavQuery(t.World, doors).FindPath(t.At(t.A[0]), t.At(t.D[0]), shut), t.World, 4);
        c.That(offC == onC && EngineGuards.Counters.Skipped == before.Skipped, "a closed-doors agent (the gate labelling's): never skipped");
        doors.Close("house");
        var (offIn, onIn) = Both(() => new NavQuery(t.World, doors).FindPath(t.At(t.Door), t.At(t.D[0]), Human), t.World, 4);
        c.That(offIn == onIn, "a walker standing in the shut door: same answer");
    }

    static void NotReady(Checks c)
    {
        Ensure();
        var t = new Town();
        EngineGuards.Switch(false, false);
        string off = Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human));
        EngineGuards.Switch(true, false);
        var before = EngineGuards.Counters;
        string on = Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human));
        var k = EngineGuards.Counters;
        c.That(on == off && k.NotReady == before.NotReady + 1 && k.Skipped == before.Skipped, "labels not ready: searched as normal, same answer",
            $"not ready +{k.NotReady - before.NotReady}, skipped +{k.Skipped - before.Skipped}");
        c.That(EngineGuards.Labels!.WaitIdle(TimeSpan.FromSeconds(30)), "the background labelling finishes");
        c.That(EngineGuards.Labels.Peek(t.World, RadiusClasses.For(4)) is not null, "the labels were made off this thread");
        string later = Key(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human));
        c.That(later == off && EngineGuards.Counters.Skipped == k.Skipped + 1, "once ready: skipped, same answer");
        EngineGuards.Switch(false, false);
    }

    static void Swap(Checks c)
    {
        Ensure();
        var narrow = new Town(neck2: 6);
        var wide = new Town(neck2: 10);
        EngineGuards.Labels!.BuildNow(narrow.World, RadiusClasses.For(4));
        // A new world (as the game publishes after any navmesh change) where the neck to C is wide enough: the old labels say C is apart, the
        // new world's must say it is not.
        EngineGuards.Switch(false, false);
        string off = Key(new NavQuery(wide.World).FindPath(wide.At(wide.A[0]), wide.At(wide.C[^1]), Human));
        EngineGuards.Switch(true, true);
        string notReady = Key(new NavQuery(wide.World).FindPath(wide.At(wide.A[0]), wide.At(wide.C[^1]), Human));
        EngineGuards.Labels.WaitIdle(TimeSpan.FromSeconds(30));
        var labels = EngineGuards.Labels.BuildNow(wide.World, RadiusClasses.For(4));
        string ready = Key(new NavQuery(wide.World).FindPath(wide.At(wide.A[0]), wide.At(wide.C[^1]), Human));
        EngineGuards.Switch(false, false);
        c.That(off.StartsWith("True") && notReady == off && ready == off, "the new world's path to C: found, same answer before and after its labels");
        c.That(labels.Same(new NavRef(0, wide.A[0]), new NavRef(0, wide.C[0])), "the new world's labels join A and C");
        c.That(!EngineGuards.Labels.Peek(narrow.World, RadiusClasses.For(4))!.Same(new NavRef(0, narrow.A[0]), new NavRef(0, narrow.C[0])),
            "the old world's labels are its own");
        var control = DropOnly();
        for (int i = 0; i < 5 && control.TryGetTarget(out _); i++) GC.Collect();
        if (control.TryGetTarget(out _))
        {
            c.That(true, "a world without labels is not collected here either: the memory check is left to the lab");
            Console.WriteLine("note: a dropped world is not collected in this runner even without labels; the label memory check did not run");
            return;
        }
        var weak = MakeAndDrop();
        for (int i = 0; i < 5 && weak.TryGetTarget(out _); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        c.That(!weak.TryGetTarget(out _), "a dropped world's labels go with it (memory bounded)");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static WeakReference<NavWorld> DropOnly() => new(new Town().World);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static WeakReference<NavWorld> MakeAndDrop()
    {
        var t = new Town();
        EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));
        return new WeakReference<NavWorld>(t.World);
    }

    static void MemoHits(Checks c)
    {
        Ensure();
        var t = new Town();
        var doors = new NavDoors();
        PathResult Ask(Vector3 to) => new NavQuery(t.World, doors).FindPath(t.At(t.A[0]), to, Human);
        EngineGuards.Switch(false, false);
        string off = Key(Ask(t.At(t.B[^1])));
        EngineGuards.Memo!.Clear();
        EngineGuards.Switch(false, true);
        var k0 = EngineGuards.Counters;
        string first = Key(Ask(t.At(t.B[^1])));
        string second = Key(Ask(t.At(t.B[^1])));
        var k1 = EngineGuards.Counters;
        c.That(first == off && second == off, "remembered answer: the same");
        c.That(k1.MemoHits == k0.MemoHits + 1, "the second identical request is a memo hit", (k1.MemoHits - k0.MemoHits).ToString());
        Ask(t.At(t.B[^1]) + new Vector3(0.5f, 0, 0));
        c.That(EngineGuards.Counters.MemoHits == k1.MemoHits, "another goal point: a miss");
        doors.Close("elsewhere");
        string afterDoor = Key(Ask(t.At(t.B[^1])));
        c.That(EngineGuards.Counters.MemoHits == k1.MemoHits && afterDoor == off, "a door flipped (version raised): a miss, same answer");
        c.That(EngineGuards.Memo.Count == 1, "the store after the door flip dropped the older version's entries", EngineGuards.Memo.Count.ToString());
        var other = new Town();
        EngineGuards.Switch(false, false);
        string otherOff = Key(new NavQuery(other.World, doors).FindPath(other.At(other.A[0]), other.At(other.B[^1]), Human));
        EngineGuards.Switch(false, true);
        var k2 = EngineGuards.Counters;
        string otherOn = Key(new NavQuery(other.World, doors).FindPath(other.At(other.A[0]), other.At(other.B[^1]), Human));
        c.That(EngineGuards.Counters.MemoHits == k2.MemoHits && otherOn == otherOff, "an equal mesh in a new world: a miss (keyed on the instance)");
        var wide = Human with { Radius = 4.5f };
        string wideOff = Key(new NavQuery(other.World, doors).FindPath(other.At(other.A[0]), other.At(other.B[^1]), wide));
        c.That(EngineGuards.Counters.MemoHits == k2.MemoHits, "another radius: a miss");
        EngineGuards.Switch(false, false);
        c.That(wideOff == Key(new NavQuery(other.World, doors).FindPath(other.At(other.A[0]), other.At(other.B[^1]), wide)), "and the same answer");
    }

    static void MemoBound(Checks c)
    {
        var memo = new SearchMemo { MaxEntries = 3, MaxReached = 10 };
        var t = new Town();
        MemoKey K(int i) => new(t.World, null, 0, new NavRef(0, i), default, new NavRef(0, 1), default, Human, false, null);
        for (int i = 0; i < 5; i++) memo.Store(K(i), new MemoEntry(null, default, default, 5, null));
        c.That(memo.Count == 3 && memo.Evicted == 2, "five stored, bound three: two evicted", $"{memo.Count}, {memo.Evicted}");
        c.That(memo.Find(K(0)) is null && memo.Find(K(4)) is not null, "the oldest went first");
        memo.Find(K(2));
        memo.Store(K(5), new MemoEntry(null, default, default, 5, null));
        c.That(memo.Find(K(2)) is not null && memo.Find(K(3)) is null, "a recent hit is kept (least recently used out)");
        memo.Store(K(6), new MemoEntry(null, default, default, 5, new long[8]));
        memo.Store(K(7), new MemoEntry(null, default, default, 5, new long[8]));
        c.That(memo.ReachedHeld <= 10, "the ground held stays within its bound", memo.ReachedHeld.ToString());
        var other = new Town();
        memo.Store(new MemoKey(other.World, null, 0, new NavRef(0, 1), default, new NavRef(0, 1), default, Human, false, null),
            new MemoEntry(null, default, default, 5, null));
        c.That(memo.Count == 1 && memo.Cleared >= 1, "a store on another world drops the rest", memo.Count.ToString());
        var a = new MemoKey(t.World, null, 0, default, new Vector3(0f, 0, 0), default, default, Human, false, null);
        var b = new MemoKey(t.World, null, 0, default, new Vector3(-0f, 0, 0), default, default, Human, false, null);
        c.That(!a.Equals(b), "points compare bit for bit (-0 is not 0)");
    }

    static void Scratch(Checks c)
    {
        Ensure();
        var t = new Town();
        EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));
        // After a skipped search the ground the game reads (LastSearchReached) and the failed region (AddReachedByFailed, after the search is
        // run for real as NextStart's prefix does) are the game's own.
        (long[] Ground, long[] Failed) Read(bool on, Action ask)
        {
            EngineGuards.Memo!.Clear();
            EngineGuards.Switch(on, on);
            new NavQuery(t.World).FindPath(t.At(t.B[0]), t.At(t.B[1]), Human);
            ask();
            var ground = NavQuery.LastSearchReached();
            ask();
            EngineGuards.MaterializeForTests();
            var failed = new HashSet<long>();
            NavQuery.AddReachedByFailed(failed);
            EngineGuards.Switch(false, false);
            return (ground, [.. failed.Order()]);
        }

        foreach (var (name, ask) in new (string, Action)[]
        {
            ("hopeless exact search", () => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human)),
            ("nearest point (remembered, twice)", () => new NavQuery(t.World).FindPathToward(t.At(t.A[0]), t.At(t.D[0]), Human)),
            ("found path", () => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.E[2]), Human)),
        })
        {
            var off = Read(false, ask);
            var on = Read(true, ask);
            c.That(off.Ground.SequenceEqual(on.Ground), $"{name}: LastSearchReached the game's", $"{on.Ground.Length} vs {off.Ground.Length}");
            c.That(off.Failed.SequenceEqual(on.Failed), $"{name}: AddReachedByFailed the game's", $"{on.Failed.Length} vs {off.Failed.Length}");
        }

        // A skipped search, then FindPath finding a start but no goal (it clears Exhaustive without searching): the failed region is empty, as
        // the game's.
        (long[] Ground, long[] Failed) Cleared(bool on)
        {
            EngineGuards.Switch(on, on);
            new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human);
            new NavQuery(t.World).FindPath(t.At(t.A[0]), new Vector3(-100000, 0, -100000), Human);
            EngineGuards.MaterializeForTests();
            var failed = new HashSet<long>();
            NavQuery.AddReachedByFailed(failed);
            var ground = NavQuery.LastSearchReached();
            EngineGuards.Switch(false, false);
            return (ground, [.. failed.Order()]);
        }
        var co = Cleared(false);
        var cn = Cleared(true);
        c.That(co.Failed.SequenceEqual(cn.Failed) && co.Ground.SequenceEqual(cn.Ground), "a goal not found after a skipped search: the game's scratch",
            $"failed {cn.Failed.Length} vs {co.Failed.Length}");
        c.That(EngineGuards.Counters.Materialized > 0, "skipped searches were run for their scratch");
    }

    static readonly FieldInfo? s_scratch = typeof(NavQuery).GetField("s_searchScratch", BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>A flag of this thread's search scratch (null: no scratch).</summary>
    static bool? Flag(string name)
    {
        var scratch = s_scratch?.GetValue(null);
        return scratch?.GetType().GetField(name)?.GetValue(scratch) as bool?;
    }

    static void Poke(string name, bool value)
    {
        var scratch = s_scratch?.GetValue(null);
        scratch?.GetType().GetField(name)?.SetValue(scratch, value);
    }

    /// <summary>NavQuery.LastSearchReachedRanges' answer as text.</summary>
    static string Ranges() => string.Join(";",
        ((Array)typeof(NavQuery).GetMethod("LastSearchReachedRanges", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!).Cast<object>());

    /// <summary>NavQuery.LastSearchExhaustive, what the road legs read.</summary>
    static bool LastSearchExhaustive() =>
        (bool)typeof(NavQuery).GetMethod("get_LastSearchExhaustive", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;

    /// <summary>
    /// After a skipped exact search, a remembered nearest-point search (asked twice), a found path, and a remembered nearest-point search asked
    /// again on a thread that has no scratch yet, the flags (kept with the memo) and the key ranges the game reads are the ones its own search leaves.
    /// </summary>
    static void FlagsAndRanges(Checks c)
    {
        Ensure();
        var t = new Town();
        EngineGuards.Labels!.BuildNow(t.World, RadiusClasses.For(4));

        string Read(bool on, Action ask, int times, bool kept)
        {
            EngineGuards.Memo!.Clear();
            EngineGuards.Switch(on, on);
            new NavQuery(t.World).FindPath(t.At(t.B[0]), t.At(t.B[1]), Human);
            Poke("HitLimit", true); // a stale flag from an older search at the limit
            for (int i = 0; i < times; i++) ask();
            // Read straight after, as the game's readers do: the ranges (patched) first, then the flags.
            string ranges = Ranges();
            string flags = kept ? $"{Flag("Exhaustive")}/{Flag("HitLimit")}/{LastSearchExhaustive()}" : "-";
            string hit = $"{Flag("HitLimit")}";
            EngineGuards.Switch(false, false);
            return $"ranges {ranges} | flags {flags} | hit after a skip {hit}";
        }

        foreach (var (name, ask, times, kept) in new (string, Action, int, bool)[]
        {
            // The public FindCorridor (as Propose and the gate flood reach it): no entry clears the flags before the search is skipped.
            ("hopeless exact search (skipped)", () => new NavQuery(t.World).FindCorridor(new NavRef(0, t.A[0]), t.At(t.A[0]), new NavRef(0, t.D[0]),
                t.At(t.D[0]), Human, false), 1, false),
            ("hopeless exact path (skipped)", () => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.D[0]), Human), 1, false),
            ("nearest point (remembered, twice)", () => new NavQuery(t.World).FindPathToward(t.At(t.A[0]), t.At(t.D[0]), Human), 2, true),
            ("found path", () => new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.E[2]), Human), 1, true),
        })
        {
            // After a skipped search only HitLimit is compared raw (the game's readers run the search first); after a remembered or real one the
            // flags too.
            var off = Read(false, ask, times, kept);
            var on = Read(true, ask, times, kept);
            c.That(off == on, $"{name}: the game's ranges and flags", $"{on} vs {off}");
        }

        // The memo kept a nearest-point search on this thread; asked again on a thread with no scratch yet, the flags are still the game's.
        string Fresh(bool on)
        {
            EngineGuards.Memo!.Clear();
            EngineGuards.Switch(on, on);
            new NavQuery(t.World).FindPathToward(t.At(t.A[0]), t.At(t.D[0]), Human);
            string result = "";
            var thread = new Thread(() =>
            {
                new NavQuery(t.World).FindPathToward(t.At(t.A[0]), t.At(t.D[0]), Human);
                result = $"{Ranges()} | {Flag("Exhaustive")}/{Flag("HitLimit")}/{LastSearchExhaustive()}";
            });
            thread.Start();
            thread.Join();
            EngineGuards.Switch(false, false);
            return result;
        }
        string fo = Fresh(false), fn = Fresh(true);
        c.That(fo == fn, "a remembered search on a thread with no scratch yet: the game's flags and ranges", $"{fn} vs {fo}");
        c.That(EngineGuards.Counters.Faults == 0, "no faults", EngineGuards.Counters.Faults.ToString());
    }

    static void SettingsKeys(Checks c)
    {
        var s = new PathfindingSettings();
        c.That(s.SkipHopelessSearches && s.RememberRepeatedRequests, "both guards on by default");
        string[] old =
        [
            "Profile", "TuneBodies", "WideFootprintScale", "HumanFootprint", "SettingsLayout", "FixPlaceholderRaces", "ScaleBySize", "Acceleration",
            "AvoidHazards", "HazardAvoidance", "HazardLiftBelow", "PlayerRoads", "RoadPreference", "RacesInForce", "RoutesInForce", "ShowInForce",
        ];
        var keys = typeof(PathfindingSettings).GetProperties().Where(p => p.GetCustomAttribute<Meitou.Modding.SettingAttribute>() is not null)
            .Select(p => p.Name).ToHashSet();
        foreach (string k in old) c.That(keys.Contains(k), $"old key {k} kept");
        foreach (string k in new[] { "SkipHopelessSearches", "RememberRepeatedRequests", "EngineSkipped", "EngineRemembered", "EngineLabels", "EngineState" })
            c.That(keys.Contains(k), $"new key {k}");
        c.That(PathfindingSettings.RestartOnly.Contains("SkipHopelessSearches") && PathfindingSettings.RestartOnly.Contains("RememberRepeatedRequests"),
            "the guards' settings say next start");
        c.That(!Ui.ProfileSync.Governed.Contains("SkipHopelessSearches") && !Ui.ProfileSync.Governed.Contains("RememberRepeatedRequests"),
            "no profile governs the guards");
        string json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["modSettings"] = new Dictionary<string, object> { ["MeitouPathfinding"] = new Dictionary<string, string> { ["SkipHopelessSearches"] = "false" } },
        });
        var read = SavedSettings.FromJson(json, "MeitouPathfinding");
        c.That(!read.SkipHopelessSearches && read.RememberRepeatedRequests, "a saved false is read");
        var shown = new InForceTexts();
        Ui.EngineRows.Fill(shown, new EngineCounters(3, 300000, 2, 0, 0, 0, 0, 4, 400000, 3, 9, 0, 12, 5.5, 1.2, 0),
            (GuardState.Active, null), (GuardState.Refused, "x"));
        c.That(shown.Skipped.StartsWith("3 searches") && shown.Engine == "skip hopeless searches active; remember repeated requests off: does not fit "
            + "this MeitouClient (see the log); 0 faults", "the rows' texts", shown.Engine);
        c.That(Ui.EngineRows.Notice((GuardState.Active, null), (GuardState.Active, null)) is null
            && Ui.EngineRows.Notice((GuardState.Faulted, "3 faults"), (GuardState.Off, null))!.Contains("3 faults"), "the notice only for a guard not running");
    }

    static void Threads(Checks c)
    {
        Ensure();
        var towns = new[] { new Town(), new Town(neck2: 10) };
        var rng = new Random(9);
        var asks = new List<(Town T, Vector3 From, Vector3 To, NavAgent Agent, bool Toward)>();
        for (int i = 0; i < 3000; i++)
        {
            // A third asked again (a walker re-asking), so the memo answers on other threads than the one that stored.
            if (i > 100 && rng.Next(3) == 0)
            {
                asks.Add(asks[rng.Next(asks.Count)]);
                continue;
            }
            var t = towns[rng.Next(2)];
            var all = t.A.Concat(t.B).Concat(t.C).Concat(t.D).Concat(t.E).Append(t.N1).Append(t.N2).ToList();
            var agent = Human with { Radius = new[] { 3f, 4, 4.5f, 6.25f, 11 }[rng.Next(5)] };
            asks.Add((t, t.At(all[rng.Next(all.Count)]), t.At(all[rng.Next(all.Count)]), agent, rng.Next(3) == 0));
        }
        string Ask((Town T, Vector3 From, Vector3 To, NavAgent Agent, bool Toward) a)
        {
            var q = new NavQuery(a.T.World);
            var p = a.Toward ? q.FindPathToward(a.From, a.To, a.Agent) : q.FindPath(a.From, a.To, a.Agent);
            return Key(p) + "|" + string.Join(",", NavQuery.LastSearchReached().Take(50));
        }
        EngineGuards.Switch(false, false);
        var serial = asks.Select(Ask).ToArray();
        EngineGuards.Memo!.Clear();
        EngineGuards.Switch(true, true);
        var before = EngineGuards.Counters;
        var parallel = new string[asks.Count];

        // One town after the other: the memo holds one navmesh at a time and starts afresh on another, so with the two towns interleaved a
        // re-ask found its entry only when no ask of the other town ran in between (a handful of hits, sometimes none: timing, not the guards).
        foreach (var town in towns)
        {
            int[] mine = [.. Enumerable.Range(0, asks.Count).Where(i => asks[i].T == town)];
            Parallel.For(0, mine.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, j => parallel[mine[j]] = Ask(asks[mine[j]]));
        }
        EngineGuards.Switch(false, false);
        var k = EngineGuards.Counters;
        int differ = Enumerable.Range(0, asks.Count).Count(i => serial[i] != parallel[i]);
        c.That(differ == 0, "3000 requests on 8 threads, guards on (labels made in the background meanwhile): every answer and ground the game's",
            differ.ToString());
        c.That(k.Faults == before.Faults, "no faults");
        c.That(k.Skipped > before.Skipped && k.MemoHits > before.MemoHits, "both guards worked", $"skipped {k.Skipped - before.Skipped}, hits {k.MemoHits - before.MemoHits}");
    }

    static void Telemetry(Checks c)
    {
        Ensure();
        string path = Path.Combine(AppContext.BaseDirectory, "../../../../../../MeitouPathTelemetry/bin/Release/MeitouPathTelemetry/MeitouPathTelemetry.dll");
        if (!File.Exists(path))
        {
            c.That(true, "MeitouPathTelemetry not built: skipped");
            Console.WriteLine("note: MeitouPathTelemetry's build not found, the together test did not run (" + Path.GetFullPath(path) + ")");
            return;
        }
        var asm = Assembly.LoadFrom(path);
        var install = asm.GetTypes().First(t => t.Name == "ProbeSet").GetMethod("Install", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
        var log = new List<string>();
        install.Invoke(null, [new Harmony("tests.telemetry"), (Action<string>)log.Add]);
        c.That(log.Any(l => l.StartsWith("probes:")), "the telemetry probes installed", string.Join(" / ", log));
        var t = new Town();
        foreach (var (from, to) in new[] { (t.A[0], t.D[0]), (t.A[0], t.B[^1]), (t.N2, t.A[2]) })
        {
            var (off, on) = Both(() => new NavQuery(t.World).FindPath(t.At(from), t.At(to), Human), t.World, 4);
            c.That(off == on, "with the telemetry probes too: same answer");
        }
        c.That(EngineGuards.Counters.Faults == 0, "no faults beside the probes");
        c.That(!log.Any(l => l.Contains("left out")), "every telemetry probe stayed in", string.Join(" / ", log.Where(l => l.Contains("left out"))));
    }

    static void Faults(Checks c)
    {
        Ensure();
        EngineGuards.Switch(true, true);
        for (int i = 0; i < EngineGuards.FaultLimit; i++) EngineGuards.Fault("a test", new InvalidOperationException("boom"));
        c.That(EngineGuards.Guard.State == GuardState.Faulted && EngineGuards.Remember.State == GuardState.Faulted, "faulted after the limit");
        c.That(!EngineGuards.Running.Guard && !EngineGuards.Running.Memo, "and off");
        var t = new Town();
        c.That(new NavQuery(t.World).FindPath(t.At(t.A[0]), t.At(t.B[^1]), Human).Found, "the game's search still answers");
        c.That(Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember)?.Contains("faults") == true, "the notice says why");
        EngineGuards.ResetForTests();
        Ensure();
        c.That(EngineGuards.Guard.State == GuardState.Active, "installed again (tests only)");
    }
}
