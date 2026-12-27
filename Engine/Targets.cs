using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// One method the guards use: patched (the guards run inside it) or an anchor (not patched, but the proof that an answer stays the same read its
/// code). Since 2.3.0 changed code in either turns nothing off: it makes the guards check their answers against the game's own while running
/// (<see cref="EngineGuards"/>). <see cref="IlSize"/>: the size when the set was read, for the record.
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
/// The guards' targets: the six patched roles and every method the proof of identical answers read, with the fingerprints and readers of the
/// MeitouClient version they were read on.
/// </summary>
/// <param name="Versions">The MeitouClient version the set was read and proven on.</param>
/// <param name="FindCorridor">The A* entry every navmesh search goes through: patched (skip, memo hit, memo store).</param>
/// <param name="Search">The A* loop: patched with a postfix that reads the iterations it used.</param>
/// <param name="FindPath">The exact path entry that clears the scratch's flags when it finds a start, before it looks for the goal: patched to
/// notice when it cleared them without searching (NavQuery.TryFindCorridor).</param>
/// <param name="NextStart">The off-mesh start tries, the one reader of the scratch's failed region: patched (the skipped search is run first).</param>
/// <param name="LastSearchReached">The ground of the last search as polygon keys: patched (a skipped or remembered search is run first).</param>
/// <param name="ReachedRanges">The ground of the last search as key ranges (NavQuery.LastSearchReachedRanges), read after a nearest-point search:
/// patched (a remembered nearest-point search answers it with the ranges it remembered, any other is run first).</param>
/// <param name="All">Every target: the patched ones and the anchors the proof of identical answers reads.</param>
public sealed record TargetSet(string Versions, TargetSpec FindCorridor, TargetSpec Search, TargetSpec FindPath, TargetSpec NextStart,
    TargetSpec LastSearchReached, TargetSpec ReachedRanges, TargetSpec[] All)
{
    /// <summary>Each target's canonical fingerprint on the set's version, by <see cref="TargetSpec.ToString"/> (2.1.1).</summary>
    public IReadOnlyDictionary<string, string> Prints { get; init; } = new Dictionary<string, string>();

    /// <summary>The game's reader list on the set's version (<see cref="Gate.Readers"/>, 2.1.1).</summary>
    public IReadOnlyList<string> Readers { get; init; } = [];

    /// <summary>The patched targets in their roles.</summary>
    public IEnumerable<TargetSpec> Patched => [FindCorridor, Search, FindPath, NextStart, LastSearchReached, ReachedRanges];

    /// <summary>The memo keeps the scratch's Exhaustive and HitLimit flags with each search and gives them back (the lab's identity run asks).</summary>
    public bool KeepsFlags => true;
}

/// <summary>
/// The guards' targets on MeitouClient's navmesh search and how they are found (2.3.0: by name and by what the guards need of them, whatever the
/// version; up to 2.2.0 every method body had to be the checked version's). A patched one must be too large for the JIT to inline (over 100
/// bytes of IL, not marked AggressiveInlining: tiered compilation is off, so a caller compiled once with the original inlined would never run
/// the patch).
/// </summary>
public static class Targets
{
    const string Query = "Meitou.Simulation.Navigation.NavQuery";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";
    const string Mesh = "Meitou.Simulation.Navigation.ZoneNavMesh";
    const string Scratch = Query + "+SearchScratch";

    /// <summary>The oldest MeitouClient the mod runs on (meitou.json's gameVersion, the reference package).</summary>
    public const string OldestGame = "0.49.1";

    /// <summary>The largest IL body RyuJIT inlines without AggressiveInlining (DEFAULT_MAX_INLINE_SIZE).</summary>
    public const int MaxInlineIl = 100;

    /// <summary>The A* entry: it sets the scratch's Exhaustive and HitLimit flags.</summary>
    public static readonly TargetSpec FindCorridor = new(Query, "FindCorridor",
        ["NavRef", "Vector3", "NavRef", "Vector3", "NavAgent", "Boolean", "String", "Int64"], 403, true);

    /// <summary>The A* loop.</summary>
    public static readonly TargetSpec Search = new(Query, "Search", ["CorridorSearch&", "NavRef", "Boolean", "Int64"], 269, true);

