using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// One method the guards depend on: patched (the guards run inside it) or an anchor (not patched, but the proof that an answer stays the same
/// reads its code: a change to it could break that proof, so a different fingerprint turns the guards off). <see cref="IlSize"/> is the size
/// on the versions the set was read on: since 2.1.1 the gate compares the set's canonical fingerprint (<see cref="Gate"/>), not the size; the
/// size is kept for the log and the record.
/// </summary>
public sealed record TargetSpec(string Type, string Name, string[] Parameters, int IlSize, bool Patched)
{
    /// <summary>The method as "Type.Name(parameters)".</summary>
    public override string ToString() => $"{Type.Split('.')[^1]}.{Name}({string.Join(", ", Parameters)})";
}

/// <summary>
/// The outcome of checking one <see cref="TargetSpec"/> on the running MeitouClient.
/// </summary>
public sealed record TargetCheck(TargetSpec Spec, MethodBase? Method, int ActualIl, string? Problem, string? Fingerprint = null)
{
    /// <summary>Whether the method was found as expected.</summary>
    public bool Ok => Problem is null;
}

/// <summary>
/// The guards' targets on one line of MeitouClient versions: the five patched roles and every target checked (patched and anchors). A set is
/// used only when every one of its targets is found exactly as specified.
/// </summary>
/// <param name="Versions">The MeitouClient versions the set was read and proven on.</param>
/// <param name="FindCorridor">The A* entry every navmesh search goes through: patched (skip, memo hit, memo store).</param>
/// <param name="Search">The A* loop: patched with a postfix that reads the iterations it used.</param>
/// <param name="FindPath">The exact path entry that clears the scratch's Exhaustive flag when it finds a start, before it looks for the goal:
/// patched to notice when it cleared the flag without searching (NavQuery.FindPath up to 0.37.0, its private TryFindCorridor from 0.38.1).</param>
/// <param name="NextStart">The off-mesh start tries, the one reader of the scratch's failed region: patched (the skipped search is run first).</param>
/// <param name="LastSearchReached">The ground of the last search, read after the nearest-point search: patched (a remembered search answers it).</param>
/// <param name="All">Every target: the patched ones and the anchors the proof of identical answers reads.</param>
/// <param name="ReachedRanges">From 0.45.0: the ground of the last search as key ranges (NavQuery.LastSearchReachedRanges), the reader that took
/// LastSearchReached's place: patched (a remembered nearest-point search answers it with the ranges it remembered, any other is run first). With
/// it the memo also keeps each search's Exhaustive and HitLimit flags and gives them back with a remembered answer (0.46.1 reads
/// LastSearchExhaustive right after a nearest-point search, without running a skipped one first). Null before 0.45.0.</param>
/// <param name="HitLimit">From 0.41.0: the scratch has a HitLimit flag (a failed search stopped at the iteration limit) beside Exhaustive, set
/// and cleared with it by the game; the guards clear it wherever they clear Exhaustive.</param>
public sealed record TargetSet(string Versions, TargetSpec FindCorridor, TargetSpec Search, TargetSpec FindPath, TargetSpec NextStart,
    TargetSpec LastSearchReached, TargetSpec[] All, TargetSpec? ReachedRanges = null, bool HitLimit = false)
{
    /// <summary>Each target's canonical fingerprint on the versions of this set, by <see cref="TargetSpec.ToString"/> (2.1.1).</summary>
    public IReadOnlyDictionary<string, string> Prints { get; init; } = new Dictionary<string, string>();

    /// <summary>The game's reader list on the versions of this set (<see cref="Gate.Readers"/>, 2.1.1).</summary>
    public IReadOnlyList<string> Readers { get; init; } = [];

    /// <summary>The patched targets in their roles.</summary>
    public IEnumerable<TargetSpec> Patched => ReachedRanges is null
        ? [FindCorridor, Search, FindPath, NextStart, LastSearchReached]
        : [FindCorridor, Search, FindPath, NextStart, LastSearchReached, ReachedRanges];

    /// <summary>Whether the memo keeps the scratch's flags with each search and gives them back (the sets with key ranges).</summary>
    public bool KeepsFlags => ReachedRanges is not null;
}

