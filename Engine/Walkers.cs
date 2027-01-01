using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// The walker fixes' switches as a world uses them (1.3.0): each changes NPC behaviour, never a player character's.
/// </summary>
/// <param name="BackOff">An NPC that got no path waits longer before its next walk (2 s doubling to 60 s) while it stays put and no door
/// changes.</param>
/// <param name="Recover">An NPC at the block limit that stands off the navmesh is put back on the last waypoint it passed that is on the
/// navmesh, or, on the mesh, steps its path cursor back when it can reach the previous waypoint but not the current one.</param>
/// <param name="LongSteps">A long step (a far or off-screen character's) that does not stand at its end is tested in short pieces.</param>
/// <param name="FloorBand">The movement wall test leaves out walls nearer another floor than the walker's own, where floors are stacked closer than 32.</param>
public readonly record struct WalkerTuning(bool BackOff, bool Recover, bool LongSteps, bool FloorBand)
{
    /// <summary>Whether any fix is on.</summary>
    public bool Any => BackOff || Recover || LongSteps || FloorBand;

    /// <summary>The tuning in words, for the "In force" row and the log.</summary>
    public string Describe()
    {
        var on = new List<string>();
        if (BackOff) on.Add("back-off");
        if (Recover) on.Add("off-mesh recovery");
        if (LongSteps) on.Add("long steps in pieces");
        if (FloorBand) on.Add("wall floor band");
        return on.Count == 0 ? "walker fixes off" : "walker fixes: " + string.Join(", ", on);
    }
}

/// <summary>What the walker fixes did since the game started (all worlds), for the rows and the log.</summary>
public readonly record struct WalkerCounters(long BackOffs, long AsksHeld, long BackOffResets, long Recoveries, long CursorBacks,
    long LongSteps, long FloorBands, long Faults)
{
    /// <summary>Of <see cref="BackOffs"/>, the runs' steps that came from a repeated Provisional (search-limit) answer (1.3.1).</summary>
    public long ProvisionalBackOffs { get; init; }

    /// <summary>Faults caught in each fix's code (they add up to <see cref="Faults"/>).</summary>
    public long BackOffFaults { get; init; }

    /// <summary>Faults caught in the off-mesh recovery's code.</summary>
    public long RecoverFaults { get; init; }

    /// <summary>Faults caught in the long steps' code.</summary>
    public long LongStepFaults { get; init; }

    /// <summary>Faults caught in the floor band's code.</summary>
    public long FloorBandFaults { get; init; }

    /// <summary>Follower back-off (1.3.2): waits longer than the game's own before a follower's next path ask (after a no-path, or a repeated
    /// Provisional answer).</summary>
    public long FollowerWaits { get; init; }

    /// <summary>Follower path asks the game would have made but the back-off held (counted at the game's own 2 s cadence).</summary>
    public long FollowerAsksHeld { get; init; }

    /// <summary>Follower back-off runs ended early (the walker, its goal or its leader moved, the leader changed, or a door changed).</summary>
    public long FollowerRunsEnded { get; init; }

    /// <summary>Walkers just beside the navmesh (no polygon under them, one within 5) put on the nearest polygon point at the block limit (1.3.2).</summary>
    public long BesideRecoveries { get; init; }

    /// <summary>Walls the floor band's seam rule left out of an NPC's own move (1.3.3): an edge where the floor continues across at the same height
    /// on another polygon (an unjoined seam). Not part of <see cref="FloorBands"/>.</summary>
    public long SeamDrops { get; init; }
}

/// <summary>
/// Whether the walker fixes' world side runs (1.3.1): the walkers system told ready, the tuning it last applied from the host's command, and the
/// world tick it last ran its inputs at. Kept for the rows and for telemetry; never read by the simulation, never hashed.
/// </summary>
/// <param name="WorldsReady">Worlds whose walkers system was told ready (a new game, a load).</param>
/// <param name="CommandsApplied">Walker-tuning commands the walkers system applied.</param>
/// <param name="Applied">The tuning the running world applied last (as far as this MeitouClient has the fixes), null before the first command.</param>
/// <param name="AppliedTick">The world tick of that command.</param>
/// <param name="LastTick">The world tick the walkers system last ran (its inputs phase), -1 before the first.</param>
public readonly record struct WalkerStatus(long WorldsReady, long CommandsApplied, WalkerTuning? Applied, long AppliedTick, long LastTick);

/// <summary>
/// The walker fixes (1.3.0): Harmony patches on MeitouClient's movement code and the AI's walk request, each behind its own switch in the world's
/// <see cref="WalkerTuning"/> (sent by the host, so every world that runs uses the host's), each for NPCs only. With every switch off each patch
/// returns at once and changes nothing. Their state is kept per character (<see cref="CharacterCold"/>, so a reused slot starts fresh) and per
/// world, enters the state hash while a fix is on, and is not saved: after a load every walker starts without a back-off or a recovery wait.
/// <list type="number">
/// <item><b>Back-off</b> (stage 2 case 5): after a no-path answer for an NPC (MovementSystem.NoPathFound) its next walk the AI asks for
/// (AiSystem.WalkTo) waits 2 s, then 4, 8 ... up to 60 s for each further no-path while it stays within 8 of where the run began; a found path
/// (TakePath), a door opened or shut anywhere (the navmesh's door version) or a move of more than 8 ends it, so a gate that opens is answered
/// at the next think. 1.3.2: followers too (MovementSystem.AskFollowPath, not WalkTo): after a no-path or a repeated Provisional answer an NPC
/// follower's own wait before its next path ask (TaskTime, which the game sets to 2 s) is raised to the same 2, 4, 8 ... 60 s while it, its goal
/// (the formation slot) and its leader stay within 8 and the leader is the same; when one moves, the wait drops back to the game's own. Never
/// for a player character or a follower of one.</item>
/// <item><b>Off-mesh recovery</b> (case 3): when an NPC's blocked repaths reach the limit (AsksAgainBlocked, before the game gives the walk up),
/// at most once a game minute: off the navmesh (no navmesh layer within 6 of its height) it is put on the last waypoint it passed whose navmesh
/// lies within 3 of the waypoint (at most 30 away), and the game asks again from there; on the mesh, when it cannot cut to its waypoint but can to
/// the one before, the cursor steps back to that one and the walk goes on. 1.3.2: a walker with no navmesh polygon under it but one within 5
/// (beside the mesh: the game's 2-unit edge tolerance kept it "on the mesh" for the height test) is put on the nearest point of that polygon
/// and asks again, under the same once-a-minute limit.</item>
/// <item><b>Long steps in pieces</b> (cases 4 and 6): a step longer than 5 (a far or off-screen character's) that does not stand at its end (MovementSystem.Place tests only the end,
/// with the walker's height, so a step that ends below a steep stair is refused) is walked in pieces of at most 3 (a normal step), each from the last's
/// height; when every piece stands the step is taken at the last one's height.</item>
/// <item><b>Wall floor band</b> (case 2): of the walls within 16 in height that NavmeshWalkability.Slide gathers for an NPC's own move, those whose
/// height is nearer another navmesh floor at the walker's point than its own floor (the one nearest its feet) are left out; where there is one
/// floor, or the others are 32 or more away (or within 1.5), nothing changes.</item>
/// </list>
/// </summary>
public static class Walkers
{
    #region Constants

    /// <summary>The game's wait after a no-path (MovementSystem.NoPathFound's TaskTime), the back-off's first step.</summary>
    public const float FirstWait = 2f;

    /// <summary>The back-off's longest wait.</summary>
    public const float MaxWait = 60f;

    /// <summary>How far a walker may move before its back-off run ends (it is no longer the same place asking).</summary>
    public const float StayRadius = 8f;

    /// <summary>The game's blocked-repath limit on the navmesh part (MovementSystem.AsksAgainBlocked: 3).</summary>
    public const int BlockedLimit = 3;