    /// <summary>The exact path entry, behind NavQuery.FindPath and the reachability test (TryCanReach): it clears both flags before it looks for
    /// the goal polygon.</summary>
    public static readonly TargetSpec TryFindCorridor = new(Query, "TryFindCorridor",
        ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&", "Corridor&"], 148, true);

    /// <summary>The off-mesh start tries.</summary>
    public static readonly TargetSpec NextStart = new(Walk, "NextStart", ["NavQuery", "Vector3", "Vector3", "NavAgent", "NavRef"], 203, true);

    /// <summary>The ground of the last search, as polygon keys.</summary>
    public static readonly TargetSpec LastSearchReached = new(Query, "LastSearchReached", [], 142, true);

    /// <summary>The ground of the last search as sorted key ranges (read by UnreachableOrSnap and LongRoute).</summary>
    public static readonly TargetSpec ReachedRanges = new(Query, "LastSearchReachedRanges", [], 299, true);

    /// <summary>
    /// The guards' targets, with the code of MeitouClient <see cref="KnownPrints.Version"/>. The anchors are the search's own steps; its node
    /// table; the scratch's readers; and the request's ladder and road legs. LongRoute and TryPartialRoadStep read the scratch's Exhaustive flag
    /// right after a nearest-point search that found a path, so a remembered one gives the flags back as the search left them. The gate flood
    /// (GateCodeFlood) is not here (2.3.0): its walker has DoorsClosed set, a search the guards never skip or remember.
    /// </summary>
    public static readonly TargetSet Current = new(KnownPrints.Version, FindCorridor, Search, TryFindCorridor, NextStart, LastSearchReached, ReachedRanges,
    [
        FindCorridor, Search, TryFindCorridor, NextStart, LastSearchReached, ReachedRanges,
        new(Query, "Expand", ["CorridorSearch&", "Int32", "ZoneNavMesh", "Int32"], 165, false),
        new(Query, "Relax", ["CorridorSearch&", "Int32", "ZoneNavMesh", "Int32", "NavRef", "Single"], 493, false),
        new(Query, "Descends", ["SearchScratch", "Int32", "Int32"], 29, false),
        new(Query, "SqueezeOut", ["CorridorSearch&"], 110, false),
        new(Scratch, "TryGetNode", ["Int64", "Int32&"], 85, false),
        new(Scratch, "AddNode", ["Int64", "Int32"], 298, false),
        new(Scratch, "HashKey", ["Int64"], 23, false),
        new(Scratch, "Take", ["NavRef", "Vector3", "Single", "Single"], 159, false),
        new(Scratch, "At", ["Int32"], 28, false),
        new(Scratch, "get_Count", [], 7, false),
        new(Scratch, "Reset", [], 144, false),
        new(Mesh, "EdgesOf", ["Int32"], 38, false),
        new(Mesh + "+LocalEdges", "Next", ["Int32&", "Int32&"], 137, false),
        new(Query, "Fits", ["NavRef", "Int32", "NavRef", "Single"], 36, false),
        new(Query, "Clears", ["NavRef", "NavRef", "Vector3", "Vector3", "Boolean", "Boolean", "Single"], 150, false),
        new(Query, "IsDoorClosed", ["ZoneNavMesh", "Int32"], 48, false),
        new(Query, "AddReachedByFailed", ["HashSet`1"], 77, false),
        new(Query, "AddZonesOfLastSearch", ["HashSet`1"], 62, false),
        new(Query, "get_LastSearchExhaustive", [], 18, false),
        new(Query, "FindPathToward", ["Vector3", "Vector3", "NavAgent"], 107, false),
        new(Query, "FindPath", ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&"], 48, false),
        new(Query, "TryCanReach", ["Vector3", "Vector3", "NavAgent", "Func`2"], 16, false),
        new(Walk, "Remembered", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32"], 211, false),
        new(Walk, "FindPath", ["Vector3", "Vector3", "NavAgent", "List`1"], 347, false),
        new(Walk, "Exact", ["NavQuery", "Vector3", "Vector3", "NavAgent", "Boolean"], 254, false),
        new(Walk, "UnreachableOrSnap", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Nullable`1", "Int32", "PathResult", "List`1", "RoadWaypoint[]",
            "Int32", "List`1", "RoadExitProof"], 385, false),
        new(Walk, "ContinueRoad", ["Vector3", "Vector3", "RoadWaypoint[]", "Int32", "RoadExitProof", "NavAgent"], 550, false),
        new(Walk, "WalkRoadWaypoints", ["NavWorld&", "Vector3", "Vector3", "RoadWaypoint[]", "Int32", "NavAgent", "Boolean", "Boolean", "Int32",
            "RoadExitProof"], 1303, false),
        new(Walk, "LongRoute", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Boolean", "List`1"], 453, false),
        new(Walk, "TryPartialRoadStep", ["NavWorld&", "NavQuery&", "List`1", "Vector3", "Vector3", "Single", "NavAgent", "Boolean", "Vector3",
            "Boolean&"], 417, false),
    ])
    {
        Prints = KnownPrints.Guards,
        Readers = KnownPrints.Readers,
    };

    /// <summary>
    /// The targets of <paramref name="specs"/> whose code is not the one in <paramref name="prints"/> (or that are gone): what changed since the
    /// version they were read on. Decides whether the guards check their answers, and fills the log line; turns nothing off.
    /// </summary>
    public static IReadOnlyList<string> Changed(IEnumerable<TargetSpec> specs, IReadOnlyDictionary<string, string> prints) =>
        [.. specs.Where(s => Check(s).Fingerprint != (prints.GetValueOrDefault(s.ToString()) ?? "none")).Select(s => $"{s.Type.Split('.', '+')[^1]}.{s.Name}")];

    /// <summary>"nothing changed" or "3 changed: A, B, C", for the log.</summary>
    internal static string Say(IReadOnlyList<string> changed) => changed.Count == 0 ? "the game's code is as on MeitouClient " + KnownPrints.Version
        : $"{changed.Count} of the game's methods changed since MeitouClient {KnownPrints.Version} ({string.Join(", ", changed.Take(6))}{(changed.Count > 6 ? ", ..." : "")})";

    /// <summary>
    /// <paramref name="spec"/>'s method with exactly these parameter types, and its fingerprint; a problem when it is not there or, to be patched,
    /// could be inlined.
    /// </summary>
    public static TargetCheck Check(TargetSpec spec) => Find(spec, m => m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters));

