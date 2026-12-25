using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>Which guards to install.</summary>
public sealed record EngineOptions(bool SkipHopeless = true, bool RememberRequests = true);

/// <summary>A guard's state after install.</summary>
public enum GuardState
{
    /// <summary>Not asked for (its setting is off).</summary>
    Off,
    /// <summary>Installed and running.</summary>
    Active,
    /// <summary>Left out at start: a target differs on this MeitouClient version, or a patch failed.</summary>
    Refused,
    /// <summary>Turned off while running after repeated faults.</summary>
    Faulted,
}

/// <summary>The counters the "So far" rows show; a snapshot.</summary>
public readonly record struct EngineCounters(
    long Skipped, long SkippedPolygons, long SkippedAtLimit, long NotReady, long KeptSameRegion, long KeptSqueeze, long Materialized,
    long MemoHits, long MemoPolygons, long MemoAtLimit, long MemoStored, long Faults, long ZonesLabelled, double LabelMs, double JoinMs,
    long LabelBytes);

/// <summary>
/// MeitouPathfinding's engine guards: Harmony patches on MeitouClient's navmesh search (NavQuery's private FindCorridor, every A* search) that
/// leave every answer as it was.
/// <list type="bullet">
/// <item>The region guard skips an exact search whose goal is proven out of reach: outside the start's region at the walker's radius class (doors
/// open, <see cref="LabelStore"/>), and the walker's own start area too large for the search to squeeze out of. The search would have expanded
/// every polygon it reaches and found nothing; the guard returns that nothing at once.</item>
/// <item>The search memo gives a costly search's outcome again for an identical search on the same world and door version
/// (<see cref="SearchMemo"/>).</item>
/// </list>
/// A skipped or remembered search leaves the thread's search scratch as an older search left it, where the real one would have left its own. The
/// game reads that scratch in two places: the off-mesh start tries (NavmeshWalkability.NextStart, the failed search's region), where the
/// skipped search is run for real first and nothing is skipped inside; and the ground after a nearest-point search (LastSearchReached), which a
/// remembered nearest-point search answers from the ground it remembered, and which runs the skipped search otherwise. So the scratch is as the
/// game's own wherever it is read. The search counters (NavQuery.Stats) count only what ran.
/// <para>From MeitouClient 0.41.0 the scratch also has a HitLimit flag (a failed search stopped at the iteration limit), cleared here wherever
/// Exhaustive is. From 0.45.0 the nearest-point ground is read as key ranges (LastSearchReachedRanges), answered like LastSearchReached; and the
/// memo keeps the flags a search left and gives them back with its answer, since from 0.46.1 LongRoute and TryPartialRoadStep read Exhaustive
/// right after a nearest-point search that found a path (such a search is never skipped, only remembered).</para>
/// </summary>
public static class EngineGuards
{
    /// <summary>Faults after which the guards turn off.</summary>
    public const int FaultLimit = 3;

    static Access? s_access;
    static LabelStore? s_labels;
    static SearchMemo? s_memo;
    static volatile bool s_guardOn, s_memoOn, s_installed, s_patched;

    /// <summary>The set's memo entries keep the scratch's flags (<see cref="TargetSet.KeepsFlags"/>).</summary>
    static volatile bool s_keepFlags;
    static GuardState s_guardState = GuardState.Off, s_memoState = GuardState.Off;
    static string? s_guardWhy, s_memoWhy;
    static Action<string> s_log = _ => { };
    static int s_faultLogged;

    static long s_skipped, s_skippedPolygons, s_skippedAtLimit, s_notReady, s_keptSame, s_keptSqueeze, s_materialized;
    static long s_memoHits, s_memoPolygons, s_memoAtLimit, s_faults;

    /// <summary>The checks made at install (every target of the set used, or of the closest set when none matched).</summary>
    public static IReadOnlyList<TargetCheck> Checks { get; private set; } = [];

    /// <summary>The target set the guards run on (null when refused or not installed).</summary>
    public static TargetSet? Set { get; private set; }

    /// <summary>The region labels (null before install).</summary>
    public static LabelStore? Labels => s_labels;