/// <summary>
/// The guards' targets on MeitouClient's navmesh search and their check at start, one <see cref="TargetSet"/> per line of versions: each target
/// must exist with the expected parameter types and the set's canonical fingerprint (2.1.1; up to 2.1.0 the IL size), a patched one must be too
/// large for the JIT to inline (over 100 bytes of IL, not marked AggressiveInlining: tiered compilation is off, so a caller compiled once with
/// the original inlined would never run the patch), and the game's reader list must be the set's (a new method reading the search scratch
/// turns the guards off). Also the private members the guards read: the search's per-thread scratch and the limits.
/// </summary>
public static class Targets
{
    const string Query = "Meitou.Simulation.Navigation.NavQuery";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";
    const string Mesh = "Meitou.Simulation.Navigation.ZoneNavMesh";
    const string Flood = "Meitou.Simulation.Navigation.GateCodeFlood";

    /// <summary>The largest IL body RyuJIT inlines without AggressiveInlining (DEFAULT_MAX_INLINE_SIZE).</summary>
    public const int MaxInlineIl = 100;

    /// <summary>The A* entry (the same on every version so far).</summary>
    public static readonly TargetSpec FindCorridor = new(Query, "FindCorridor",
        ["NavRef", "Vector3", "NavRef", "Vector3", "NavAgent", "Boolean", "String", "Int64"], 376, true);

    /// <summary>The A* loop (the same on every version so far).</summary>
    public static readonly TargetSpec Search = new(Query, "Search", ["CorridorSearch&", "NavRef", "Boolean", "Int64"], 254, true);