    /// <summary>
    /// The method of <paramref name="spec"/>'s name that <paramref name="fits"/> (the one with the spec's own parameters when several do): a
    /// problem when there is none, when it is unclear which, or when it is to be patched and could be inlined.
    /// </summary>
    public static TargetCheck Find(TargetSpec spec, Func<MethodInfo, bool> fits)
    {
        string name = $"{spec.Type.Split('.', '+')[^1]}.{spec.Name}";
        var type = typeof(NavQuery).Assembly.GetType(spec.Type);
        if (type is null) return new(spec, null, 0, $"{name} is gone");

        var named = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == spec.Name).ToList();
        if (named.Count == 0) return new(spec, null, 0, $"{name} is gone");
        var fit = named.Where(m => !m.IsGenericMethodDefinition && fits(m)).ToList();
        if (fit.Count > 1 && fit.Where(m => m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters)).ToList() is { Count: 1 } own) fit = own;
        if (fit.Count != 1) return new(spec, null, 0, fit.Count == 0 ? $"{name} no longer fits" : $"{name}: {fit.Count} methods fit");

        var found = fit[0];
        int il = found.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0;
        string print = Gate.Fingerprint(found);
        if (spec.Patched && (il <= MaxInlineIl || found.MethodImplementationFlags.HasFlag(MethodImplAttributes.AggressiveInlining)))
            return new(spec, found, il, $"{name} is small enough to be inlined, so a hook in it might not run", print);
        return new(spec, found, il, null, print);
    }

    /// <summary>The first parameter of <paramref name="m"/> of type <paramref name="type"/>, or -1.</summary>
    public static int IndexOf(MethodBase m, Type type) => Array.FindIndex(m.GetParameters(), p => p.ParameterType == type);

    /// <summary>The method of a check that passed (throws otherwise: callers check first).</summary>
    public static MethodInfo Method(TargetCheck check) => (MethodInfo)(check.Method ?? throw new InvalidOperationException(check.Spec + " not resolved"));
}

/// <summary>
/// Fast access to NavQuery's private members the guards read and call, built once by <see cref="Build"/>: null when one both guards need is
/// missing. What only one guard needs may be null, with the reason in <see cref="SkipProblem"/> or <see cref="MemoProblem"/> (2.3.0).
/// </summary>
sealed class Access
{
    public required Func<object?> Scratch { get; init; }
    public required Action<object, bool> SetExhaustive { get; init; }
    public required Func<object, bool> GetExhaustive { get; init; }

    /// <summary>The scratch's HitLimit flag (null when it has none: there is then none to keep).</summary>
    public Action<object, bool>? SetHitLimit { get; init; }
    public Func<object, bool>? GetHitLimit { get; init; }

    /// <summary>NavQuery.LastSearchReachedRanges (a NavKeyRange[], as an object); null when gone (nearest-point searches are then not remembered).</summary>
    public Func<object>? ReachedRanges { get; init; }