    /// <summary>The game's blocked limit on the provisional long-range part (5).</summary>
    public const int ProvisionalLimit = 5;

    /// <summary>The game seconds between two recoveries (or cursor steps back) of one walker.</summary>
    public const float RecoverEvery = 60f;

    /// <summary>A walker with no navmesh layer within this of its height is off the navmesh.</summary>
    public const float OffMeshHeight = 6f;

    /// <summary>A waypoint is on the navmesh when a layer lies within this of its height.</summary>
    public const float WaypointHeight = 3f;

    /// <summary>
    /// The farthest a walker beside the navmesh is moved onto it (1.3.2): past the game's own edge tolerance (2, within which TryStand still
    /// stands) by about one human walker's radius (4) less the step it holds; a walker farther out is the 30-reach recovery's (its last waypoint
    /// on the mesh), not a nudge.
    /// </summary>
    public const float BesideReach = 5f;

    /// <summary>How far inside the nearest polygon a walker beside the mesh is put (from the point on its edge).</summary>
    public const float BesideInset = 0.5f;

    /// <summary>The game's MovementSystem character task for a follower (CharacterTask.Follow).</summary>
    const byte FollowTask = 3;

    /// <summary>The farthest a recovery moves a walker.</summary>
    public const float RecoverReach = 30f;

    /// <summary>Steps longer than this are tested in pieces: above a step at the normal cadence (up to about 3.1 in the lab), so only the long steps of
    /// far or off-screen characters are.</summary>
    public const float LongStep = 5f;

    /// <summary>The longest piece of a long step: a step at the normal cadence (about 3), so a long step climbs or drops no steeper than a walker at
    /// normal speed may (the game lets a step rise or drop 12).</summary>
    public const float Piece = 3f;

    /// <summary>The game's wall band (NavmeshWalkability.AddWalls).</summary>
    public const float GameBand = 16f;

    /// <summary>Floors closer than this to the walker's own count as its own (the floor band).</summary>
    public const float MinBand = 1.5f;

    #endregion

    #region State

    /// <summary>One world's tuning.</summary>
    sealed class WorldState
    {
        public WalkerTuning Tuning;
    }

    /// <summary>One character's back-off and recovery state.</summary>
    internal sealed class Memo
    {
        /// <summary>No-path answers in the current run (0: none).</summary>
        public int Streak;

        /// <summary>Where the run began.</summary>
        public Vector2 Anchor;

        /// <summary>The navmesh's door version when the run began.</summary>
        public int Door;

        /// <summary>The first tick the AI may ask for a walk again.</summary>
        public long NextAsk;

        /// <summary>The tick of the last recovery or cursor step back; long.MinValue for none.</summary>
        public long LastFix = long.MinValue;

        /// <summary>The goal of the walk whose Provisional answers the run counts (1.3.1); a Provisional answer for another goal starts a new run.</summary>
        public Vector2 Goal;

        /// <summary>A first Provisional answer was seen for <see cref="Goal"/> at <see cref="Anchor"/> (1.3.1): the next one starts the wait.</summary>
        public bool Seen;

        /// <summary>The run is a follower's (1.3.2): its wait is the game's TaskTime before AskFollowPath, not the AI's WalkTo.</summary>
        public bool Follower;

        /// <summary>A follower run's leader, and where it stood when the run began.</summary>
        public CharacterId Leader;

        public Vector2 LeaderAt;

        /// <summary>A follower run: the tick the game itself would have let it ask again (the run's end drops its wait back to this).</summary>
        public long Due;

        /// <summary>A follower run: the tick from which the next held ask is counted (counters only, not in the hash).</summary>
        public long NextHeld;

        /// <summary>Whether the memo holds anything the world depends on.</summary>
        public bool Active => Streak > 0 || Seen || LastFix != long.MinValue;
    }

    static readonly ConditionalWeakTable<World, WorldState> s_worlds = new();
    static readonly ConditionalWeakTable<CharacterCold, Memo> s_memos = new();

    /// <summary>The last world looked up and its state (one object, so a reader on another thread never sees half of it).</summary>
    sealed record LastWorld(World World, WorldState State);

    static LastWorld? s_last;

    static long s_backOffs, s_asksHeld, s_resets, s_recoveries, s_cursorBacks, s_longSteps, s_floorBands, s_faults;
    static long s_provisional, s_faultBackOff, s_faultRecover, s_faultLongSteps, s_faultFloorBand;
    static long s_followerWaits, s_followerHeld, s_followerResets, s_beside, s_seams;
    static long s_worldsReady, s_commandsApplied, s_appliedTick = -1, s_lastTick = -1;
    static WalkerTuning? s_applied;

    /// <summary>The world whose path answers are being applied on this thread (MovementSystem.ApplyAnswers), for TakePath's postfix.</summary>
    [ThreadStatic] static World? t_answers;

    /// <summary>The world whose followers this thread thinks (MovementSystem.ThinkFollow), for AskFollowPath's prefix.</summary>
    [ThreadStatic] static World? t_follow;

    [ThreadStatic] static List<float>? t_under;

    static Func<World, Squad?, CharacterCold, CharacterId>? s_followed;

    /// <summary>Whether the back-off's follower part could be installed (1.3.2).</summary>
    static bool s_followers;

    [ThreadStatic] static bool t_floor;
    [ThreadStatic] static List<float>? t_heights;

    static Func<IWalkability, NavmeshWalkability?>? s_navOf;
    /// <summary>The game's CanCut (from, to, fine, at most this far); null when this MeitouClient has none that fits: the recovery then runs without
    /// its step back to the previous waypoint (2.4.1).</summary>
    static Func<IWalkability, Vector3, Vector3, bool, float, bool>? s_canCut;
    static bool s_installed;

    /// <summary>Which fixes could be installed on this MeitouClient (a fix whose target is missing or changed stays off).</summary>
    public static WalkerTuning Available { get; private set; }

    /// <summary>Why a fix was left out, when one was.</summary>
    public static string? Missing { get; private set; }

    /// <summary>The counters now.</summary>
    public static WalkerCounters Counters => new(Interlocked.Read(ref s_backOffs), Interlocked.Read(ref s_asksHeld), Interlocked.Read(ref s_resets),
        Interlocked.Read(ref s_recoveries), Interlocked.Read(ref s_cursorBacks), Interlocked.Read(ref s_longSteps), Interlocked.Read(ref s_floorBands),
        Interlocked.Read(ref s_faults))
    {
        ProvisionalBackOffs = Interlocked.Read(ref s_provisional),
        BackOffFaults = Interlocked.Read(ref s_faultBackOff),
        RecoverFaults = Interlocked.Read(ref s_faultRecover),
        LongStepFaults = Interlocked.Read(ref s_faultLongSteps),
        FloorBandFaults = Interlocked.Read(ref s_faultFloorBand),
        FollowerWaits = Interlocked.Read(ref s_followerWaits),
        FollowerAsksHeld = Interlocked.Read(ref s_followerHeld),
        FollowerRunsEnded = Interlocked.Read(ref s_followerResets),
        BesideRecoveries = Interlocked.Read(ref s_beside),
        SeamDrops = Interlocked.Read(ref s_seams),
    };

    /// <summary>Whether the world side runs: see <see cref="WalkerStatus"/>.</summary>
    public static WalkerStatus Status => new(Interlocked.Read(ref s_worldsReady), Interlocked.Read(ref s_commandsApplied), s_applied,
        Interlocked.Read(ref s_appliedTick), Interlocked.Read(ref s_lastTick));