    /// <summary>The search memo (null before install).</summary>
    public static SearchMemo? Memo => s_memo;

    /// <summary>The region guard's state and why it is not active.</summary>
    public static (GuardState State, string? Why) Guard => (s_guardState, s_guardWhy);

    /// <summary>Whether the guards were refused at start because no known set matches this MeitouClient version (2.1.1: the notice's case).</summary>
    public static bool UnknownVersion { get; private set; }

    /// <summary>The memo's state and why it is not active.</summary>
    public static (GuardState State, string? Why) Remember => (s_memoState, s_memoWhy);

    /// <summary>
    /// Switches the installed guards on or off while running (the lab's and the tests' A/B runs; the mod sets them once). A guard refused or
    /// faulted stays off.
    /// </summary>
    public static void Switch(bool guard, bool memo)
    {
        s_guardOn = guard && s_guardState == GuardState.Active;
        s_memoOn = memo && s_memoState == GuardState.Active;
    }

    /// <summary>Whether each guard runs now.</summary>
    public static (bool Guard, bool Memo) Running => (s_guardOn, s_memoOn);

    /// <summary>The counters now.</summary>
    public static EngineCounters Counters => new(
        Interlocked.Read(ref s_skipped), Interlocked.Read(ref s_skippedPolygons), Interlocked.Read(ref s_skippedAtLimit), Interlocked.Read(ref s_notReady),
        Interlocked.Read(ref s_keptSame), Interlocked.Read(ref s_keptSqueeze), Interlocked.Read(ref s_materialized),
        Interlocked.Read(ref s_memoHits), Interlocked.Read(ref s_memoPolygons), Interlocked.Read(ref s_memoAtLimit), s_memo?.Stored ?? 0,
        Interlocked.Read(ref s_faults), s_labels?.ZonesLabelled ?? 0, s_labels?.LabelMs ?? 0, s_labels?.JoinMs ?? 0, s_labels?.BytesMade ?? 0);

    /// <summary>Sets the counters to zero (the lab, between runs).</summary>
    public static void ResetCounters()
    {
        s_skipped = s_skippedPolygons = s_skippedAtLimit = s_notReady = s_keptSame = s_keptSqueeze = s_materialized = 0;
        s_memoHits = s_memoPolygons = s_memoAtLimit = 0;
    }

    /// <summary>
    /// Checks every target on the running MeitouClient and installs the guards <paramref name="options"/> asks for. A guard whose targets differ
    /// or whose patch fails is left out, logged once, and the game runs as without it. Once per process (later calls only switch the guards).
    /// <paramref name="sets"/>: the target sets to try, newest first (tests pass changed sets to see the guards refused).
    /// </summary>
    public static void Install(Harmony harmony, EngineOptions options, Action<string>? log = null, IReadOnlyList<TargetSet>? sets = null)
    {
        if (log is not null) s_log = log;
        if (s_installed)
        {
            Switch(options.SkipHopeless, options.RememberRequests);
            return;
        }
        s_installed = true;

        s_guardState = options.SkipHopeless ? GuardState.Active : GuardState.Off;
        s_memoState = options.RememberRequests ? GuardState.Active : GuardState.Off;
        if (!options.SkipHopeless && !options.RememberRequests)
        {
            s_log("engine guards: both off in the settings.");
            return;
        }

        var (set, checks, problem0) = Targets.Resolve(sets);
        Checks = checks;
        if (set is null)
        {
            UnknownVersion = true;
            Refuse($"{problem0} (this MeitouClient version's search differs from the ones the guards were proven on)");
            return;
        }
        Set = set;

        MethodInfo Of(TargetSpec s) => Targets.Method(checks.First(c => c.Spec == s));
        var (access, problem) = Access.Build(Of(set.FindCorridor), Of(set.Search), set.HitLimit,
            set.ReachedRanges is { } ranges ? Of(ranges) : null);
        if (access is null)
        {
            Refuse(problem!);
            return;
        }
        s_access = access;
        s_keepFlags = set.KeepsFlags;
        s_labels ??= new LabelStore(access.Fits);
        s_memo ??= new SearchMemo();

        if (!s_patched)
        try
        {
            harmony.Patch(Of(set.FindCorridor), prefix: Hook(nameof(CorridorPrefix), Priority.High), postfix: Hook(nameof(CorridorPostfix), Priority.Low));
            harmony.Patch(Of(set.Search), postfix: Hook(nameof(SearchPostfix), Priority.Normal));
            harmony.Patch(Of(set.FindPath), prefix: Hook(nameof(FindPathPrefix), Priority.Normal), postfix: Hook(nameof(FindPathPostfix), Priority.Normal));
            harmony.Patch(Of(set.NextStart), prefix: Hook(nameof(NextStartPrefix), Priority.First), finalizer: Hook(nameof(NextStartFinalizer), Priority.Last));
            harmony.Patch(Of(set.LastSearchReached), prefix: Hook(nameof(LastSearchPrefix), Priority.First));
            if (set.ReachedRanges is { } r) harmony.Patch(Of(r), prefix: Hook(nameof(RangesPrefix), Priority.First));
            s_patched = true;
        }
        catch (Exception e)
        {
            // Patches already made stay, but with both guards off every one of them lets the game's code run as it is.
            Refuse($"a patch failed: {e.GetType().Name}: {e.Message}");
            return;
        }

        Switch(options.SkipHopeless, options.RememberRequests);
        s_log($"engine guards: skip hopeless searches {Describe(Guard)}, remember repeated requests {Describe(Remember)} "
            + $"(target set for MeitouClient {set.Versions}: {checks.Count} targets checked, {checks.Count(c => c.Spec.Patched)} patched, "
            + $"{checks.Count(c => !c.Spec.Patched)} anchors).");
    }