    /// <summary>Sets both flags.</summary>
    public void SetFlags(object scratch, bool exhaustive, bool hitLimit)
    {
        SetExhaustive(scratch, exhaustive);
        SetHitLimit?.Invoke(scratch, hitLimit);
    }
    public required Func<NavQuery, NavRef, Vector3, NavRef, Vector3, NavAgent, bool, string?, long, NavQuery.Corridor?> FindCorridor { get; init; }

    /// <summary>The clearance and door rules and the squeeze limit: the skip guard's.</summary>
    public Func<NavQuery, NavRef, int, NavRef, float, bool>? Fits { get; init; }
    public Func<NavQuery, ZoneNavMesh, int, bool>? IsDoorClosed { get; init; }
    public int SqueezeCluster { get; init; }
    public string? SkipProblem { get; init; }

    /// <summary>The iterations in Search's result: the memo's.</summary>
    public Func<object, int>? Iterations { get; init; }
    public string? MemoProblem { get; init; }

    /// <summary>The search's iteration limit (the guards only count with it).</summary>
    public required int MaxIterations { get; init; }

    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    /// <summary>NavQuery's positive number <paramref name="name"/> (a constant or a static field), or null.</summary>
    public static int? Number(string name) =>
        typeof(NavQuery).GetField(name, Any) is { IsStatic: true } f && (f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null)) is int n and > 0 ? n : null;

    /// <summary>Reads the iteration count (the third value) of <paramref name="search"/>'s result, or null when it has none.</summary>
    public static Func<object, int>? IterationsOf(MethodInfo? search)
    {
        if (search?.ReturnType is not { IsValueType: true } tuple || tuple.GetField("Item3") is not { } item3 || item3.FieldType != typeof(int)) return null;
        return Emit<Func<object, int>>("Iterations", typeof(int), [typeof(object)], il =>
        {
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Unbox, tuple);
            il.Emit(OpCodes.Ldfld, item3);
            il.Emit(OpCodes.Ret);
        });
    }

    /// <summary>The accessors, or the reason they could not be made.</summary>
    /// <param name="search">NavQuery.Search, or null when it is gone.</param>
    /// <param name="ranges">NavQuery.LastSearchReachedRanges, or null when it is gone.</param>
    public static (Access? Access, string? Problem) Build(MethodInfo findCorridor, MethodInfo? search, MethodInfo? ranges = null)
    {
        try
        {
            var q = typeof(NavQuery);
            var scratchField = q.GetField("s_searchScratch", BindingFlags.NonPublic | BindingFlags.Static);
            var scratchType = scratchField?.FieldType;
            var exhaustive = scratchType?.GetField("Exhaustive", Any);
            if (scratchField is null || scratchType is not { IsClass: true } || exhaustive?.FieldType != typeof(bool))
                return (null, "NavQuery's search scratch is not as expected");
            if (scratchField.GetCustomAttribute<ThreadStaticAttribute>() is null) return (null, "the search scratch is not per thread");
            var hit = scratchType.GetField("HitLimit", Any) is { } h && h.FieldType == typeof(bool) ? h : null;

            var fits = q.GetMethod("Fits", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(NavRef), typeof(int), typeof(NavRef), typeof(float)]);
            var door = q.GetMethod("IsDoorClosed", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(ZoneNavMesh), typeof(int)]);
            int? squeeze = Number("SqueezeCluster");
            string? skip = fits?.ReturnType != typeof(bool) ? "NavQuery.Fits (the clearance rule) is gone or no longer fits"
                : door?.ReturnType != typeof(bool) ? "NavQuery.IsDoorClosed is gone or no longer fits"
                : squeeze is null ? "NavQuery.SqueezeCluster is gone" : null;
            var iterations = IterationsOf(search);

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
                Iterations = iterations,
                MemoProblem = iterations is null ? "NavQuery.Search no longer gives its iteration count" : null,
                FindCorridor = findCorridor.CreateDelegate<Func<NavQuery, NavRef, Vector3, NavRef, Vector3, NavAgent, bool, string?, long, NavQuery.Corridor?>>(),
                SkipProblem = skip,
                Fits = skip is null ? fits!.CreateDelegate<Func<NavQuery, NavRef, int, NavRef, float, bool>>() : null,
                IsDoorClosed = skip is null ? door!.CreateDelegate<Func<NavQuery, ZoneNavMesh, int, bool>>() : null,
                MaxIterations = Number("MaxIterations") ?? 100_000,
                SqueezeCluster = squeeze ?? 0,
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