    /// <summary>
    /// The counters and the status under stable names, for telemetry to read by reflection (1.3.1; the names do not change in later versions,
    /// new ones may be added): <c>installed.backoff</c> ... (1 or 0: the fix could be patched), <c>world.backoff</c> ... (1 or 0: on in the
    /// running world), <c>system.worldsReady</c>, <c>system.commandsApplied</c>, <c>system.appliedTick</c>, <c>system.lastTick</c>,
    /// <c>backoff.acted</c>, <c>backoff.provisional</c>, <c>backoff.asksHeld</c>, <c>backoff.runsEnded</c>, <c>backoff.faults</c>,
    /// <c>recover.acted</c>, <c>recover.recovered</c>, <c>recover.cursorBacks</c>, <c>recover.faults</c>, <c>longsteps.acted</c>,
    /// <c>longsteps.faults</c>, <c>floorband.acted</c>, <c>floorband.faults</c>, <c>faults</c>; 1.3.2: <c>backoff.followerWaits</c>,
    /// <c>backoff.followerAsksHeld</c>, <c>backoff.followerRunsEnded</c>, <c>recover.beside</c> (in <c>recover.acted</c> too); 1.3.3:
    /// <c>floorband.seamDropped</c> (not in <c>floorband.acted</c>).
    /// </summary>
    public static IReadOnlyDictionary<string, long> Snapshot()
    {
        var c = Counters;
        var s = Status;
        var a = Available;
        var w = s.Applied ?? default;
        static long B(bool b) => b ? 1 : 0;
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["installed.backoff"] = B(a.BackOff), ["installed.recover"] = B(a.Recover), ["installed.longsteps"] = B(a.LongSteps),
            ["installed.floorband"] = B(a.FloorBand),
            ["world.backoff"] = B(w.BackOff), ["world.recover"] = B(w.Recover), ["world.longsteps"] = B(w.LongSteps), ["world.floorband"] = B(w.FloorBand),
            ["system.worldsReady"] = s.WorldsReady, ["system.commandsApplied"] = s.CommandsApplied, ["system.appliedTick"] = s.AppliedTick,
            ["system.lastTick"] = s.LastTick,
            ["backoff.acted"] = c.BackOffs, ["backoff.provisional"] = c.ProvisionalBackOffs, ["backoff.asksHeld"] = c.AsksHeld,
            ["backoff.runsEnded"] = c.BackOffResets, ["backoff.followerWaits"] = c.FollowerWaits, ["backoff.followerAsksHeld"] = c.FollowerAsksHeld,
            ["backoff.followerRunsEnded"] = c.FollowerRunsEnded, ["backoff.faults"] = c.BackOffFaults,
            ["recover.acted"] = c.Recoveries + c.CursorBacks + c.BesideRecoveries, ["recover.recovered"] = c.Recoveries,
            ["recover.beside"] = c.BesideRecoveries, ["recover.cursorBacks"] = c.CursorBacks,
            ["recover.faults"] = c.RecoverFaults,
            ["longsteps.acted"] = c.LongSteps, ["longsteps.faults"] = c.LongStepFaults,
            ["floorband.acted"] = c.FloorBands, ["floorband.seamDropped"] = c.SeamDrops, ["floorband.faults"] = c.FloorBandFaults,
            ["faults"] = c.Faults,
        };
    }

    /// <summary>The walkers system was told a world is ready (it starts without the fixes until the host's command).</summary>
    public static void NoteReady(World world)
    {
        Interlocked.Increment(ref s_worldsReady);
        s_applied = null;
        Interlocked.Exchange(ref s_appliedTick, -1);
    }

    /// <summary>The walkers system ran its inputs phase; <paramref name="applied"/>: the host's command it applied this tick, if any.</summary>
    public static void NoteInputs(World world, WalkerTuning? applied)
    {
        Interlocked.Exchange(ref s_lastTick, world.Tick);
        if (applied is not { } t) return;

        Interlocked.Increment(ref s_commandsApplied);
        Interlocked.Exchange(ref s_appliedTick, world.Tick);
        s_applied = TuningOf(world);
    }

    /// <summary>Sets the counters to zero (the lab, between runs).</summary>
    public static void ResetCounters() =>
        s_backOffs = s_asksHeld = s_resets = s_recoveries = s_cursorBacks = s_longSteps = s_floorBands = s_faults =
            s_provisional = s_faultBackOff = s_faultRecover = s_faultLongSteps = s_faultFloorBand = s_followerWaits = s_followerHeld = s_followerResets =
            s_beside = s_seams = 0;

    /// <summary>Sets <paramref name="world"/>'s tuning (the mod's system, from the host's command; the lab directly). Serial phases only.</summary>
    public static void SetTuning(World world, WalkerTuning tuning) => s_worlds.GetValue(world, _ => new WorldState()).Tuning = tuning;

    /// <summary><paramref name="world"/>'s tuning, as far as this MeitouClient has the fixes.</summary>
    public static WalkerTuning TuningOf(World world)
    {
        var last = s_last;
        WorldState? state;
        if (last is not null && ReferenceEquals(last.World, world)) state = last.State;
        else if (s_worlds.TryGetValue(world, out state)) s_last = new LastWorld(world, state);
        else return default;

        var t = state.Tuning;
        var a = Available;
        return new WalkerTuning(t.BackOff && a.BackOff, t.Recover && a.Recover, t.LongSteps && a.LongSteps, t.FloorBand && a.FloorBand);
    }

    /// <summary>
    /// Adds the world's walker state to the state hash while a fix is on: the tuning and, in slot order, every character's back-off run and last
    /// recovery. Nothing at all while every fix is off, so a world without them hashes as before.
    /// </summary>
    public static void Hash(World world, ref StateHasher hasher)
    {
        var t = TuningOf(world);
        if (!t.Any) return;

        hasher.Add(t.BackOff);
        hasher.Add(t.Recover);
        hasher.Add(t.LongSteps);
        hasher.Add(t.FloorBand);
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } cold || !s_memos.TryGetValue(cold, out var m) || !m.Active) continue;

            hasher.Add(slot);
            hasher.Add(m.Streak);
            hasher.Add(m.Anchor);
            hasher.Add(m.Door);
            hasher.Add(m.NextAsk);
            hasher.Add(m.LastFix);
            hasher.Add(m.Seen);
            hasher.Add(m.Goal);
            hasher.Add(m.Follower);
            hasher.Add(m.Leader.Slot);
            hasher.Add(m.Leader.Generation);
            hasher.Add(m.LeaderAt);
            hasher.Add(m.Due);
        }
    }

    #endregion

    #region Install

    const string Movement = "Meitou.Simulation.Movement.MovementSystem";
    const string Ai = "Meitou.Simulation.Ai.AiSystem";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";

    /// <summary>The fingerprint of every method the fixes looked up at install ("missing" for one not found), by "Type.Name" (2.1.1).</summary>
    public static IReadOnlyDictionary<string, string> LookedUp { get; private set; } = new Dictionary<string, string>();

    /// <summary>
    /// Whether <paramref name="prints"/> are those of the known MeitouClient (<see cref="KnownPrints.Walkers"/>): the walker fixes are not
    /// turned off on changed code (they change NPC behaviour on purpose, no answer has to stay the game's), but the log says so (2.1.1).
    /// </summary>
    public static string CodeMatch(IReadOnlyDictionary<string, string> prints)
    {
        var changed = prints.Where(p => KnownPrints.Walkers.GetValueOrDefault(p.Key) != p.Value).Select(p => p.Key).ToList();
        return changed.Count == 0
            ? $"the {prints.Count} methods they look up are as on MeitouClient {KnownPrints.Version}"
            : $"{changed.Count} of the {prints.Count} methods they look up changed since MeitouClient {KnownPrints.Version} "
              + $"({string.Join(", ", changed)}); the fixes run as installed";
    }

    /// <summary>
    /// Finds the fixes' targets on the running MeitouClient and patches them; a fix whose targets are missing, have other parameters or could be
    /// inlined (IL of 100 bytes or less) is left out and logged. Once per process.
    /// </summary>
    public static WalkerTuning Install(Harmony harmony, Action<string> log)
    {
        if (s_installed) return Available;
        s_installed = true;
        var missing = new List<string>();
        var asm = typeof(MovementSystem).Assembly;

        var looked = new Dictionary<string, MethodInfo?>();
        MethodInfo? Find(string type, string name, int parameters, bool largest = false)
        {
            var t = asm.GetType(type);
            var all = t?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                .Where(m => m.Name == name).OrderByDescending(m => m.GetParameters().Length).ToList();
            var m = largest ? all?.FirstOrDefault() : all?.FirstOrDefault(x => x.GetParameters().Length == parameters);
            looked[$"{type.Split('.')[^1]}.{name}"] = m is not null && (largest || m.GetParameters().Length == parameters) ? m : null;
            int il = m?.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0;
            if (m is null || (!largest && m.GetParameters().Length != parameters)) missing.Add($"{type.Split('.')[^1]}.{name} not found");
            else if (il <= Targets.MaxInlineIl) missing.Add($"{type.Split('.')[^1]}.{name} too small to patch ({il} bytes)");
            else return m;
            return null;
        }

        HarmonyMethod Own(string name) => new(typeof(Walkers).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!);

        var navOf = asm.GetType(Walk)?.GetMethod("Of", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, [typeof(IWalkability)]);
        var canCut = asm.GetType(Movement)?.GetMethod("CanCut", BindingFlags.NonPublic | BindingFlags.Static,
            [typeof(IWalkability), typeof(Vector3), typeof(Vector3), typeof(bool), typeof(float)]);
        looked["NavmeshWalkability.Of"] = navOf;
        looked["MovementSystem.CanCut"] = canCut;
        if (navOf?.ReturnType == typeof(NavmeshWalkability)) s_navOf = navOf.CreateDelegate<Func<IWalkability, NavmeshWalkability?>>();
        if (canCut?.ReturnType == typeof(bool)) s_canCut = canCut.CreateDelegate<Func<IWalkability, Vector3, Vector3, bool, float, bool>>();
        if (s_navOf is null) missing.Add("NavmeshWalkability.Of not found");
        if (s_canCut is null) missing.Add("the off-mesh recovery's step back to the previous waypoint (MovementSystem.CanCut not found)");

        bool backOff = false, recover = false, longSteps = false, floorBand = false;
        // Each fix on its own (2.3.0): one whose hooks use something that is gone, or whose patch fails, is left out and the others go on.
        void Fix(string name, string[] hooks, Action patch)
        {
            try
            {
                if (Gate.MissingFrom(typeof(Walkers), hooks) is { } gone) missing.Add($"{name}: {gone}");
                else patch();
            }
            catch (Exception e)
            {
                missing.Add($"{name}: patching failed: {e.GetType().Name} {e.Message}");
                log($"walker fixes: patching the {name} failed, it stays off: {e}");
            }
        }

        Fix("back-off", [nameof(AnswersPrefix), nameof(AnswersFinalizer), nameof(NoPathPostfix), nameof(WalkToPrefix), nameof(TakePathPostfix),
            nameof(AskFollowPrefix), nameof(ThinkFollowPrefix), nameof(ThinkFollowFinalizer)], () =>
        {
            var noPath = Find(Movement, "NoPathFound", 5);
            var walkTo = Find(Ai, "WalkTo", 4);
            var takePath = Find(Movement, "TakePath", 0, largest: true);
            var answers = Find(Movement, "ApplyAnswers", 1);
            if (takePath is not null && (takePath.GetParameters().Length < 4 || takePath.GetParameters()[3].ParameterType != typeof(PathResult)))
            {
                missing.Add("MovementSystem.TakePath has other parameters");
                takePath = null;
            }
            var askFollow = Find(Movement, "AskFollowPath", 7);
            var thinkFollow = Find(Movement, "ThinkFollow", 7);
            var followed = asm.GetType(Movement)?.GetMethod("Followed", BindingFlags.NonPublic | BindingFlags.Static,
                [typeof(World), typeof(Squad), typeof(CharacterCold)]);
            looked["MovementSystem.Followed"] = followed;
            looked["NavmeshWalkability.ClosedDoor"] = typeof(NavmeshWalkability).GetMethod("ClosedDoor", BindingFlags.NonPublic | BindingFlags.Static,
                [typeof(ZoneNavMesh), typeof(int), typeof(NavDoors)]);
            if (followed is not null && followed.ReturnType == typeof(CharacterId))
                s_followed = followed.CreateDelegate<Func<World, Squad?, CharacterCold, CharacterId>>();
            else missing.Add("MovementSystem.Followed not found");
            if (noPath is not null && walkTo is not null && takePath is not null && answers is not null && s_navOf is not null)
            {
                harmony.Patch(answers, prefix: Own(nameof(AnswersPrefix)), finalizer: Own(nameof(AnswersFinalizer)));
                harmony.Patch(noPath, postfix: Own(nameof(NoPathPostfix)));
                harmony.Patch(walkTo, prefix: Own(nameof(WalkToPrefix)));
                harmony.Patch(takePath, postfix: Own(nameof(TakePathPostfix)));
                backOff = true;
                // The followers' part (1.3.2): their asks go through AskFollowPath inside ThinkFollow, gated by the game's TaskTime.
                if (askFollow is not null && thinkFollow is not null && s_followed is not null)
                {
                    // AskFollowPath first: a patched method is no longer inlined, and ThinkFollow's replacement (compiled when it is patched)
                    // would otherwise take AskFollowPath's IL in without the prefix.
                    harmony.Patch(askFollow, prefix: Own(nameof(AskFollowPrefix)));
                    harmony.Patch(thinkFollow, prefix: Own(nameof(ThinkFollowPrefix)), finalizer: Own(nameof(ThinkFollowFinalizer)));
                    s_followers = true;
                }
                else missing.Add("back-off for followers left out");
            }
        });

        Fix("off-mesh recovery", [nameof(BlockedPrefix)], () =>
        {
            var blocked = Find(Movement, "AsksAgainBlocked", 3);
            if (blocked is not null && s_navOf is not null)
            {
                harmony.Patch(blocked, prefix: Own(nameof(BlockedPrefix)));
                recover = true;
            }
        });

        Fix("long steps in pieces", [nameof(PlacePrefix)], () =>
        {
            var place = Find(Movement, "Place", 10);
            if (place is not null)
            {
                harmony.Patch(place, prefix: Own(nameof(PlacePrefix)));
                longSteps = true;
            }
        });

        Fix("wall floor band", [nameof(AddWallsPrefix), nameof(AddWallsPostfix), nameof(HeightGap), nameof(SlidePrefix), nameof(SlidePostfix), nameof(MovePrefix),
            nameof(MovePostfix)], () =>
        {
            var move = Find(Movement, "MoveCharacter", 6);
            var slide = Find(Walk, "Slide", 3);
            var addWalls = Find(Walk, "AddWalls", 7);
            if (move is not null && slide is not null && addWalls is not null && BandSite(addWalls))
            {
                // 1.3.3: the seam rule, a prefix and postfix round the same method (its walls list and its polygon's edges are the game's own).
                s_closedDoor = typeof(NavmeshWalkability).GetMethod("ClosedDoor", BindingFlags.NonPublic | BindingFlags.Static, [typeof(ZoneNavMesh), typeof(int), typeof(NavDoors)])
                    is { ReturnType: var rt } closed && rt == typeof(bool) ? closed.CreateDelegate<Func<ZoneNavMesh, int, NavDoors, bool>>() : null;
                bool seams = s_closedDoor is not null && SeamAccessors(addWalls);
                harmony.Patch(addWalls, prefix: seams ? Own(nameof(AddWallsPrefix)) : null, postfix: seams ? Own(nameof(AddWallsPostfix)) : null,
                    transpiler: Own(nameof(AddWallsTranspiler)));
                if (!seams) missing.Add("the floor band's seam rule left out (NavmeshWalkability.ClosedDoor or its Wall type changed)");
                harmony.Patch(slide, prefix: Own(nameof(SlidePrefix)), postfix: Own(nameof(SlidePostfix)));
                harmony.Patch(move, prefix: Own(nameof(MovePrefix)), postfix: Own(nameof(MovePostfix)));
                floorBand = true;
            }
            else if (addWalls is not null && !BandSite(addWalls)) missing.Add("NavmeshWalkability.AddWalls has no single |dy| > 16 test");
        });

        Available = new WalkerTuning(backOff, recover, longSteps, floorBand);
        Missing = missing.Count == 0 ? null : string.Join("; ", missing);
        s_log = log;
        LookedUp = looked.ToDictionary(x => x.Key, x => x.Value is null ? "missing" : Gate.Fingerprint(x.Value));
        log($"walker fixes installed: {Available.Describe().Replace("walker fixes: ", "")}{(Missing is null ? "" : " (left out: " + Missing + ")")}; "
            + CodeMatch(LookedUp) + ".");
        return Available;
    }

    #endregion

    #region Helpers

    static NavmeshWalkability? NavOf(World world) => s_navOf?.Invoke(world.Walkability);

    static int DoorVersion(World world) => NavOf(world)?.Doors.Version ?? 0;

    static Memo MemoOf(CharacterCold cold) => s_memos.GetValue(cold, _ => new Memo());

    static bool Moved(Memo memo, Vector3 at) => Vector2.DistanceSquared(memo.Anchor, new Vector2(at.X, at.Z)) > StayRadius * StayRadius;

    static void Fault(Exception e, ref long fix)
    {
        if (Interlocked.Increment(ref s_faults) <= 3) s_log("walker fixes: fault " + e);
        if (Interlocked.Increment(ref fix) != FaultLimit) return;

        // 2.3.0: a fix that keeps failing turns off for the session, alone.
        var a = Available;
        Available = new WalkerTuning(a.BackOff && Interlocked.Read(ref s_faultBackOff) < FaultLimit, a.Recover && Interlocked.Read(ref s_faultRecover) < FaultLimit,
            a.LongSteps && Interlocked.Read(ref s_faultLongSteps) < FaultLimit, a.FloorBand && Interlocked.Read(ref s_faultFloorBand) < FaultLimit);
        s_log($"walker fixes: one turned off for the session after {FaultLimit} faults, the others run on; now {Available.Describe()}");
    }

    /// <summary>Faults in one fix's code after which that fix turns off for the session (2.3.0).</summary>
    public const int FaultLimit = 3;

    static Action<string> s_log = Console.WriteLine;

    /// <summary>Tests: a fault in the off-mesh recovery's code; and every fix that was installed back on, its faults forgotten.</summary>
    internal static void FaultForTests(Exception e) => Fault(e, ref s_faultRecover);

    internal static void RestoreForTests(WalkerTuning available)
    {
        s_faults = s_faultRecover = 0;
        Available = available;
    }

    /// <summary>The navmesh layers at (x, z), with the edge height within 2 when there is none (the game's TryStand does the same).</summary>
    static List<float> Layers(NavmeshWalkability nav, float x, float z, float nearY)
    {
        var list = t_heights ??= [];
        list.Clear();
        nav.World.HeightsAt(x, z, list, nearY, 2f);
        return list;
    }

    /// <summary>The layer nearest <paramref name="y"/> within <paramref name="within"/>, or null.</summary>
    static float? Near(List<float> layers, float y, float within)
    {
        float? best = null;
        foreach (float h in layers)
            if (MathF.Abs(h - y) <= within && (best is not { } b || MathF.Abs(h - y) < MathF.Abs(b - y))) best = h;
        return best;
    }

    #endregion

    #region Back-off

    /// <summary>NoPathFound's postfix: one more no-path in the NPC's run, and the wait before its next walk.</summary>
    static void NoPathPostfix(World __0, ref CharacterHot __2, CharacterCold __3)
    {
        try
        {
            if (!TuningOf(__0).BackOff || __3.IsPlayer) return;
            if (__2.Task == FollowTask && s_followers)
            {
                FollowerStep(__0, ref __2, __3, provisional: false);
                return;
            }

            var memo = MemoOf(__3);
            var at = __2.Position;
            int door = DoorVersion(__0);
            if (memo.Streak > 0 && (Moved(memo, at) || memo.Door != door || memo.Follower)) memo.Streak = 0;
            if (memo.Streak == 0)
            {
                memo.Anchor = new Vector2(at.X, at.Z);
                memo.Door = door;
                memo.Goal = __2.Goal;
                memo.Seen = false;
                memo.Follower = false;
            }

            memo.Streak = Math.Min(memo.Streak + 1, 16);
            float wait = MathF.Min(MaxWait, FirstWait * (1 << (memo.Streak - 1)));
            memo.NextAsk = __0.Tick + (long)MathF.Ceiling(wait / __0.TickSeconds);
            Interlocked.Increment(ref s_backOffs);
            Audit?.Invoke("backoff", __3, wait);
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultBackOff);
        }
    }

    /// <summary>WalkTo's prefix: an NPC in a back-off run asks for no walk until its wait is over (a move or a door change ends the run).</summary>
    static bool WalkToPrefix(World __0, int __1)
    {
        try
        {
            if (!TuningOf(__0).BackOff || __0.Characters.Cold(__1) is not { IsPlayer: false } cold) return true;
            if (!s_memos.TryGetValue(cold, out var memo) || memo.Streak == 0 || memo.Follower) return true;

            var at = __0.Characters.Next[__1].Position;
            if (Moved(memo, at) || memo.Door != DoorVersion(__0))
            {
                memo.Streak = 0;
                memo.Seen = false;
                Interlocked.Increment(ref s_resets);
                return true;
            }
            if (__0.Tick >= memo.NextAsk) return true;

            Interlocked.Increment(ref s_asksHeld);
            Audit?.Invoke("held", cold, memo.NextAsk - __0.Tick);
            return false;
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultBackOff);
            return true;
        }
    }

    /// <summary>ApplyAnswers' prefix: the world whose answers this thread applies, for <see cref="TakePathPostfix"/>.</summary>
    internal static void AnswersPrefix(World __0) => t_answers = __0;

    /// <summary>ApplyAnswers' finalizer: no world after it (also when it throws; the exception goes on).</summary>
    internal static Exception? AnswersFinalizer(Exception? __exception)
    {
        t_answers = null;
        return __exception;
    }

    /// <summary>
    /// TakePath's postfix: a path found ends the walker's back-off run. A Provisional answer (the search stopped at its limit and the game walks
    /// toward the goal on a partial path; 1.3.1) does not: for an NPC with the back-off on, the second and each further Provisional answer for the
    /// same goal while it stays within 8 of where the first came, with no door change, is a step of the run as a no-path is (2 s, then 4, 8 ...
    /// 60 s before the AI's next walk ask). The first is the game's own, without a wait.
    /// </summary>
    internal static void TakePathPostfix(ref CharacterHot __1, CharacterCold __2, PathResult __3)
    {
        try
        {
            if (t_answers is { } world && __3.IsProvisional && !__2.IsPlayer && TuningOf(world).BackOff)
            {
                if (__1.Task == FollowTask && s_followers) FollowerStep(world, ref __1, __2, provisional: true);
                else Provisional(world, ref __1, __2);
                return;
            }

            if (s_memos.TryGetValue(__2, out var memo) && (memo.Streak > 0 || memo.Seen))
            {
                if (memo.Streak > 0) Interlocked.Increment(ref memo.Follower ? ref s_followerResets : ref s_resets);
                memo.Streak = 0;
                memo.Seen = false;
                memo.Follower = false;
            }
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultBackOff);
        }
    }

    /// <summary>A character's back-off state for the tests: its run's length, the first tick it may ask again, whether a first Provisional answer
    /// was seen; null without one.</summary>
    internal static (int Streak, long NextAsk, bool Seen)? BackOffOf(CharacterCold cold) =>
        s_memos.TryGetValue(cold, out var m) ? (m.Streak, m.NextAsk, m.Seen) : null;

    /// <summary>A follower run for the tests (1.3.2): whether the memo is a follower's, its leader and the tick the game would have asked; null
    /// without a memo.</summary>
    internal static (bool Follower, int Streak, CharacterId Leader, long Due)? FollowerOf(CharacterCold cold) =>
        s_memos.TryGetValue(cold, out var m) ? (m.Follower, m.Streak, m.Leader, m.Due) : null;

    /// <summary>One Provisional answer for an NPC with the back-off on: see <see cref="TakePathPostfix"/>.</summary>
    static void Provisional(World world, ref CharacterHot n, CharacterCold cold)
    {
        var memo = MemoOf(cold);
        var at = n.Position;
        int door = DoorVersion(world);
        bool sameWalk = Vector2.DistanceSquared(memo.Goal, n.Goal) <= StayRadius * StayRadius;
        if ((memo.Streak > 0 || memo.Seen) && (Moved(memo, at) || memo.Door != door || !sameWalk || memo.Follower))
        {
            if (memo.Streak > 0) Interlocked.Increment(ref memo.Follower ? ref s_followerResets : ref s_resets);
            memo.Streak = 0;
            memo.Seen = false;
            memo.Follower = false;
        }
        if (memo.Streak == 0 && !memo.Seen)
        {
            memo.Seen = true;
            memo.Anchor = new Vector2(at.X, at.Z);
            memo.Door = door;
            memo.Goal = n.Goal;
            return;
        }

        memo.Streak = Math.Min(memo.Streak + 1, 16);
        float wait = MathF.Min(MaxWait, FirstWait * (1 << (memo.Streak - 1)));
        memo.NextAsk = world.Tick + (long)MathF.Ceiling(wait / world.TickSeconds);
        Interlocked.Increment(ref s_backOffs);
        Interlocked.Increment(ref s_provisional);
        Audit?.Invoke("provisional", cold, wait);
    }

    /// <summary>The character a follower follows (the game's own choice: its follow order, its AI's target, its owner, or its squad's acting
    /// leader); none when the game has none.</summary>
    static CharacterId LeaderOf(World world, CharacterCold cold)
    {
        var squad = cold.SquadId >= 0 ? world.Squads.Find(cold.SquadId) : null;
        return s_followed!(world, squad, cold);
    }

    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    /// <summary>Whether a follower's run is over: it, its goal (the slot it asks for) or its leader moved more than 8, the leader changed, a door
    /// changed.</summary>
    static bool FollowerMoved(World world, Memo memo, Vector3 at, Vector2 goal, CharacterId leader) =>
        Moved(memo, at) || memo.Door != DoorVersion(world) || Vector2.DistanceSquared(memo.Goal, goal) > StayRadius * StayRadius || leader != memo.Leader
        || leader.IsNone || Vector2.DistanceSquared(Flat(world.Characters.Previous[leader.Slot].Position), memo.LeaderAt) > StayRadius * StayRadius;

    /// <summary>
    /// One no-path (or, <paramref name="provisional"/>, Provisional) answer for an NPC follower with the back-off on (1.3.2): a step of its run,
    /// and its own wait before the next path ask (the game's TaskTime, which AskFollowPath waits out) raised to 2, 4, 8 ... 60 s. The first
    /// Provisional answer of a run is the game's own. Nothing for a follower of a player character.
    /// </summary>
    static void FollowerStep(World world, ref CharacterHot n, CharacterCold cold, bool provisional)
    {
        var leader = LeaderOf(world, cold);
        if (leader.IsNone || world.Characters.Cold(leader.Slot) is not { IsPlayer: false }) return;

        var memo = MemoOf(cold);
        var at = n.Position;
        if ((memo.Streak > 0 || memo.Seen) && (!memo.Follower || FollowerMoved(world, memo, at, n.Goal, leader)))
        {
            if (memo.Streak > 0) Interlocked.Increment(ref memo.Follower ? ref s_followerResets : ref s_resets);
            memo.Streak = 0;
            memo.Seen = false;
        }
        if (memo.Streak == 0 && !memo.Seen)
        {
            memo.Follower = true;
            memo.Anchor = Flat(at);
            memo.Door = DoorVersion(world);
            memo.Goal = n.Goal;
            memo.Leader = leader;
            memo.LeaderAt = Flat(world.Characters.Previous[leader.Slot].Position);
            if (provisional)
            {
                memo.Seen = true;
                return;
            }
        }

        memo.Streak = Math.Min(memo.Streak + 1, 16);
        float wait = MathF.Min(MaxWait, FirstWait * (1 << (memo.Streak - 1)));
        float own = MathF.Max(0f, n.TaskTime);
        memo.Due = world.Tick + (long)MathF.Ceiling(own / world.TickSeconds);
        memo.NextHeld = memo.Due;
        if (wait <= own) return;

        n.TaskTime = wait;
        Interlocked.Increment(ref s_followerWaits);
        Audit?.Invoke(provisional ? "follower-provisional" : "follower", cold, wait);
    }

    /// <summary>ThinkFollow's prefix: the world whose followers this thread thinks, for <see cref="AskFollowPrefix"/>.</summary>
    static void ThinkFollowPrefix(World __0) => t_follow = __0;

    /// <summary>ThinkFollow's finalizer: no world after it (also when it throws; the exception goes on).</summary>
    static Exception? ThinkFollowFinalizer(Exception? __exception)
    {
        t_follow = null;
        return __exception;
    }

    /// <summary>
    /// AskFollowPath's prefix (the game runs it as before; the wait is the game's own TaskTime gate): a follower in a back-off run whose run is
    /// over (see <see cref="FollowerMoved"/>) gets the game's own wait back, so it asks when the game would have; while the run goes on, an ask
    /// the game would have made is counted as held.
    /// </summary>
    static void AskFollowPrefix(ref CharacterHot __0, CharacterCold __1, MoveFlags __2, Vector2 __4, float __5)
    {
        try
        {
            if (t_follow is not { } world || __1.IsPlayer || !s_memos.TryGetValue(__1, out var memo) || !memo.Follower || memo.Streak == 0) return;
            if (!TuningOf(world).BackOff) return;

            if (FollowerMoved(world, memo, __0.Position, __4, LeaderOf(world, __1)))
            {
                memo.Streak = 0;
                memo.Seen = false;
                memo.Follower = false;
                __0.TaskTime = MathF.Min(__0.TaskTime, MathF.Max(0f, (memo.Due - world.Tick) * world.TickSeconds));
                Interlocked.Increment(ref s_followerResets);
                Audit?.Invoke("follower-end", __1, __0.TaskTime);
                return;
            }
            if (__5 > 14f && (__2 & (MoveFlags.NeedPath | MoveFlags.Pending)) == 0 && __0.TaskTime > 0f && world.Tick >= memo.Due && world.Tick >= memo.NextHeld)
            {
                memo.NextHeld = world.Tick + (long)MathF.Ceiling(FirstWait / world.TickSeconds);
                Interlocked.Increment(ref s_followerHeld);
                Audit?.Invoke("follower-held", __1, __0.TaskTime);
            }
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultBackOff);
        }
    }

    #endregion

    #region Recovery

    /// <summary>
    /// AsksAgainBlocked's prefix: at the block limit, before the game gives the walk up, puts an off-mesh NPC back on the navmesh (the game then
    /// asks again from there) or steps its cursor back (the walk goes on; the game does not ask again).
    /// </summary>
    static bool BlockedPrefix(World __0, ref CharacterHot __1, CharacterCold __2, ref bool __result)
    {
        try
        {
            if (!TuningOf(__0).Recover || __2.IsPlayer || __2.OrderMove) return true;

            bool provisional = __1.PathCursor >= __2.PathExact;
            if (provisional ? __2.ProvisionalBlocked < ProvisionalLimit : __2.BlockedRepaths < BlockedLimit) return true;

            var memo = MemoOf(__2);
            long every = (long)MathF.Ceiling(RecoverEvery / __0.TickSeconds);
            if (memo.LastFix != long.MinValue && __0.Tick - memo.LastFix < every) return true;
            if (NavOf(__0) is not { } nav) return true;

            var at = __1.Position;
            bool offMesh = Near(Layers(nav, at.X, at.Z, at.Y), at.Y, OffMeshHeight) is null;
            if (offMesh && RecoveryPoint(nav, in __1, __2) is { } back)
            {
                __1.Position = back;
                ClearBlocked(__2, provisional);
                memo.LastFix = __0.Tick;
                Interlocked.Increment(ref s_recoveries);
                Audit?.Invoke("recover", __2, Vector3.Distance(at, back));
                return true;
            }
            // 1.3.2: no polygon under the walker but one within 5 (beside the mesh), whether the height test counts it on the mesh (the game's edge
            // tolerance) or off it with no waypoint to go back to.
            if (Beside(nav, __0.Walkability, at) is { } onMesh)
            {
                __1.Position = onMesh;
                ClearBlocked(__2, provisional);
                memo.LastFix = __0.Tick;
                Interlocked.Increment(ref s_beside);
                Audit?.Invoke("beside", __2, Vector3.Distance(at, onMesh));
                return true;
            }
            if (offMesh || s_canCut is not { } canCut) return true;

            var path = __2.Path;
            int c = __1.PathCursor;
            if (c <= 0 || c >= path.Length) return true;

            var walk = __0.Walkability;
            if (CutsInBand(__0, __2, () => canCut(walk, at, path[c], true, 10f) || !canCut(walk, at, path[c - 1], true, 10f))) return true;

            __1.PathCursor = c - 1;
            ClearBlocked(__2, provisional);
            memo.LastFix = __0.Tick;
            Interlocked.Increment(ref s_cursorBacks);
            Audit?.Invoke("cursor", __2, c - 1);
            __result = true;
            return false;
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultRecover);
            return true;
        }
    }

    /// <summary>
    /// Runs the cursor-back's two reachability tests (the game's CanCut) with the wall test the walker's own move uses (1.3.3): inside the floor
    /// band and its seam rule when the band is on for this world, as the game's test outside a move otherwise. The test is the fine one (2.4.1:
    /// quarter-unit samples near the walker), as the game's own for a walker that has been blocked.
    /// </summary>
    static bool CutsInBand(World world, CharacterCold cold, Func<bool> test)
    {
        if (Lab133Off || !TuningOf(world).FloorBand) return test();
        bool floor = t_floor;
        var mover = t_mover;
        t_floor = true;
        t_mover = cold;
        try
        {
            return test();
        }
        finally
        {
            t_floor = floor;
            t_mover = mover;
        }
    }

    static void ClearBlocked(CharacterCold cold, bool provisional)
    {
        if (provisional) cold.ProvisionalBlocked = 0;
        else cold.BlockedRepaths = 0;
    }

    /// <summary>
    /// For a walker the height test counts on the mesh (a layer within 6, the game's 2-unit edge tolerance included) but with no polygon under its
    /// point (1.3.2): the point just inside the nearest polygon within <see cref="BesideReach"/> (and 6 in height), where the walker stands; or null.
    /// </summary>
    static Vector3? Beside(NavmeshWalkability nav, IWalkability walk, Vector3 at)
    {
        var under = t_under ??= [];
        under.Clear();
        nav.World.HeightsAt(at.X, at.Z, under);
        if (Near(under, at.Y, OffMeshHeight) is not null) return null;
        if (!nav.World.TryFindPolygon(at, BesideReach, out _, out var edge, null, OffMeshHeight)) return null;
        var away = new Vector2(edge.X - at.X, edge.Z - at.Z);
        float length = away.Length();
        if (length > BesideReach || MathF.Abs(edge.Y - at.Y) > OffMeshHeight) return null;

        if (length > 1e-4f)
        {
            var inside = new Vector2(edge.X, edge.Z) + away / length * BesideInset;
            if (walk.TryStand(inside.X, inside.Y, edge.Y, out float y) && MathF.Abs(y - edge.Y) <= WaypointHeight) return new Vector3(inside.X, y, inside.Y);
        }
        return walk.TryStand(edge.X, edge.Z, edge.Y, out float y2) && MathF.Abs(y2 - edge.Y) <= WaypointHeight ? new Vector3(edge.X, y2, edge.Z) : null;
    }

    /// <summary>The last waypoint passed (newest first, then the path's start) on the navmesh and within reach, on its navmesh layer; or null.</summary>
    static Vector3? RecoveryPoint(NavmeshWalkability nav, in CharacterHot n, CharacterCold cold)
    {
        var path = cold.Path;
        var at = n.Position;
        for (int k = Math.Min(n.PathCursor, path.Length) - 1; k >= -1; k--)
        {
            var p = k >= 0 ? path[k] : cold.PathStart;
            if (Vector2.DistanceSquared(new Vector2(p.X, p.Z), new Vector2(at.X, at.Z)) > RecoverReach * RecoverReach) break;
            if (Near(Layers(nav, p.X, p.Z, p.Y), p.Y, WaypointHeight) is { } y) return new Vector3(p.X, y, p.Z);
        }
        return null;
    }

    #endregion

    #region Long steps

    /// <summary>Place's prefix: a long NPC step that does not stand at its end stands when every short piece of it does.</summary>
    static void PlacePrefix(World __0, ref CharacterHot __2, CharacterCold __4, float __6, ref float __7, float __8, ref bool __9)
    {
        try
        {
            if (__9 || !TuningOf(__0).LongSteps || __4.IsPlayer) return;

            var from = __2.Position;
            float dx = __6 - from.X, dz = __8 - from.Z;
            float length2 = dx * dx + dz * dz;
            if (length2 <= LongStep * LongStep) return;

            int pieces = (int)MathF.Ceiling(MathF.Sqrt(length2) / Piece);
            float y = from.Y;
            var walk = __0.Walkability;
            for (int k = 1; k <= pieces; k++)
            {
                float f = (float)k / pieces;
                if (!walk.TryStand(from.X + dx * f, from.Z + dz * f, y, out y)) return;
            }

            __7 = y;
            __9 = true;
            Interlocked.Increment(ref s_longSteps);
            Audit?.Invoke("longstep", __4, MathF.Sqrt(length2));
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultLongSteps);
        }
    }

    #endregion

    #region Floor band

    /// <summary>MoveCharacter's prefix: whether this thread's walls are an NPC's under the floor band, for the move about to run.</summary>
    static void MovePrefix(World __0, CharacterCold __5)
    {
        t_floor = !__5.IsPlayer && TuningOf(__0).FloorBand;
        t_mover = t_floor ? __5 : null;
    }

    /// <summary>MoveCharacter's postfix: the move is over.</summary>
    static void MovePostfix()
    {
        t_floor = false;
        t_mover = null;
    }

    [ThreadStatic] static CharacterCold? t_mover;
    [ThreadStatic] static float t_own;
    [ThreadStatic] static float[]? t_others;
    [ThreadStatic] static int t_otherCount;

    /// <summary>
    /// Slide's prefix: inside an NPC's move with the floor band on, the navmesh floors at the walker's point, as heights from its feet: its own
    /// (the one nearest its feet) and the others within 32 of it (floors closer than 1.5 to its own count as its own).
    /// </summary>
    static void SlidePrefix(NavmeshWalkability __instance, Vector3 __0)
    {
        t_otherCount = 0;
        if (!t_floor) return;
        try
        {
            var layers = Layers(__instance, __0.X, __0.Z, __0.Y);
            if (layers.Count < 2) return;

            float own = layers[0];
            foreach (float h in layers)
                if (MathF.Abs(h - __0.Y) < MathF.Abs(own - __0.Y)) own = h;
            var others = t_others ??= new float[8];
            int n = 0;
            foreach (float h in layers)
            {
                float gap = MathF.Abs(h - own);
                if (gap < MinBand || gap >= 2 * GameBand || n == others.Length) continue;
                others[n++] = h - __0.Y;
            }
            t_own = own - __0.Y;
            t_otherCount = n;
            if (n > 0) Interlocked.Increment(ref s_floorBands);
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultFloorBand);
        }
    }

    /// <summary>Slide's postfix: back to the game's test.</summary>
    static void SlidePostfix() => t_otherCount = 0;

    /// <summary>
    /// The height test AddWalls makes of a wall (the game: |dy| against 16, dy the wall's height from the walker's feet): with the floor band on,
    /// a wall whose height is nearer another floor at the walker's point than its own is out of reach (it belongs to that floor); else |dy| as the
    /// game.
    /// </summary>
    public static float HeightGap(float dy)
    {
        float gap = MathF.Abs(dy);
        int n = t_otherCount;
        if (n == 0) return gap;

        float own = MathF.Abs(dy - t_own);
        var others = t_others!;
        for (int k = 0; k < n; k++)
        {
            if (MathF.Abs(dy - others[k]) >= own) continue;
            if (gap <= GameBand) Audit?.Invoke("drop", t_mover, dy);
            return float.MaxValue;
        }
        return gap;
    }

    /// <summary>The lab's view of every fix as it acts: the fix ("backoff", "held", "recover", "cursor", "longstep", "drop"), the character, a value.
    /// Null in the game.</summary>
    public static Action<string, CharacterCold?, float>? Audit { get; set; }

    /// <summary>Runs <paramref name="run"/> with the floor band off on this thread (the lab's unfixed wall test for the same move).</summary>
    public static T WithoutFloorBand<T>(Func<T> run)
    {
        int n = t_otherCount;
        bool floor = t_floor;
        t_otherCount = 0;
        t_floor = false;
        try
        {
            return run();
        }
        finally
        {
            t_otherCount = n;
            t_floor = floor;
        }
    }

    #region Seam rule (1.3.3)

    /// <summary>How far across a wall the seam rule looks for floor that continues.</summary>
    public const float SeamAcross = 0.25f;

    /// <summary>How near (in height) that floor must be to the wall polygon's own surface there.</summary>
    public const float SeamBand = 1.5f;

    /// <summary>
    /// Lab only: leaves out both 1.3.3 changes (the seam rule and the cursor-back's test in the band), so a lab build can prove that the fixes on
    /// without them equal 1.3.2. Never set in the game.
    /// </summary>
    internal static bool Lab133Off;

    static Func<ZoneNavMesh, int, NavDoors, bool>? s_closedDoor;
    static Func<object, int, Vector2>? s_wallA, s_wallB, s_wallIn;
    [ThreadStatic] static List<int>? t_seamPolys;

    /// <summary>Getters for the game's private Wall record (A, B, Inward) read from its List&lt;Wall&gt; without boxing.</summary>
    static bool SeamAccessors(MethodInfo addWalls)
    {
        var listType = addWalls.GetParameters()[^1].ParameterType;
        if (!listType.IsGenericType || listType.GetGenericTypeDefinition() != typeof(List<>)) return false;
        var wall = listType.GetGenericArguments()[0];
        Func<object, int, Vector2>? Getter(string name)
        {
            var prop = wall.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop?.PropertyType != typeof(Vector2)) return null;
            var list = System.Linq.Expressions.Expression.Parameter(typeof(object));
            var index = System.Linq.Expressions.Expression.Parameter(typeof(int));
            var item = System.Linq.Expressions.Expression.Property(System.Linq.Expressions.Expression.Convert(list, listType), "Item", index);
            return System.Linq.Expressions.Expression.Lambda<Func<object, int, Vector2>>(System.Linq.Expressions.Expression.Property(item, prop), list, index).Compile();
        }
        s_wallA = Getter("A");
        s_wallB = Getter("B");
        s_wallIn = Getter("Inward");
        return s_wallA is not null && s_wallB is not null && s_wallIn is not null;
    }

    /// <summary>AddWalls' prefix: how many walls the list held before this polygon's (only inside an NPC's own move with the band on).</summary>
    static void AddWallsPrefix(object walls, out int __state) => __state = t_floor && !Lab133Off ? ((IList)walls).Count : -1;

    /// <summary>
    /// AddWalls' postfix, the seam rule: inside an NPC's own move with the floor band on, of the walls this polygon just added, one is left out
    /// when, <see cref="SeamAcross"/> across the edge at its point nearest the walker, another kept polygon of the same zone mesh (not behind a
    /// closed door) continues within <see cref="SeamBand"/> of the wall polygon's own surface there (both read with ZoneNavMesh.HeightAt, which
    /// uses a polygon's height grid). The floor goes on across such an edge: an unjoined seam, not a wall.
    /// </summary>
    static void AddWallsPostfix(NavWorld w, int slot, int p, Vector3 from, NavDoors doors, object walls, int __state)
    {
        if (__state < 0) return;
        try
        {
            var list = (IList)walls;
            if (list.Count == __state) return;
            var m = w.Mesh(slot);
            var polys = t_seamPolys ??= [];
            var f = new Vector2(from.X, from.Z);
            for (int i = list.Count - 1; i >= __state; i--)
            {
                var a = s_wallA!(walls, i);
                var ab = s_wallB!(walls, i) - a;
                float len2 = ab.LengthSquared();
                if (len2 < 1e-8f) continue;
                var inward = s_wallIn!(walls, i);
                var c = a + ab * Math.Clamp(Vector2.Dot(f - a, ab) / len2, 0f, 1f);
                var inside = c + inward * 0.05f;
                var across = c - inward * SeamAcross;
                float own = m.HeightAt(p, inside.X, inside.Y);
                polys.Clear();
                m.PolygonsAt(across.X, across.Y, polys);
                foreach (int q in polys)
                {
                    if (q == p || !m.Kept[q] || s_closedDoor!(m, q, doors)) continue;
                    if (MathF.Abs(m.HeightAt(q, across.X, across.Y) - own) > SeamBand) continue;
                    list.RemoveAt(i);
                    Interlocked.Increment(ref s_seams);
                    Audit?.Invoke("seam", t_mover, own - from.Y);
                    break;
                }
            }
        }
        catch (Exception e)
        {
            Fault(e, ref s_faultFloorBand);
        }
    }

    #endregion

    /// <summary>Whether the floor band acts in the Slide running on this thread (the lab).</summary>
    public static bool FloorBandActive => t_otherCount > 0;

    /// <summary>AddWalls' transpiler: the MathF.Abs before the 16 band becomes <see cref="HeightGap"/>.</summary>
    static IEnumerable<CodeInstruction> AddWallsTranspiler(IEnumerable<CodeInstruction> code)
    {
        var list = code.ToList();
        var gap = typeof(Walkers).GetMethod(nameof(HeightGap))!;
        for (int i = 1; i < list.Count; i++)
            if (list[i].opcode == OpCodes.Ldc_R4 && list[i].operand is float f && f == GameBand && IsAbs(list[i - 1]))
                list[i - 1] = new CodeInstruction(OpCodes.Call, gap).WithLabels(list[i - 1].labels).WithBlocks(list[i - 1].blocks);
        return list;
    }

    static bool IsAbs(CodeInstruction i) =>
        i.opcode == OpCodes.Call && i.operand is MethodInfo { Name: "Abs" } m && m.DeclaringType == typeof(MathF) && m.ReturnType == typeof(float);

    /// <summary>Whether AddWalls makes its height test as one MathF.Abs against one 16 (the transpiler's site).</summary>
    static bool BandSite(MethodInfo addWalls)
    {
        var il = PatchProcessor.GetOriginalInstructions(addWalls);
        int sites = 0, sixteens = 0;
        for (int i = 0; i < il.Count; i++)
        {
            if (il[i].opcode != OpCodes.Ldc_R4 || il[i].operand is not float f || f != GameBand) continue;
            sixteens++;
            if (i > 0 && IsAbs(il[i - 1])) sites++;
        }
        return sites == 1 && sixteens == 1;
    }

    #endregion
}
