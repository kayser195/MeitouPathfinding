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
    /// <summary>Left out at start: something it hooks into is gone or no longer fits, or a patch failed.</summary>
    Refused,
    /// <summary>Turned off while running, after repeated faults or an answer that was not the game's own.</summary>
    Faulted,
}

/// <summary>The counters the "So far" rows show; a snapshot.</summary>
public readonly record struct EngineCounters(
    long Skipped, long SkippedPolygons, long SkippedAtLimit, long NotReady, long KeptSameRegion, long KeptSqueeze, long Materialized,
    long MemoHits, long MemoPolygons, long MemoAtLimit, long MemoStored, long Faults, long ZonesLabelled, double LabelMs, double JoinMs,
    long LabelBytes)
{
    /// <summary>Answers checked against the game's own search (2.3.0; none while the game's search code is the known one).</summary>
    public long Checked { get; init; }
}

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
/// skipped search is run for real first and nothing is skipped inside; and the ground after a nearest-point search (LastSearchReachedRanges), which a
/// remembered nearest-point search answers from the ground it remembered, and which runs the skipped search otherwise. So the scratch is as the
/// game's own wherever it is read. The search counters (NavQuery.Stats) count only what ran.
/// <para>The scratch also has a HitLimit flag (a failed search stopped at the iteration limit), cleared here wherever Exhaustive is. The memo
/// keeps the flags a search left and gives them back with its answer, since LongRoute and TryPartialRoadStep read Exhaustive right after a
/// nearest-point search that found a path (such a search is never skipped, only remembered).</para>
/// <para>2.3.0: a new MeitouClient version or changed code in the search turns nothing off. Each guard is left out only when something it needs is
/// gone or no longer fits (<see cref="Install"/>). When the search's code changed, the guards check themselves instead: the first
/// <see cref="CheckFirst"/> searches each would have skipped or answered, then one in <see cref="CheckEvery"/>, run for real and are compared
/// (the game gets its own answer); one wrong answer turns that guard off for the session. A method of the game that reads the scratch and that
/// the guards do not know (or whose code changed) gets the real scratch, with nothing skipped inside it, as NextStart does.</para>
/// </summary>
public static class EngineGuards
{
    /// <summary>Faults after which the guards turn off.</summary>
    public const int FaultLimit = 3;

    /// <summary>How many of each guard's first answers are checked when the search's code changed, and then one in how many.</summary>
    public const int CheckFirst = 32, CheckEvery = 16;

    static Access? s_access;
    static LabelStore? s_labels;
    static SearchMemo? s_memo;
    static volatile bool s_guardOn, s_memoOn, s_installed, s_patched;

    static GuardState s_guardState = GuardState.Off, s_memoState = GuardState.Off;
    static string? s_guardWhy, s_memoWhy;
    static Action<string> s_log = _ => { };
    static int s_faultLogged;

    static long s_skipped, s_skippedPolygons, s_skippedAtLimit, s_notReady, s_keptSame, s_keptSqueeze, s_materialized;
    static long s_memoHits, s_memoPolygons, s_memoAtLimit, s_faults, s_checked;

    static bool s_checking;
    static int s_skipAnswers, s_memoAnswers, s_startArg = 4;

    /// <summary>The targets the guards run on (null when refused or not installed).</summary>
    public static TargetSet? Set { get; private set; }

    /// <summary>The search's methods whose code is not the known one (their names): the guards check their answers while there are any.</summary>
    public static IReadOnlyList<string> Changed { get; private set; } = [];

    /// <summary>The game's methods hooked because they read the scratch and are not known (their names).</summary>
    public static IReadOnlyList<string> ExtraReaders { get; private set; } = [];

    /// <summary>Whether the guards check their answers against the game's own search (<see cref="Changed"/>; the tests set it).</summary>
    public static bool Checking
    {
        get => s_checking;
        internal set => (s_checking, s_skipAnswers, s_memoAnswers) = (value, 0, 0);
    }

    /// <summary>The region labels (null before install).</summary>
    public static LabelStore? Labels => s_labels;

    /// <summary>The search memo (null before install).</summary>
    public static SearchMemo? Memo => s_memo;