    /// <summary>The exact path entry up to 0.37.0 (from 0.38.1 a 48-byte forwarder to TryFindCorridor).</summary>
    public static readonly TargetSpec FindPath = new(Query, "FindPath", ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&"], 136, true);

    /// <summary>The exact path entry from 0.38.1: FindPath's old body, also behind the new reachability test (TryCanReach).</summary>
    public static readonly TargetSpec TryFindCorridor = new(Query, "TryFindCorridor",
        ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&", "Corridor&"], 137, true);

    /// <summary>The off-mesh start tries (203 bytes on every version so far; 0.38.1 renamed only its closure class).</summary>
    public static readonly TargetSpec NextStart = new(Walk, "NextStart", ["NavQuery", "Vector3", "Vector3", "NavAgent", "NavRef"], 203, true);

    /// <summary>The ground of the last search (the same on every version so far).</summary>
    public static readonly TargetSpec LastSearchReached = new(Query, "LastSearchReached", [], 123, true);

    /// <summary>The search's own steps and scratch readers, the same on every version so far.</summary>
    static readonly TargetSpec[] Core =
    [
        new(Query, "Expand", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32"], 253, false),
        new(Query, "Relax", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32", "NavRef", "Single"], 473, false),
        new(Query, "SqueezeOut", ["CorridorSearch&"], 142, false),
        new(Query, "Fits", ["NavRef", "Int32", "NavRef", "Single"], 36, false),
        new(Query, "Clears", ["NavRef", "NavRef", "Vector3", "Vector3", "Boolean", "Boolean", "Single"], 150, false),
        new(Query, "IsDoorClosed", ["ZoneNavMesh", "Int32"], 48, false),
        new(Query, "AddReachedByFailed", ["HashSet`1"], 96, false),
        new(Query, "AddZonesOfLastSearch", ["HashSet`1"], 99, false),
        new(Query, "FindPathToward", ["Vector3", "Vector3", "NavAgent"], 107, false),
        new(Walk, "Remembered", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32"], 212, false),
    ];

    /// <summary>MeitouClient 0.33.0 to 0.37.0: NavmeshWalkability.FindPath holds the request's whole ladder.</summary>
    public static readonly TargetSet Before038 = new("0.33.0-0.37.0", FindCorridor, Search, FindPath, NextStart, LastSearchReached,
    [
        FindCorridor, Search, FindPath, NextStart, LastSearchReached, .. Core,
        new(Walk, "FindPath", ["Vector3", "Vector3", "NavAgent"], 536, false),
        new(Walk, "Exact", ["NavWorld", "Vector3", "Vector3", "NavAgent"], 216, false),
    ])
    {
        Prints = KnownPrints.GuardsBefore038,
        Readers = KnownPrints.ReadersBefore038,
    };

    /// <summary>
    /// MeitouClient 0.38.1 and 0.40.0: the request's ladder moved into an internal FindPath overload (with road legs), ContinueRoad (the next legs
    /// of a road route), the road walk and UnreachableOrSnap (the nearest-point search and its ground); NavQuery.FindPath's body into
    /// TryFindCorridor. 0.40.0 has every one of these 22 methods with the same IL as 0.38.1 (tokens resolved to names; NavQuery,
    /// NavmeshWalkability, NavWorld, NavDoors, PathService and MovementSystem's search and give-up code unchanged), so it is the same set,
    /// proven again on 0.40.0 (PathfindingLab results il-diff-0.40.txt and engine-0.40.0.txt).
    /// </summary>
    public static readonly TargetSet From038 = new("0.38.1, 0.40.0", FindCorridor, Search, TryFindCorridor, NextStart, LastSearchReached,
    [
        FindCorridor, Search, TryFindCorridor, NextStart, LastSearchReached, .. Core,
        new(Query, "FindPath", ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&"], 48, false),
        new(Query, "TryCanReach", ["Vector3", "Vector3", "NavAgent", "Func`2"], 16, false),
        new(Walk, "FindPath", ["Vector3", "Vector3", "NavAgent", "List`1"], 347, false),
        new(Walk, "Exact", ["NavQuery", "Vector3", "Vector3", "NavAgent", "Boolean"], 254, false),
        new(Walk, "UnreachableOrSnap", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32", "PathResult", "List`1", "RoadWaypoint[]",
            "Int32", "List`1", "RoadExitProof"], 385, false),
        new(Walk, "ContinueRoad", ["Vector3", "Vector3", "RoadWaypoint[]", "Int32", "RoadExitProof", "NavAgent"], 550, false),
        new(Walk, "WalkRoadWaypoints", ["NavWorld&", "Vector3", "Vector3", "RoadWaypoint[]", "Int32", "NavAgent", "Boolean", "Boolean", "Int32",
            "RoadExitProof"], 1303, false),
    ])
    {
        Prints = KnownPrints.Guards038,
        Readers = KnownPrints.Readers038,
    };

    /// <summary>The A* entry from 0.41.0: it also sets the scratch's HitLimit flag (a failed search stopped at the iteration limit).</summary>
    public static readonly TargetSpec FindCorridor041 = FindCorridor with { IlSize = 402 };

    /// <summary>The exact path entry from 0.41.0: it clears HitLimit with Exhaustive before it looks for the goal polygon.</summary>
    public static readonly TargetSpec TryFindCorridor041 = TryFindCorridor with { IlSize = 148 };

    /// <summary>The ground of the last search from 0.45.0 (counts the closed polygons first, then fills an array of that size: the same result).</summary>
    public static readonly TargetSpec LastSearchReached045 = LastSearchReached with { IlSize = 188 };

    /// <summary>The ground of the last search as sorted key ranges, from 0.45.0 (read by UnreachableOrSnap, and from 0.46.1 by LongRoute).</summary>
    public static readonly TargetSpec ReachedRanges045 = new(Query, "LastSearchReachedRanges", [], 345, true);

    /// <summary>
    /// The anchors of From038 the later sets keep as they are: the off-mesh start's failed region now also counts a search that stopped at the
    /// limit (AddReachedByFailed, 104 bytes from 0.41.0) and is given in each set; the rest are the same from 0.38.1 to 0.46.2. Also, from
    /// 0.41.0, the gate flood (GateCodeFlood.Search and AddSearched), the one caller of AddZonesOfLastSearch: it reads the whole scratch after
    /// its own search, which the guards never skip or remember (its walker has DoorsClosed set); and the two road legs that read the scratch's
    /// flags from 0.46.1 (LongRoute, TryPartialRoadStep), with each version's size, so a change in them turns the guards off.
    /// </summary>
    static readonly TargetSpec[] Later =
    [
        new(Query, "Relax", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32", "NavRef", "Single"], 473, false),
        new(Query, "SqueezeOut", ["CorridorSearch&"], 142, false),
        new(Query, "Fits", ["NavRef", "Int32", "NavRef", "Single"], 36, false),
        new(Query, "Clears", ["NavRef", "NavRef", "Vector3", "Vector3", "Boolean", "Boolean", "Single"], 150, false),
        new(Query, "IsDoorClosed", ["ZoneNavMesh", "Int32"], 48, false),
        new(Query, "AddReachedByFailed", ["HashSet`1"], 104, false),
        new(Query, "AddZonesOfLastSearch", ["HashSet`1"], 99, false),
        new(Query, "FindPathToward", ["Vector3", "Vector3", "NavAgent"], 107, false),
        new(Query, "FindPath", ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&"], 48, false),
        new(Query, "TryCanReach", ["Vector3", "Vector3", "NavAgent", "Func`2"], 16, false),
        new(Walk, "FindPath", ["Vector3", "Vector3", "NavAgent", "List`1"], 347, false),
        new(Walk, "Exact", ["NavQuery", "Vector3", "Vector3", "NavAgent", "Boolean"], 254, false),
        new(Walk, "UnreachableOrSnap", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32", "PathResult", "List`1", "RoadWaypoint[]",
            "Int32", "List`1", "RoadExitProof"], 385, false),
        new(Walk, "ContinueRoad", ["Vector3", "Vector3", "RoadWaypoint[]", "Int32", "RoadExitProof", "NavAgent"], 550, false),
        new(Walk, "WalkRoadWaypoints", ["NavWorld&", "Vector3", "Vector3", "RoadWaypoint[]", "Int32", "NavAgent", "Boolean", "Boolean", "Int32",
            "RoadExitProof"], 1303, false),
        new(Flood, "Search", ["Vector3", "Vector3", "HashSet`1"], 101, false),
        new(Flood, "AddSearched", ["HashSet`1"], 107, false),
    ];

    static TargetSpec LongRoute(int il) => new(Walk, "LongRoute", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Boolean", "List`1"], il, false);

    static TargetSpec PartialRoadStep(int il) => new(Walk, "TryPartialRoadStep",
        ["NavWorld&", "NavQuery&", "List`1", "Vector3", "Vector3", "Single", "NavAgent", "Boolean", "Vector3", "Boolean&"], il, false);

    /// <summary>
    /// MeitouClient 0.41.0 and 0.42.0 (the same IL in every target): the search sets HitLimit beside Exhaustive and the exact path entry clears
    /// both; the failed region (AddReachedByFailed, read by NextStart only, after the guards run a skipped search for real) also counts a search
    /// at the limit. Otherwise as 0.40.0 (PathfindingLab results compat-0.41-0.42-report.md, compat-0.43-0.46-report.md, stage3-134-report.md).
    /// </summary>
    public static readonly TargetSet From041 = new("0.41.0, 0.42.0", FindCorridor041, Search, TryFindCorridor041, NextStart, LastSearchReached,
    [
        FindCorridor041, Search, TryFindCorridor041, NextStart, LastSearchReached,
        new(Query, "Expand", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32"], 253, false),
        new(Walk, "Remembered", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32"], 212, false),
        .. Later, LongRoute(582), PartialRoadStep(353),
    ], HitLimit: true)
    {
        Prints = KnownPrints.Guards041,
        Readers = KnownPrints.Readers038,
    };

    /// <summary>The anchors from 0.45.0: the search walks a polygon's edges through ZoneNavMesh.EdgesOf (the neighbours, then the zone's own
    /// links, as before), and the game's unreachable memory keeps key ranges (Remembered tests them with NavKeyRange.Contains).</summary>
    static readonly TargetSpec[] From045Core =
    [
        FindCorridor041, Search, TryFindCorridor041, NextStart, LastSearchReached045, ReachedRanges045,
        new(Query, "Expand", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32"], 155, false),
        new(Mesh, "EdgesOf", ["Int32"], 38, false),
        new(Mesh + "+LocalEdges", "Next", ["Int32&", "Int32&"], 137, false),
        new(Walk, "Remembered", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32"], 211, false),
        .. Later,
    ];

    /// <summary>
    /// MeitouClient 0.45.0: the ground of a nearest-point search is read as key ranges (LastSearchReachedRanges, by UnreachableOrSnap, for the
    /// game's unreachable memory): patched like LastSearchReached, and the memo keeps the ranges with a nearest-point search.
    /// </summary>
    public static readonly TargetSet From045 = new("0.45.0", FindCorridor041, Search, TryFindCorridor041, NextStart, LastSearchReached045,
        [.. From045Core, LongRoute(582), PartialRoadStep(353)], ReachedRanges045, HitLimit: true)
    {
        Prints = KnownPrints.Guards045,
        Readers = KnownPrints.Readers045,
    };

    /// <summary>
    /// MeitouClient 0.46.1, 0.46.2 and 0.47.1 (the same canonical IL in every target): as 0.45.0, and LongRoute and TryPartialRoadStep read the scratch's
    /// Exhaustive flag (NavQuery.get_LastSearchExhaustive, an anchor: too small to patch) right after a nearest-point search that found a path, so
    /// a remembered one gives the flags back as the search left them.
    /// </summary>
    public static readonly TargetSet From046 = new("0.46.1, 0.46.2, 0.47.1", FindCorridor041, Search, TryFindCorridor041, NextStart, LastSearchReached045,
        [.. From045Core, LongRoute(453), PartialRoadStep(417), new(Query, "get_LastSearchExhaustive", [], 18, false)], ReachedRanges045, HitLimit: true)
    {
        Prints = KnownPrints.Guards046,
        Readers = KnownPrints.Readers046,
    };

    /// <summary>Every set, newest first.</summary>
    public static readonly TargetSet[] Sets = [From046, From045, From041, From038, Before038];

    /// <summary>The targets of the set for 0.33.0 to 0.37.0 (kept for callers of 1.2.0).</summary>
    public static TargetSpec[] All => Before038.All;

    /// <summary>
    /// The first of <paramref name="sets"/> whose every target checks out on the running game, with its checks; otherwise null, the checks of the
    /// set that came closest (fewest problems) and why.
    /// </summary>
    public static (TargetSet? Set, IReadOnlyList<TargetCheck> Checks, string? Problem) Resolve(IReadOnlyList<TargetSet>? sets = null)
    {
        sets ??= Sets;
        List<TargetCheck>? best = null;
        TargetSet? bestSet = null;
        string? bestReaders = null;
        foreach (var set in sets)
        {
            var checks = Checks(set);
            string? readers = Gate.ReadersDiffer(set.Readers);
            if (checks.All(c => c.Ok) && readers is null) return (set, checks, null);
            if (best is null || Bad(checks, readers) < Bad(best, bestReaders)) (best, bestSet, bestReaders) = (checks, set, readers);
        }
        if (best is null) return (null, [], "no target set");
        return (null, best, $"{First(best, bestReaders)} (closest: the set for {bestSet!.Versions}; {Bad(best, bestReaders)} of {best.Count + 1} checks "
            + $"differ; sets known: {string.Join(", ", sets.Select(x => x.Versions))})");
    }

    /// <summary>The checks of every target of <paramref name="set"/> against its fingerprints.</summary>
    public static List<TargetCheck> Checks(TargetSet set) => [.. set.All.Select(s => Check(s, set.Prints.GetValueOrDefault(s.ToString()) ?? "none"))];

    /// <summary>How many checks failed: the targets' and the reader list's.</summary>
    internal static int Bad(IReadOnlyList<TargetCheck> checks, string? readers) => checks.Count(c => !c.Ok) + (readers is null ? 0 : 1);

    /// <summary>The first failed check, as the log line names it.</summary>
    internal static string First(IReadOnlyList<TargetCheck> checks, string? readers) =>
        checks.FirstOrDefault(c => !c.Ok) is { } bad ? $"{bad.Spec} {bad.Problem}" : readers ?? "?";

    /// <summary>
    /// Checks <paramref name="spec"/> against the loaded game assembly: found once with these parameters, too large to be inlined if patched, and,
    /// with <paramref name="print"/>, with that canonical fingerprint (null: not compared, for callers that only need the method).
    /// </summary>
    public static TargetCheck Check(TargetSpec spec) => Check(spec, null);

    /// <inheritdoc cref="Check(TargetSpec)"/>
    public static TargetCheck Check(TargetSpec spec, string? print)
    {
        var type = typeof(NavQuery).Assembly.GetType(spec.Type);
        if (type is null) return new(spec, null, 0, "type not found");

        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == spec.Name && m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters))
            .ToList();
        if (methods.Count != 1) return new(spec, null, 0, methods.Count == 0 ? "not found with these parameters" : "ambiguous");

        var m = methods[0];
        int il = m.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0;
        string actual = Gate.Fingerprint(m);
        if (print is not null && actual != print)
            return new(spec, m, il, $"fingerprint {actual}, expected {print} (IL size {il}; {spec.IlSize} on the checked versions)", actual);
        if (spec.Patched && (il <= MaxInlineIl || m.MethodImplementationFlags.HasFlag(MethodImplAttributes.AggressiveInlining)))
            return new(spec, m, il, "could be inlined into its callers", actual);

        return new(spec, m, il, null, actual);
    }

    /// <summary>The method of a check that passed (throws otherwise: callers check first).</summary>
    public static MethodInfo Method(TargetCheck check) => (MethodInfo)(check.Method ?? throw new InvalidOperationException(check.Spec + " not resolved"));
}

/// <summary>
/// Fast access to NavQuery's private members the guards read and call, built once by <see cref="Build"/> (null when one is missing, which turns
/// the guards off): the per-thread scratch and its Exhaustive flag, the private FindCorridor (to run a skipped search when its scratch is read),
/// the clearance rule (Fits), the door rule (IsDoorClosed), Search's iteration count and the two limits; from 0.41.0 the scratch's HitLimit
/// flag, and from 0.45.0 the game's own LastSearchReachedRanges (the memo keeps its answer for a nearest-point search).
/// </summary>
sealed class Access
{
    public required Func<object?> Scratch { get; init; }
    public required Action<object, bool> SetExhaustive { get; init; }
    public required Func<object, bool> GetExhaustive { get; init; }

    /// <summary>The scratch's HitLimit flag (null before 0.41.0, whose scratch has none).</summary>
    public Action<object, bool>? SetHitLimit { get; init; }
    public Func<object, bool>? GetHitLimit { get; init; }

    /// <summary>NavQuery.LastSearchReachedRanges (a NavKeyRange[], as an object: the type is new in 0.45.0); null before 0.45.0.</summary>
    public Func<object>? ReachedRanges { get; init; }

    /// <summary>Sets both flags (HitLimit only where the scratch has it).</summary>
    public void SetFlags(object scratch, bool exhaustive, bool hitLimit)
    {
        SetExhaustive(scratch, exhaustive);
        SetHitLimit?.Invoke(scratch, hitLimit);
    }
    public required Func<NavQuery, NavRef, Vector3, NavRef, Vector3, NavAgent, bool, string?, long, NavQuery.Corridor?> FindCorridor { get; init; }
    public required Func<NavQuery, NavRef, int, NavRef, float, bool> Fits { get; init; }
    public required Func<NavQuery, ZoneNavMesh, int, bool> IsDoorClosed { get; init; }
    public required Func<object, int> Iterations { get; init; }
    public required int MaxIterations { get; init; }
    public required int SqueezeCluster { get; init; }

    /// <summary>The accessors, or the reason they could not be made.</summary>
    /// <param name="hitLimit">Whether the set's scratch has the HitLimit flag (required then).</param>
    /// <param name="ranges">The set's LastSearchReachedRanges, or null.</param>
    public static (Access? Access, string? Problem) Build(MethodInfo findCorridor, MethodInfo search, bool hitLimit = false, MethodInfo? ranges = null)
    {
        try
        {
            var q = typeof(NavQuery);
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            var scratchField = q.GetField("s_searchScratch", BindingFlags.NonPublic | BindingFlags.Static);
            var scratchType = q.GetNestedType("SearchScratch", BindingFlags.NonPublic);
            var exhaustive = scratchType?.GetField("Exhaustive");
            if (scratchField is null || scratchType is null || exhaustive?.FieldType != typeof(bool) || scratchField.FieldType != scratchType)
                return (null, "NavQuery's search scratch is not as expected");
            if (scratchField.GetCustomAttribute<ThreadStaticAttribute>() is null) return (null, "the search scratch is not per thread");
            var hit = hitLimit ? scratchType.GetField("HitLimit") : null;
            if (hitLimit && hit?.FieldType != typeof(bool)) return (null, "the search scratch has no HitLimit flag");
            if (ranges is not null && (!ranges.IsStatic || ranges.GetParameters().Length != 0 || !ranges.ReturnType.IsArray))
                return (null, "LastSearchReachedRanges is not as expected");

            var tuple = search.ReturnType;
            var item3 = tuple.GetField("Item3");
            if (!tuple.IsValueType || item3?.FieldType != typeof(int)) return (null, "Search's result has no iteration count");

            if (q.GetField("MaxIterations", any)?.GetRawConstantValue() is not int max || max <= 0) return (null, "NavQuery.MaxIterations not found");
            if (q.GetField("SqueezeCluster", any)?.GetRawConstantValue() is not int squeeze || squeeze <= 0) return (null, "NavQuery.SqueezeCluster not found");

            var fits = q.GetMethod("Fits", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(NavRef), typeof(int), typeof(NavRef), typeof(float)]);
            var door = q.GetMethod("IsDoorClosed", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(ZoneNavMesh), typeof(int)]);
            if (fits?.ReturnType != typeof(bool) || door?.ReturnType != typeof(bool)) return (null, "NavQuery's clearance or door rule not found");

            return (new Access
            {
                Scratch = Emit<Func<object?>>("Scratch", typeof(object), [], il =>
                {
                    il.Emit(OpCodes.Ldsfld, scratchField);
                    il.Emit(OpCodes.Ret);
                }),
                SetExhaustive = Emit<Action<object, bool>>("SetExhaustive", typeof(void), [typeof(object), typeof(bool)], il =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Castclass, scratchType);
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Stfld, exhaustive);
                    il.Emit(OpCodes.Ret);
                }),
                GetExhaustive = Emit<Func<object, bool>>("GetExhaustive", typeof(bool), [typeof(object)], il =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Castclass, scratchType);
                    il.Emit(OpCodes.Ldfld, exhaustive);
                    il.Emit(OpCodes.Ret);
                }),
                SetHitLimit = hit is null ? null : Emit<Action<object, bool>>("SetHitLimit", typeof(void), [typeof(object), typeof(bool)], il =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Castclass, scratchType);
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Stfld, hit);
                    il.Emit(OpCodes.Ret);
                }),
                GetHitLimit = hit is null ? null : Emit<Func<object, bool>>("GetHitLimit", typeof(bool), [typeof(object)], il =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Castclass, scratchType);
                    il.Emit(OpCodes.Ldfld, hit);
                    il.Emit(OpCodes.Ret);
                }),
                ReachedRanges = ranges is null ? null : Emit<Func<object>>("ReachedRanges", typeof(object), [], il =>
                {
                    il.Emit(OpCodes.Call, ranges);
                    il.Emit(OpCodes.Ret);
                }),
                Iterations = Emit<Func<object, int>>("Iterations", typeof(int), [typeof(object)], il =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Unbox, tuple);
                    il.Emit(OpCodes.Ldfld, item3);
                    il.Emit(OpCodes.Ret);
                }),
                FindCorridor = findCorridor.CreateDelegate<Func<NavQuery, NavRef, Vector3, NavRef, Vector3, NavAgent, bool, string?, long, NavQuery.Corridor?>>(),
                Fits = fits.CreateDelegate<Func<NavQuery, NavRef, int, NavRef, float, bool>>(),
                IsDoorClosed = door.CreateDelegate<Func<NavQuery, ZoneNavMesh, int, bool>>(),
                MaxIterations = max,
                SqueezeCluster = squeeze,
            }, null);
        }
        catch (Exception e)
        {
            return (null, $"{e.GetType().Name}: {e.Message}");
        }
    }

    static T Emit<T>(string name, Type result, Type[] parameters, Action<ILGenerator> body) where T : Delegate
    {
        var dm = new DynamicMethod("MeitouPathfinding." + name, result, parameters, typeof(Access).Module, skipVisibility: true);
        body(dm.GetILGenerator());
        return dm.CreateDelegate<T>();
    }
}