    /// <summary>
    /// Tests: forgets the install's outcome (not the patches, which stay and are not made again), so <see cref="Install"/> decides afresh.
    /// </summary>
    internal static void ResetForTests()
    {
        s_installed = false;
        Set = null;
        UnknownVersion = false;
        s_guardOn = s_memoOn = false;
        (s_guardState, s_guardWhy, s_memoState, s_memoWhy) = (GuardState.Off, null, GuardState.Off, null);
        s_faults = 0;
        s_faultLogged = 0;
        t_virtual = null;
    }

    /// <summary>Tests: runs the thread's skipped or remembered search for real, as NextStart's prefix does.</summary>
    internal static void MaterializeForTests() => Materialize();

    static HarmonyMethod Hook(string name, int priority) =>
        new(typeof(EngineGuards).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!) { priority = priority };

    /// <summary>"active", "off", "refused: why", "faulted: why".</summary>
    public static string Describe((GuardState State, string? Why) g) => g.State switch
    {
        GuardState.Active => "active",
        GuardState.Off => "off",
        _ => $"{g.State.ToString().ToLowerInvariant()}: {g.Why}",
    };

    static void Refuse(string why)
    {
        Set = null;
        if (s_guardState == GuardState.Active) (s_guardState, s_guardWhy) = (GuardState.Refused, why);
        if (s_memoState == GuardState.Active) (s_memoState, s_memoWhy) = (GuardState.Refused, why);
        s_guardOn = s_memoOn = false;
        s_log("engine guards left out, the game's search runs as it is: " + why);
    }

    /// <summary>
    /// Counts a fault in a guard's code (caught: never thrown into the game); at <see cref="FaultLimit"/> both guards turn off for the session.
    /// </summary>
    internal static void Fault(string where, Exception e)
    {
        long n = Interlocked.Increment(ref s_faults);
        if (Interlocked.Exchange(ref s_faultLogged, 1) == 0) s_log($"engine guards: fault in {where}: {e.GetType().Name}: {e.Message}");
        if (n < FaultLimit) return;

        string why = $"{n} faults, the last in {where}: {e.GetType().Name}";
        if (s_guardState == GuardState.Active) (s_guardState, s_guardWhy) = (GuardState.Faulted, why);
        if (s_memoState == GuardState.Active) (s_memoState, s_memoWhy) = (GuardState.Faulted, why);
        if (s_guardOn || s_memoOn) s_log("engine guards turned off: " + why);
        s_guardOn = s_memoOn = false;
    }

    #region Per-thread state