    /// <summary>The region guard's state and why it is not active.</summary>
    public static (GuardState State, string? Why) Guard => (s_guardState, s_guardWhy);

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
        Interlocked.Read(ref s_faults), s_labels?.ZonesLabelled ?? 0, s_labels?.LabelMs ?? 0, s_labels?.JoinMs ?? 0, s_labels?.BytesMade ?? 0)
        { Checked = Interlocked.Read(ref s_checked) };

    /// <summary>Sets the counters to zero (the lab, between runs).</summary>
    public static void ResetCounters()
    {
        s_skipped = s_skippedPolygons = s_skippedAtLimit = s_notReady = s_keptSame = s_keptSqueeze = s_materialized = 0;
        s_memoHits = s_memoPolygons = s_memoAtLimit = s_checked = 0;
    }

    /// <summary>
    /// Finds what the guards <paramref name="options"/> asks for need on the running MeitouClient and installs them. A guard that needs
    /// something that is gone or no longer fits is left out, logged once, and the other one runs; changed code only makes them check their answers.
    /// Once per process (later calls only switch the guards). <paramref name="set"/>: the targets (tests pass changed ones).
    /// </summary>
    public static void Install(Harmony harmony, EngineOptions options, Action<string>? log = null, TargetSet? set = null)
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

        try
        {
            if (Prepare(harmony, set ?? Targets.Current) is { } problem) Refuse(problem);
        }
        catch (Exception e)
        {
            // Patches already made stay, but with both guards off every one of them lets the game's code run as it is.
            Refuse($"a patch failed: {e.GetType().Name}: {e.Message}");
        }
        if (Set is null) return;

        Switch(options.SkipHopeless, options.RememberRequests);
        s_log($"engine guards: skip hopeless searches {Describe(Guard)}, remember repeated requests {Describe(Remember)}; {Targets.Say(Changed)}"
            + (Changed.Count > 0 ? ", so the guards stay on and check their answers against the game's own search" : "")
            + (ExtraReaders.Count > 0 ? $"; also hooked as readers of the search: {string.Join(", ", ExtraReaders)}" : "") + ".");
    }

    /// <summary>Resolves and patches; the reason when neither guard can run (each guard's own reason goes into its state).</summary>
    static string? Prepare(Harmony harmony, TargetSet set)
    {
        // Both guards: the search's entry (called and answered by the guards, so exactly as known), the scratch, and the path entry that clears its
        // flags.
        var corridor = Targets.Check(set.FindCorridor);
        if (!corridor.Ok) return corridor.Problem;
        if (Targets.Method(corridor).ReturnType != typeof(NavQuery.Corridor)) return "NavQuery.FindCorridor no longer fits";
        var entry = Targets.Find(set.FindPath, m => Targets.IndexOf(m, typeof(NavRef).MakeByRefType()) >= 0);
        if (!entry.Ok) return entry.Problem;
        if (Gate.MissingFrom(typeof(EngineGuards), [nameof(CorridorPrefix), nameof(FindPathPostfix), nameof(ReaderPrefix), nameof(LastSearchPrefix)],
            nameof(Hopeless)) is { } gone) return gone;

        // One guard's or neither's: a missing one is worked round or leaves that guard out.
        var search = Targets.Find(set.Search, m => Access.IterationsOf(m) is not null);
        var ranges = Targets.Find(set.ReachedRanges, m => m.IsStatic && m.GetParameters().Length == 0 && m.ReturnType.IsArray);
        var reached = Targets.Find(set.LastSearchReached, m => m.IsStatic);
        var nextStart = Targets.Find(set.NextStart, _ => true);
        var (access, problem) = Access.Build(Targets.Method(corridor), search.Ok ? Targets.Method(search) : null, ranges.Ok ? Targets.Method(ranges) : null);
        if (access is null) return problem;

        if ((access.SkipProblem ?? Gate.MissingFrom(typeof(EngineGuards), [nameof(Hopeless)])) is { } noSkip) LeaveOut(ref s_guardState, ref s_guardWhy, "skip hopeless searches", noSkip);
        if ((search.Problem ?? access.MemoProblem ?? Gate.MissingFrom(typeof(EngineGuards), [nameof(CorridorPostfix), nameof(SearchPostfix), nameof(RangesPrefix)]))
            is { } noMemo) LeaveOut(ref s_memoState, ref s_memoWhy, "remember repeated requests", noMemo);
        if (s_guardState != GuardState.Active && s_memoState != GuardState.Active) return null;

        s_access = access;
        if (access.Fits is not null) s_labels ??= new LabelStore(access.Fits);
        s_memo ??= new SearchMemo();
        s_startArg = Targets.IndexOf(Targets.Method(entry), typeof(NavRef).MakeByRefType());
        Changed = Targets.Changed(set.All, set.Prints);
        Checking = Changed.Count > 0;

        if (!s_patched)
        {
            // Every method found stays a call in its patched callers: the readers and the entry before the search itself.
            foreach (var reader in UnknownReaders(set, nextStart.Method)) harmony.Patch(reader, prefix: Hook(nameof(ReaderPrefix), Priority.First), finalizer: Hook(nameof(ReaderFinalizer), Priority.Last));
            if (nextStart.Ok) harmony.Patch(nextStart.Method, prefix: Hook(nameof(ReaderPrefix), Priority.First), finalizer: Hook(nameof(ReaderFinalizer), Priority.Last));
            if (reached.Ok) harmony.Patch(reached.Method, prefix: Hook(nameof(LastSearchPrefix), Priority.First));
            if (ranges.Ok) harmony.Patch(ranges.Method, prefix: Hook(nameof(RangesPrefix), Priority.First));
            harmony.Patch(entry.Method, prefix: Hook(nameof(FindPathPrefix), Priority.Normal),
                postfix: Hook(s_startArg == 4 ? nameof(FindPathPostfix) : nameof(FindPathPostfixAny), Priority.Normal));
            if (search.Ok) harmony.Patch(search.Method, postfix: Hook(nameof(SearchPostfix), Priority.Normal));
            harmony.Patch(corridor.Method, prefix: Hook(nameof(CorridorPrefix), Priority.High), postfix: Hook(nameof(CorridorPostfix), Priority.Low));
            s_patched = true;
        }
        Set = set;
        return null;
    }

    static void LeaveOut(ref GuardState state, ref string? why, string guard, string problem)
    {
        if (state != GuardState.Active) return;
        (state, why) = (GuardState.Refused, problem);
        s_log($"engine guards: {guard} left out, the game's search does that part as it is: {problem}");
    }

    /// <summary>
    /// The game's methods, NextStart aside, that read the scratch by a member the guards cannot hook (small enough to be inlined) and that the
    /// guards do not know, or whose code changed: each is hooked, or its callers when it is itself small. The search's own steps are not readers.
    /// </summary>
    internal static List<MethodBase> UnknownReaders(TargetSet set, MethodBase? nextStart)
    {
        string[] hooked = [set.FindCorridor.Name, set.FindPath.Name, set.Search.Name, set.LastSearchReached.Name, set.ReachedRanges.Name];
        string[] open = ["NavQuery.get_LastSearchExhaustive", "NavQuery.AddReachedByFailed", "NavQuery.AddZonesOfLastSearch", "NavQuery::s_searchScratch"];
        var known = set.Readers.ToHashSet();
        var changed = set.All.Where(t => Targets.Check(t) is { Method: { } } c && c.Fingerprint != set.Prints.GetValueOrDefault(t.ToString()))
            .Select(t => Targets.Check(t).Method!).ToHashSet();

        var found = new HashSet<MethodBase>();
        var small = new HashSet<MethodBase>();
        void Take(MethodBase m)
        {
            if (m == nextStart || m.DeclaringType == typeof(NavQuery) && (!m.IsStatic || hooked.Contains(m.Name))) return;
            if (m.GetMethodBody()?.GetILAsByteArray()?.Length > Targets.MaxInlineIl) found.Add(m);
            else small.Add(m);
        }
        foreach (var (method, member) in Gate.Reading)
            if (open.Contains(member) && (!known.Contains(Gate.Line(method, member)) || changed.Contains(method) && !IsOpen(method, open))) Take(method);

        var seen = new HashSet<MethodBase>();
        while (small.Count > 0)
        {
            var now = small.Where(seen.Add).ToList();
            small.Clear();
            if (now.Count > 0) foreach (var caller in Gate.Callers(now)) Take(caller);
        }
        ExtraReaders = [.. found.Select(m => $"{m.DeclaringType?.Name}.{m.Name}").Order()];
        return [.. found];
    }

    /// <summary>Whether <paramref name="m"/> is one of the known small readers themselves (their callers are what is hooked).</summary>
    static bool IsOpen(MethodBase m, string[] open) => m.DeclaringType == typeof(NavQuery) && open.Contains("NavQuery." + m.Name);

    /// <summary>
    /// Tests: forgets the install's outcome (not the patches, which stay and are not made again), so <see cref="Install"/> decides afresh.
    /// </summary>
    internal static void ResetForTests()
    {
        s_installed = false;
        Set = null;
        Changed = [];
        Checking = false;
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
        s_log("engine guards left out, the game's search runs as it is, nothing else is affected: " + why);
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

    /// <summary>
    /// One checked answer was not the game's own: that guard is off for the session (the game got its own answer, and the other guard runs on).
    /// </summary>
    static void Wrong(bool skip)
    {
        const string why = "one of its answers was not the game's own after a MeitouClient change";
        if (skip) (s_guardOn, s_guardState, s_guardWhy) = (false, GuardState.Faulted, why);
        else (s_memoOn, s_memoState, s_memoWhy) = (false, GuardState.Faulted, why);
        s_log($"engine guards: {(skip ? "skip hopeless searches" : "remember repeated requests")} turned off for the session: {why} "
            + "(found by the check, the game used its own answer).");
    }

    /// <summary>Whether this answer (one more of <paramref name="answers"/>) is one to check.</summary>
    static bool ToCheck(ref int answers)
    {
        if (!s_checking) return false;
        int n = Interlocked.Increment(ref answers);
        return n <= CheckFirst || n % CheckEvery == 0;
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

    /// <summary>The running search is one a guard would have answered, run to check that answer; null when it is not.</summary>
    [ThreadStatic] static Proof? t_proof;

    /// <summary>The answer to check: none (a skip) or the remembered one, and the door version it was given at.</summary>
    sealed record Proof(MemoEntry? Memo, int DoorVersion);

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
    static bool CorridorPrefix(NavQuery __instance, NavRef __0, Vector3 __1, NavRef __2, Vector3 __3, NavAgent __4, bool __5,
        string? __6, long __7, ref NavQuery.Corridor? __result)
    {
        var (start, startPoint, goal, goalPoint, agent, partial, startDoor, deadline) = (__0, __1, __2, __3, __4, __5, __6, __7);
        t_searches++;
        t_virtual = null;
        t_store = null;
        t_proof = null;
        t_iterations = -1;
        if (t_plain > 0 || deadline != 0 || agent is null || agent.DoorsClosed || !(s_guardOn || s_memoOn)) return true;

        try
        {
            var access = s_access!;
            if (s_guardOn && !partial && startDoor is null && goal.Zone >= 0 && Hopeless(access, __instance, start, goal, agent, out int region))
            {
                if (ToCheck(ref s_skipAnswers))
                {
                    t_proof = new Proof(null, __instance.Doors?.Version ?? 0);
                    return true;
                }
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
                // The flags given back need the thread's scratch: on a thread that has none yet, the search runs (and is stored).
                if (access.Scratch() is not null && s_memo!.Find(key) is { } hit)
                {
                    if (ToCheck(ref s_memoAnswers))
                    {
                        // The hazard layer must read the search that runs, not the remembered one.
                        SearchMemo.ClearLastHit();
                        t_proof = new Proof(hit, doors?.Version ?? 0);
                        return true;
                    }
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
            t_proof = null;
            Fault("the search's prefix", e);
        }
        return true;
    }

    /// <summary>
    /// After a skipped or remembered search: the thread's scratch is marked not exhaustive and not at the limit (a reader the
    /// guards do not cover, another mod's, then reads "nothing reached" rather than an older search's ground), and the search is kept to run for
    /// real when the scratch is read. A remembered search leaves the flags as it left them when it ran.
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
            if (t_store is not null && s_access?.Iterations is { } read) t_iterations = read(__result);
        }
        catch (Exception e)
        {
            Fault("the iteration reader", e);
        }
    }

    /// <summary>
    /// FindCorridor's postfix: checks the answer a guard would have given against the search that ran (2.3.0), and remembers a costly search
    /// that ran; neither when the doors changed while it ran.
    /// </summary>
    static void CorridorPostfix(NavQuery __instance, NavQuery.Corridor? __result)
    {
        if (t_proof is { } proof)
        {
            t_proof = null;
            try
            {
                if ((__instance.Doors?.Version ?? 0) != proof.DoorVersion) return;
                Interlocked.Increment(ref s_checked);
                if (!Same(proof.Memo, __result)) Wrong(skip: proof.Memo is null);
            }
            catch (Exception e)
            {
                Fault("the answers' check", e);
            }
            return;
        }
        var ticket = t_store;
        t_store = null;
        if (ticket is null || t_iterations < SearchMemo.MinIterations || !s_memoOn) return;

        try
        {
            var key = ticket.Key;
            if ((__instance.Doors?.Version ?? 0) != key.DoorVersion) return;

            // A nearest-point search's caller reads the ground it closed (LastSearchReachedRanges) right after it: kept with it, and the flags
            // the search left in the scratch.
            var access = s_access!;
            if (key.Partial && access.ReachedRanges is null) return;
            Array? ranges = key.Partial ? (Array)access.ReachedRanges!() : null;
            (bool, bool)? flags = access.Scratch() is { } scratch ? (access.GetExhaustive(scratch), access.GetHitLimit?.Invoke(scratch) ?? false) : null;
            var entry = new MemoEntry(__result is null ? null : [.. __result.Polygons], __result?.Start ?? default, __result?.Goal ?? default,
                __result?.Iterations ?? t_iterations, ranges, flags);
            s_memo!.Store(key, entry);
        }
        catch (Exception e)
        {
            Fault("the memo's store", e);
        }
    }

    /// <summary>Whether the remembered answer (null: a skipped search's, no corridor) is <paramref name="real"/>, bit for bit.</summary>
    static bool Same(MemoEntry? memo, NavQuery.Corridor? real)
    {
        if (memo?.Polygons is not { } polygons || real is null) return memo?.Polygons is null && real is null;
        return real.Polygons.SequenceEqual(polygons) && Bits(real.Start) == Bits(memo.Start) && Bits(real.Goal) == Bits(memo.Goal);

        static (int, int, int) Bits(Vector3 v) =>
            (BitConverter.SingleToInt32Bits(v.X), BitConverter.SingleToInt32Bits(v.Y), BitConverter.SingleToInt32Bits(v.Z));
    }

    static void FindPathPrefix(out long __state) => __state = t_searches;

    /// <summary>
    /// The exact path entry's postfix (NavQuery.TryFindCorridor): when it found a start but no goal, it cleared the scratch's Exhaustive and
    /// HitLimit flags without searching; a skipped search run later for its scratch must then leave the flags cleared too.
    /// </summary>
    static void FindPathPostfix(long __state, ref NavRef __4)
    {
        if (t_virtual is { } v && t_searches == __state && __4.Zone >= 0) v.Cleared = true;
    }

    /// <summary><see cref="FindPathPostfix"/> on a MeitouClient where the start is another parameter.</summary>
    static void FindPathPostfixAny(long __state, object[] __args)
    {
        if (t_virtual is { } v && t_searches == __state && __args[s_startArg] is NavRef { Zone: >= 0 }) v.Cleared = true;
    }

    /// <summary>NextStart's prefix, and that of every reader the guards do not know: the scratch made real first (it reads the failed search's region), then nothing skipped inside.</summary>
    static void ReaderPrefix()
    {
        Materialize();
        t_plain++;
    }

    static void ReaderFinalizer() => t_plain = Math.Max(0, t_plain - 1);

    /// <summary>LastSearchReached's prefix: a skipped or remembered search is run first.</summary>
    static void LastSearchPrefix() => Materialize();

    /// <summary>
    /// LastSearchReachedRanges' prefix: a remembered nearest-point search answers with the ranges it remembered (a new array each time: the
    /// game's caller owns it); any other is run first. The game's own method also fills two buffers of the scratch that only it reads.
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
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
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
                if (target.Areas[to.Polygon] == NavArea.Door && access.IsDoorClosed!(query, target, to.Polygon)) return null;
                if (!access.Fits!(query, at, edge, to, radius)) return null;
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
