using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// One method the guards depend on: patched (the guards run inside it) or an anchor (not patched, but the proof that an answer stays the same
/// reads its code: a change to it could break that proof, so a different IL size turns the guards off).
/// </summary>
public sealed record TargetSpec(string Type, string Name, string[] Parameters, int IlSize, bool Patched)
{
    /// <summary>The method as "Type.Name(parameters)".</summary>
    public override string ToString() => $"{Type.Split('.')[^1]}.{Name}({string.Join(", ", Parameters)})";
}

/// <summary>
/// The outcome of checking one <see cref="TargetSpec"/> on the running MeitouClient.
/// </summary>
public sealed record TargetCheck(TargetSpec Spec, MethodBase? Method, int ActualIl, string? Problem)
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
public sealed record TargetSet(string Versions, TargetSpec FindCorridor, TargetSpec Search, TargetSpec FindPath, TargetSpec NextStart,
    TargetSpec LastSearchReached, TargetSpec[] All)
{
    /// <summary>The patched targets in their roles.</summary>
    public IEnumerable<TargetSpec> Patched => [FindCorridor, Search, FindPath, NextStart, LastSearchReached];
}

/// <summary>
/// The guards' targets on MeitouClient's navmesh search and their check at start, one <see cref="TargetSet"/> per line of versions: each target
/// must exist with the expected parameter types and IL size (the size is the anchor: the same on every version of its set, where the code was
/// read), and a patched one must be too large for the JIT to inline (over 100 bytes of IL, not marked AggressiveInlining: tiered compilation is
/// off, so a caller compiled once with the original inlined would never run the patch). Also the private members the guards read: the search's
/// per-thread scratch and the limits.
/// </summary>
public static class Targets
{
    const string Query = "Meitou.Simulation.Navigation.NavQuery";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";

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
    ]);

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
    ]);

    /// <summary>Every set, newest first.</summary>
    public static readonly TargetSet[] Sets = [From038, Before038];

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
        foreach (var set in sets)
        {
            var checks = set.All.Select(Check).ToList();
            if (checks.All(c => c.Ok)) return (set, checks, null);
            if (best is null || checks.Count(c => !c.Ok) < best.Count(c => !c.Ok)) (best, bestSet) = (checks, set);
        }
        if (best is null) return (null, [], "no target set");
        var bad = best.First(c => !c.Ok);
        return (null, best, $"{bad.Spec} {bad.Problem} (closest: the set for {bestSet!.Versions}; {best.Count(c => !c.Ok)} of {best.Count} targets "
            + $"differ; sets known: {string.Join(", ", sets.Select(x => x.Versions))})");
    }

    /// <summary>Checks <paramref name="spec"/> against the loaded game assembly.</summary>
    public static TargetCheck Check(TargetSpec spec)
    {
        var type = typeof(NavQuery).Assembly.GetType(spec.Type);
        if (type is null) return new(spec, null, 0, "type not found");

        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == spec.Name && m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters))
            .ToList();
        if (methods.Count != 1) return new(spec, null, 0, methods.Count == 0 ? "not found with these parameters" : "ambiguous");

        var m = methods[0];
        int il = m.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0;
        if (il != spec.IlSize) return new(spec, m, il, $"IL size {il}, expected {spec.IlSize}");
        if (spec.Patched && (il <= MaxInlineIl || m.MethodImplementationFlags.HasFlag(MethodImplAttributes.AggressiveInlining)))
            return new(spec, m, il, "could be inlined into its callers");

        return new(spec, m, il, null);
    }

    /// <summary>The method of a check that passed (throws otherwise: callers check first).</summary>
    public static MethodInfo Method(TargetCheck check) => (MethodInfo)(check.Method ?? throw new InvalidOperationException(check.Spec + " not resolved"));
}

/// <summary>
/// Fast access to NavQuery's private members the guards read and call, built once by <see cref="Build"/> (null when one is missing, which turns
/// the guards off): the per-thread scratch and its Exhaustive flag, the private FindCorridor (to run a skipped search when its scratch is read),
/// the clearance rule (Fits), the door rule (IsDoorClosed), Search's iteration count and the two limits.
/// </summary>
sealed class Access
{
    public required Func<object?> Scratch { get; init; }
    public required Action<object, bool> SetExhaustive { get; init; }
    public required Func<object, bool> GetExhaustive { get; init; }
    public required Func<NavQuery, NavRef, Vector3, NavRef, Vector3, NavAgent, bool, string?, long, NavQuery.Corridor?> FindCorridor { get; init; }
    public required Func<NavQuery, NavRef, int, NavRef, float, bool> Fits { get; init; }
    public required Func<NavQuery, ZoneNavMesh, int, bool> IsDoorClosed { get; init; }
    public required Func<object, int> Iterations { get; init; }
    public required int MaxIterations { get; init; }
    public required int SqueezeCluster { get; init; }

    /// <summary>The accessors, or the reason they could not be made.</summary>
    public static (Access? Access, string? Problem) Build(MethodInfo findCorridor, MethodInfo search)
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