    /// <summary>A search skipped or answered from the memo, whose scratch the game has not got: run for real if the scratch is read.</summary>
    sealed class Virtual(NavQuery query, NavRef start, Vector3 startPoint, NavRef goal, Vector3 goalPoint, NavAgent agent, bool partial, string? startDoor,
        MemoEntry? memo)
    {
        public readonly NavQuery Query = query;
        public readonly NavRef Start = start, Goal = goal;
        public readonly Vector3 StartPoint = startPoint, GoalPoint = goalPoint;
        public readonly NavAgent Agent = agent;
        public readonly bool Partial = partial;
        public readonly string? StartDoor = startDoor;
        public readonly MemoEntry? Memo = memo;

        /// <summary>FindPath cleared the scratch's Exhaustive flag since, without a search of its own.</summary>
        public bool Cleared;
    }

    /// <summary>The thread's last search when it was skipped or remembered; null after a search that ran.</summary>
    [ThreadStatic] static Virtual? t_virtual;

    /// <summary>Counts the thread's FindCorridor calls (FindPath tells whether it searched by it).</summary>
    [ThreadStatic] static long t_searches;

    /// <summary>Inside NextStart (or a search run for its scratch): nothing is skipped or remembered.</summary>
    [ThreadStatic] static int t_plain;

    /// <summary>The memo key of the running search, to store under when it is costly; null when it is not to be stored.</summary>
    [ThreadStatic] static StoreTicket? t_store;

    /// <summary>The running search's iterations (Search's postfix); -1 before it.</summary>
    [ThreadStatic] static int t_iterations;

    sealed class StoreTicket(MemoKey key)
    {
        public readonly MemoKey Key = key;
    }

    #endregion

    #region Patches

    /// <summary>
    /// FindCorridor's prefix: skips a hopeless exact search, or answers from the memo; otherwise lets it run (and marks it to be remembered).
    /// </summary>
    static bool CorridorPrefix(NavQuery __instance, NavRef start, Vector3 startPoint, NavRef goal, Vector3 goalPoint, NavAgent agent, bool partial,
        string? startDoor, long deadline, ref NavQuery.Corridor? __result)
    {
        t_searches++;
        t_virtual = null;
        t_store = null;
        t_iterations = -1;
        if (t_plain > 0 || deadline != 0 || agent is null || agent.DoorsClosed || !(s_guardOn || s_memoOn)) return true;

        try
        {
            var access = s_access!;
            if (s_guardOn && !partial && startDoor is null && goal.Zone >= 0 && Hopeless(access, __instance, start, goal, agent, out int region))
            {
                long saved = Math.Min(region, access.MaxIterations + 1L);
                Interlocked.Increment(ref s_skipped);
                Interlocked.Add(ref s_skippedPolygons, saved);
                if (saved > access.MaxIterations) Interlocked.Increment(ref s_skippedAtLimit);
                Leave(access, new Virtual(__instance, start, startPoint, goal, goalPoint, agent, partial, startDoor, null));
                __result = null;
                return false;
            }

            if (s_memoOn)
            {
                var doors = __instance.Doors;
                var key = new MemoKey(__instance.World, doors, doors?.Version ?? 0, start, startPoint, goal, goalPoint, agent, partial, startDoor);
                // Where the flags are given back, they need the thread's scratch: on a thread that has none yet, the search runs (and is stored).
                if ((!s_keepFlags || access.Scratch() is not null) && s_memo!.Find(key) is { } hit)
                {
                    Interlocked.Increment(ref s_memoHits);
                    Interlocked.Add(ref s_memoPolygons, hit.Iterations);
                    if (hit.Iterations > access.MaxIterations) Interlocked.Increment(ref s_memoAtLimit);
                    Leave(access, new Virtual(__instance, start, startPoint, goal, goalPoint, agent, partial, startDoor, hit));
                    __result = hit.Corridor();
                    return false;
                }
                t_store = new StoreTicket(key);
            }
        }
        catch (Exception e)
        {
            t_virtual = null;
            t_store = null;
            Fault("the search's prefix", e);
        }
        return true;
    }

    /// <summary>
    /// After a skipped or remembered search: the thread's scratch is marked not exhaustive and, from 0.41.0, not at the limit (a reader the
    /// guards do not cover, another mod's, then reads "nothing reached" rather than an older search's ground), and the search is kept to run for
    /// real when the scratch is read. A remembered search whose flags were kept (from 0.45.0) leaves them as it left them when it ran.
    /// </summary>
    static void Leave(Access access, Virtual v)
    {
        if (access.Scratch() is { } scratch)
        {
            if (v.Memo?.Flags is { } flags) access.SetFlags(scratch, flags.Exhaustive, flags.HitLimit);
            else access.SetFlags(scratch, false, false);
        }
        t_virtual = v;
    }

    /// <summary>Search's postfix: the iterations the running search used.</summary>
    static void SearchPostfix(object __result)
    {
        try
        {
            if (t_store is not null && s_access is { } a) t_iterations = a.Iterations(__result);
        }
        catch (Exception e)
        {
            Fault("the iteration reader", e);
        }
    }

    /// <summary>FindCorridor's postfix: remembers a costly search that ran, when the doors did not change while it ran.</summary>
    static void CorridorPostfix(NavQuery __instance, NavQuery.Corridor? __result)
    {
        var ticket = t_store;
        t_store = null;
        if (ticket is null || t_iterations < SearchMemo.MinIterations || !s_memoOn) return;

        try
        {
            var key = ticket.Key;
            if ((__instance.Doors?.Version ?? 0) != key.DoorVersion) return;

            // A nearest-point search's caller reads the ground it closed (LastSearchReached, from 0.45.0 LastSearchReachedRanges) right after
            // it: kept with it. From 0.45.0 also the flags the search left in the scratch.
            var access = s_access!;
            long[]? reached = key.Partial && access.ReachedRanges is null ? NavQuery.LastSearchReached() : null;
            Array? ranges = key.Partial && access.ReachedRanges is { } read ? (Array)read() : null;
            (bool, bool)? flags = s_keepFlags && access.Scratch() is { } scratch
                ? (access.GetExhaustive(scratch), access.GetHitLimit?.Invoke(scratch) ?? false) : null;
            var entry = new MemoEntry(__result is null ? null : [.. __result.Polygons], __result?.Start ?? default, __result?.Goal ?? default,
                __result?.Iterations ?? t_iterations, reached, ranges, flags);
            s_memo!.Store(key, entry);
        }
        catch (Exception e)
        {
            Fault("the memo's store", e);
        }
    }

    static void FindPathPrefix(out long __state) => __state = t_searches;

    /// <summary>
    /// The exact path entry's postfix (NavQuery.FindPath, or TryFindCorridor from 0.38.1): when it found a start but no goal, it cleared the
    /// scratch's Exhaustive flag (from 0.41.0 also HitLimit) without searching; a skipped search run later for its scratch must then leave the
    /// flags cleared too.
    /// </summary>
    static void FindPathPostfix(long __state, ref NavRef start)
    {
        if (t_virtual is { } v && t_searches == __state && start.Zone >= 0) v.Cleared = true;
    }

    /// <summary>NextStart's prefix: the scratch made real first (it reads the failed search's region), then nothing skipped inside.</summary>
    static void NextStartPrefix()
    {
        Materialize();
        t_plain++;
    }

    static void NextStartFinalizer() => t_plain = Math.Max(0, t_plain - 1);

    /// <summary>LastSearchReached's prefix: a remembered nearest-point search answers from its remembered ground; any other is run first.</summary>
    static bool LastSearchPrefix(ref long[] __result)
    {
        if (t_virtual is not { } v) return true;

        if (v.Memo?.Reached is { } reached)
        {
            __result = (long[])reached.Clone();
            return false;
        }
        Materialize();
        return true;
    }

    /// <summary>
    /// LastSearchReachedRanges' prefix (from 0.45.0): a remembered nearest-point search answers with the ranges it remembered (a new array each
    /// time: the game's caller owns it); any other is run first. The game's own method also fills two buffers of the scratch that only it reads.
    /// </summary>
    static bool RangesPrefix(ref object __result)
    {
        if (t_virtual is not { } v) return true;

        if (v.Memo?.Ranges is { } ranges)
        {
            __result = ranges.Clone();
            return false;
        }
        Materialize();
        return true;
    }

    /// <summary>Runs the thread's skipped or remembered search for real, so the scratch is the one the game would have.</summary>
    static void Materialize()
    {
        if (t_virtual is not { } v || s_access is not { } access) return;

        t_virtual = null;
        t_plain++;
        try
        {
            access.FindCorridor(v.Query, v.Start, v.StartPoint, v.Goal, v.GoalPoint, v.Agent, v.Partial, v.StartDoor, 0);
            if (v.Cleared && access.Scratch() is { } scratch) access.SetFlags(scratch, false, false);
            Interlocked.Increment(ref s_materialized);
        }
        catch (Exception e)
        {
            Fault("running a skipped search", e);
        }
        finally
        {
            t_plain--;
        }
    }

    #endregion

    #region The region guard

    /// <summary>
    /// Whether the exact search from <paramref name="start"/> to <paramref name="goal"/> surely finds nothing: the goal is outside the start's
    /// region at the walker's radius class with every door open (labels ready), and the walker reaches more than SqueezeCluster polygons at its
    /// own radius and door state (so the search never squeezes through a portal too narrow for it). <paramref name="region"/>: the start's
    /// region size, the most the search could have expanded.
    /// </summary>
    static bool Hopeless(Access access, NavQuery query, NavRef start, NavRef goal, NavAgent agent, out int region)
    {
        region = 0;
        int cls = RadiusClasses.For(agent.Radius);
        if (cls < 0) return false;

        var world = query.World;
        var labels = s_labels!.Get(world, cls);
        if (labels is null)
        {
            Interlocked.Increment(ref s_notReady);
            return false;
        }

        int r = labels.Of(start);
        if (r < 0 || r == labels.Of(goal))
        {
            Interlocked.Increment(ref s_keptSame);
            return false;
        }
        if (!Escapes(access, query, start, goal, agent.Radius))
        {
            Interlocked.Increment(ref s_keptSqueeze);
            return false;
        }

        region = labels.SizeOf(r);
        return true;
    }

    [ThreadStatic] static HashSet<long>? t_seen;
    [ThreadStatic] static Queue<NavRef>? t_open;

    /// <summary>
    /// Whether the walker reaches more than SqueezeCluster polygons from <paramref name="start"/> at its own radius and door state, by the rule
    /// the search relaxes edges by (kept, a closed door shut, the portal clearing the radius), without reaching the goal.
    /// </summary>
    internal static bool Escapes(Access access, NavQuery query, NavRef start, NavRef goal, float radius)
    {
        var seen = t_seen ??= [];
        var open = t_open ??= new();
        seen.Clear();
        open.Clear();
        seen.Add(start.Key);
        open.Enqueue(start);
        var world = query.World;
        while (open.TryDequeue(out var at))
        {
            var mesh = world.Mesh(at.Zone);
            var neighbours = mesh.Neighbours[at.Polygon];
            for (int e = 0; e < neighbours.Length; e++)
                if (neighbours[e] >= 0 && Step(new NavRef(at.Zone, neighbours[e]), e) is { } done) return done;
            var tl = mesh.LinksOf(at.Polygon);
            for (int i = 0; i + 1 < tl.Length; i += 2)
                if (Step(new NavRef(at.Zone, tl[i + 1]), tl[i]) is { } done) return done;
            foreach (var link in world.LinksOf(at))
                if (Step(link.To, link.Edge) is { } done) return done;

            bool? Step(NavRef to, int edge)
            {
                if (seen.Contains(to.Key)) return null;
                var target = world.Mesh(to.Zone);
                if (!target.Kept[to.Polygon]) return null;
                if (target.Areas[to.Polygon] == NavArea.Door && access.IsDoorClosed(query, target, to.Polygon)) return null;
                if (!access.Fits(query, at, edge, to, radius)) return null;
                if (to == goal) return false;

                seen.Add(to.Key);
                if (seen.Count > access.SqueezeCluster) return true;
                open.Enqueue(to);
                return null;
            }
        }
        return false;
    }

    #endregion
}
