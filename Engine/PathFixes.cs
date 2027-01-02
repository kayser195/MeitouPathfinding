using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>The path fixes of 3.0.0, each behind its own switch.</summary>
[Flags]
public enum PathFix
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Far routes know the player's walkable buildings over water (piers, bridges) while they are not loaded.</summary>
    Piers = 1,

    /// <summary>A walker keeps to the floor its path is on: not put on the one above or below, not led off a ledge, not held by another floor's walls.</summary>
    Floors = 2,

    /// <summary>A long route that comes back to where it already was leaves the loop out.</summary>
    Loops = 4,

    /// <summary>A walker rubbing along a wall goes back to the corner it cut, or steps over onto the start of its path.</summary>
    Corners = 8,

    /// <summary>A walker held on ground too steep for the navmesh follows the ground to firm ground.</summary>
    Slopes = 16,

    /// <summary>A follower far behind asks for a new path less often.</summary>
    Followers = 32,

    /// <summary>Small kinks of a path are walked straight.</summary>
    Straight = 64,

    /// <summary>The player's characters slow down while one that follows them falls behind.</summary>
    Wait = 128,

    /// <summary>An NPC that stands off the walkable ground and cannot walk on is put back on it.</summary>
    Recover = 256,

    /// <summary>A path's corners keep farther from walls and drops where there is room, as on stairs.</summary>
    Room = 512,

    /// <summary>A leader on its way is not pushed about by its own squad, which makes way.</summary>
    Lead = 1024,

    /// <summary>A walker that walks on the spot for seconds follows its path's own line for a moment, past what holds it.</summary>
    Free = 2048,

    /// <summary>A large animal's search for a short hop ends after far fewer polygons than the game's limit.</summary>
    Hops = 4096,

    /// <summary>Every fix.</summary>
    All = 8191,
}

/// <summary>
/// The path fixes (3.0.0): Harmony patches on MeitouClient's movement code and its route search, for every walker, the player's included, each
/// behind its own switch in the world's tuning (sent by the host, so every machine that runs the world uses the same). With a switch off its
/// hooks return at once and change nothing. What a fix remembers is kept per character, enters the state hash while it is on and is not saved.
/// A fix that fails <see cref="FaultLimit"/> times turns off for the session, alone.
/// </summary>
public static partial class PathFixes
{
    #region State

    /// <summary>Faults in one fix's code after which it turns off for the session.</summary>
    public const int FaultLimit = 3;

    /// <summary>The fixes one by one, in the order of their counters.</summary>
    public static readonly PathFix[] Each = [PathFix.Piers, PathFix.Floors, PathFix.Loops, PathFix.Corners, PathFix.Slopes, PathFix.Followers, PathFix.Straight, PathFix.Wait, PathFix.Recover, PathFix.Room, PathFix.Lead, PathFix.Free, PathFix.Hops];

    /// <summary>One world's switches, and what its walkers' waiting looked up this tick.</summary>
    sealed class WorldState
    {
        public volatile PathFix On;
        public readonly object Gate = new();
        public volatile Behind? Behind;
    }

    /// <summary>What the fixes remember of one walker on its present path.</summary>
    sealed class Memo
    {
        /// <summary>The path the rest is about.</summary>
        public Vector3[]? Path;

        /// <summary>Where the walker stood when it took the path up: the start of the leg to its first point.</summary>
        public Vector3 Began;

        /// <summary>Times it was sent back along this path to its own floor.</summary>
        public int Backs;

        /// <summary>Steps in a row that got nowhere at a wall.</summary>
        public int Rubs;

        /// <summary>It goes back a corner at the end of this step.</summary>
        public bool Back;

        /// <summary>The corner it went back to and must touch (-1: none), how near it came, and steps without coming nearer.</summary>
        public int Corner = -1, Tries, Waited;

        /// <inheritdoc cref="Corner"/>
        public float Nearest;

        /// <summary>How far it stepped over onto paths' starts since <see cref="OverFrom"/>, kept from path to path.</summary>
        public float Over;

        /// <inheritdoc cref="Over"/>
        public Vector3 OverFrom;

        /// <summary>The firm ground last looked for from a slope, and when.</summary>
        public Vector3? Firm;

        /// <inheritdoc cref="Firm"/>
        public long FirmAt = long.MinValue;

        /// <summary>When it was last put back on the walkable ground, kept from path to path.</summary>
        public long RecoveredAt = long.MinValue;

        /// <summary>The goal a walk is watched for, where it was and how much of its way was left when it last got on, and its steps since; kept from path to path.</summary>
        public Vector2 WatchGoal;

        /// <inheritdoc cref="WatchGoal"/>
        public Vector3 WatchAt;

        /// <inheritdoc cref="WatchGoal"/>
        public float WatchLeft = -1;

        /// <inheritdoc cref="WatchGoal"/>
        public int WatchTicks, Frees;

        /// <summary>When it is looked at next, and until when it follows its path's line.</summary>
        public long LookAt, FreeUntil;

        /// <summary>Where it was given its first path with a rough part in one area, how many since, when, and the last.</summary>
        public Vector2 PocketAt;

        /// <inheritdoc cref="PocketAt"/>
        public int Pockets, PocketFails;

        /// <summary>The next path counts from this tick on.</summary>
        public long PocketNext;

        /// <inheritdoc cref="PocketAt"/>
        public long PocketSince;

        /// <inheritdoc cref="PocketAt"/>
        public Vector3[]? PocketPath;

        /// <summary>The walkable ground it crosses a gap to, or null; for which goal, and until when.</summary>
        public Vector3? Out;

        /// <summary>All the points it walks to on its way out, and which one <see cref="Out"/> is.</summary>
        public Vector3[] OutWay = [];

        /// <inheritdoc cref="OutWay"/>
        public int OutAt;

        /// <inheritdoc cref="Out"/>
        public Vector2 OutGoal;

        /// <inheritdoc cref="Out"/>
        public long OutUntil;

        /// <summary>When, from where and to where it was sent across last, for its followers.</summary>
        public long SentAt;

        /// <inheritdoc cref="SentAt"/>
        public Vector3 SentFrom;

        /// <inheritdoc cref="SentAt"/>
        public Vector3 SentTo;

        /// <summary>It goes along with its leader, and for which time it was sent.</summary>
        public bool Along;

        /// <inheritdoc cref="Along"/>
        public long AlongAt;
    }

    /// <summary>By world, and by its walkability (the hooks without a world).</summary>
    static readonly ConditionalWeakTable<object, WorldState> s_states = new();
    static readonly ConditionalWeakTable<CharacterCold, Memo> s_memos = new();

    /// <summary>The world set last, by each of the objects a hook may know it by: what nearly every call asks for.</summary>
    sealed record Last(object World, object Walk, object? Nav, WorldState State);

    static Last? s_last;
    static readonly long[] s_acted = new long[Each.Length], s_faults = new long[Each.Length];
    static bool s_installed;
    static Action<string> s_log = Console.WriteLine;
    static PathFix s_available;

    /// <summary>The fixes that could be installed and did not keep failing.</summary>
    public static PathFix Available => s_available;

    /// <summary>What kept a fix from being installed, for the log; null when nothing did.</summary>
    public static string? Missing { get; private set; }

    /// <summary>The switches the running world applied last, null before the host's first command.</summary>
    public static PathFix? Applied { get; private set; }

    static int Index(PathFix fix) => BitOperations.TrailingZeroCount((int)fix);

    /// <summary>How often <paramref name="fix"/> acted since the game started.</summary>
    public static long Acted(PathFix fix) => Interlocked.Read(ref s_acted[Index(fix)]);

    /// <summary>The faults caught in <paramref name="fix"/>'s code.</summary>
    public static long Faults(PathFix fix) => Interlocked.Read(ref s_faults[Index(fix)]);

    /// <summary>The counters under stable names, for telemetry to read by reflection: <c>installed.piers</c>, <c>world.piers</c> (1 or 0),
    /// <c>piers.acted</c>, <c>piers.faults</c>, and the same for every other fix.</summary>
    public static IReadOnlyDictionary<string, long> Snapshot()
    {
        var all = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var fix in Each)
        {
            string name = fix.ToString().ToLowerInvariant();
            all["installed." + name] = (s_available & fix) != 0 ? 1 : 0;
            all["world." + name] = ((Applied ?? PathFix.None) & fix) != 0 ? 1 : 0;
            all[name + ".acted"] = Acted(fix);
            all[name + ".faults"] = Faults(fix);
        }
        return all;
    }

    static WorldState? StateOf(object key)
    {
        if (s_last is { } last && (ReferenceEquals(last.World, key) || ReferenceEquals(last.Walk, key) || ReferenceEquals(last.Nav, key))) return last.State;
        return s_states.TryGetValue(key, out var state) ? state : null;
    }

    static PathFix OnIn(object key) => (StateOf(key)?.On ?? PathFix.None) & s_available;

    /// <summary>The fixes in force in <paramref name="world"/>.</summary>
    public static PathFix TuningOf(World world) => OnIn(world);

    /// <summary>Sets <paramref name="world"/>'s switches (the mod's system, from the host's command). Serial phases only.</summary>
    /// <param name="world">The world.</param>
    /// <param name="fixes">The fixes to switch on; null: the world is new and waits for the host's command.</param>
    public static void SetTuning(World world, PathFix? fixes)
    {
        var state = s_states.GetValue(world, _ => new WorldState());
        state.On = fixes ?? PathFix.None;
        s_states.AddOrUpdate(world.Walkability, state);
        var nav = s_navOf?.Invoke(world.Walkability);
        if (nav is not null) s_states.AddOrUpdate(nav, state);
        s_last = new Last(world, world.Walkability, nav, state);
        Applied = fixes is null ? null : state.On & s_available;
    }

    /// <summary>
    /// Adds the switches and what the fixes remember to the state hash, in slot order; nothing while every fix is off.
    /// </summary>
    public static void Hash(World world, ref StateHasher hasher)
    {
        var on = TuningOf(world);
        if (on == PathFix.None) return;

        hasher.Add((int)on);
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } cold || !s_memos.TryGetValue(cold, out var m)) continue;

            hasher.Add(slot);
            hasher.Add(ReferenceEquals(m.Path, cold.Path));
            hasher.Add(m.Began);
            hasher.Add(m.Backs);
            hasher.Add(m.Rubs);
            hasher.Add(m.Corner);
            hasher.Add(m.Tries);
            hasher.Add(m.Waited);
            hasher.Add(m.Nearest);
            hasher.Add(m.Over);
            hasher.Add(m.OverFrom);
            hasher.Add(m.Firm ?? Vector3.Zero);
            hasher.Add(m.FirmAt);
            hasher.Add(m.RecoveredAt);
            hasher.Add(m.WatchGoal);
            hasher.Add(m.WatchAt);
            hasher.Add(m.WatchLeft);
            hasher.Add(m.WatchTicks);
            hasher.Add(m.Frees);
            hasher.Add(m.LookAt);
            hasher.Add(m.FreeUntil);
            hasher.Add(m.PocketAt);
            hasher.Add(m.Pockets);
            hasher.Add(m.PocketFails);
            hasher.Add(m.PocketNext);
            hasher.Add(m.PocketSince);
            hasher.Add(m.Out is null ? 0 : 1);
            hasher.Add(m.Out ?? default);
            foreach (var point in m.OutWay) hasher.Add(point);
            hasher.Add(m.OutAt);
            hasher.Add(m.OutGoal);
            hasher.Add(m.OutUntil);
            hasher.Add(m.SentAt);
            hasher.Add(m.SentFrom);
            hasher.Add(m.SentTo);
            hasher.Add(m.Along ? 1 : 0);
            hasher.Add(m.AlongAt);
        }
    }

    /// <summary>The memo of a walker, started again when it took up another path.</summary>
    static Memo MemoOf(CharacterCold cold, Vector3 at)
    {
        var m = s_memos.GetValue(cold, _ => new Memo());
        if (ReferenceEquals(m.Path, cold.Path)) return m;

        (m.Path, m.Began, m.Backs, m.Rubs, m.Back, m.Corner, m.Tries) = (cold.Path, at, 0, 0, false, -1, 0);
        return m;
    }

    static void Act(PathFix fix) => Interlocked.Increment(ref s_acted[Index(fix)]);

    static void Fault(PathFix fix, Exception e)
    {
        long n = Interlocked.Increment(ref s_faults[Index(fix)]);
        if (n <= FaultLimit) s_log($"path fixes: fault in {Name(fix)}: {e}");
        if (n != FaultLimit) return;

        Interlocked.And(ref s_available, ~fix);
        s_log($"path fixes: {Name(fix)} turned off for the session after {FaultLimit} faults, the others run on.");
    }

    /// <summary>Tests: a fault in a fix's code; and every fault forgotten.</summary>
    internal static void FaultForTests(PathFix fix, Exception e) => Fault(fix, e);

    internal static void RestoreForTests(PathFix available)
    {
        Array.Clear(s_faults);
        s_available = available;
    }

    /// <summary>A fix in words, for the log and the notices.</summary>
    public static string Name(PathFix fix) => fix switch
    {
        PathFix.Piers => "piers on far routes",
        PathFix.Floors => "the path's own floor",
        PathFix.Loops => "no loops",
        PathFix.Corners => "free at walls",
        PathFix.Slopes => "down from steep ground",
        PathFix.Followers => "fewer follower asks",
        PathFix.Straight => "straighter paths",
        PathFix.Wait => "wait for followers",
        PathFix.Recover => "back on walkable ground",
        PathFix.Room => "room at edges",
        PathFix.Lead => "leaders get through",
        PathFix.Free => "on from the spot",
        PathFix.Hops => "shorter searches",
        _ => "?",
    };

    /// <summary><paramref name="fixes"/> in words.</summary>
    public static string Describe(PathFix fixes) =>
        fixes == PathFix.None ? "path fixes off" : "path fixes: " + string.Join(", ", Each.Where(f => (fixes & f) != 0).Select(Name));

    #endregion

    #region Install

    const string Movement = "Meitou.Simulation.Movement.MovementSystem";
    static Func<IWalkability, NavmeshWalkability?>? s_navOf;
    static Func<PathResult, int[]?>? s_stops;

    /// <summary>The fingerprint of every method the fixes patch ("missing" for one not found), by "Type.Name".</summary>
    public static IReadOnlyDictionary<string, string> LookedUp { get; private set; } = new Dictionary<string, string>();

    /// <summary>
    /// Finds the fixes' targets on the running MeitouClient and patches them, each fix on its own: one whose targets are gone or changed their
    /// parameters, or that uses something the game no longer has, is left out and logged. Once per process, before a world is made: a method
    /// patched before its callers are compiled is not inlined into them, so the small ones among the targets are hooked too.
    /// </summary>
    public static PathFix Install(Harmony harmony, Action<string> log)
    {
        if (s_installed) return Available;
        s_installed = true;
        s_log = log;
        var missing = new List<string>();
        var looked = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var asm = typeof(MovementSystem).Assembly;
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        // The method of this name with exactly these parameter types, by their names ("&": by reference).
        MethodInfo Find(Type? type, string name, string parameters)
        {
            string key = $"{type?.Name ?? "?"}.{name}";
            var found = type?.GetMethods(any).Where(m => m.Name == name).ToList() ?? [];
            var fit = found.FirstOrDefault(m => string.Join(" ", m.GetParameters().Select(p => p.ParameterType.Name)) == parameters);
            looked[key] = fit is null ? "missing" : Gate.Fingerprint(fit);
            return fit ?? throw new MissingMethodException(found.Count == 0 ? $"{key} not found" : $"{key} has other parameters");
        }
        MethodInfo Move(string name, string parameters) => Find(asm.GetType(Movement), name, parameters);

        HarmonyMethod Own(string name) => new(typeof(PathFixes).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!);

        bool Try(string what, string[] hooks, Action patch)
        {
            try
            {
                if (Gate.MissingFrom(typeof(PathFixes), hooks) is { } gone) missing.Add($"{what}: {gone}");
                else
                {
                    patch();
                    return true;
                }
            }
            catch (MissingMethodException e)
            {
                missing.Add($"{what}: {e.Message}");
            }
            catch (Exception e)
            {
                missing.Add($"{what}: patching failed: {e.GetType().Name} {e.Message}");
                log($"path fixes: patching for {what} failed: {e}");
            }
            return false;
        }

        var fixes = PathFix.None;
        var navOf = typeof(NavmeshWalkability).GetMethod("Of", any, [typeof(IWalkability)]);
        if (navOf?.ReturnType == typeof(NavmeshWalkability)) s_navOf = navOf.CreateDelegate<Func<IWalkability, NavmeshWalkability?>>();
        else missing.Add("NavmeshWalkability.Of not found");
        var stops = typeof(PathResult).GetProperty("RoadStopCursors", any)?.GetGetMethod(true);
        if (stops?.ReturnType == typeof(int[]) && !typeof(PathResult).IsValueType) s_stops = stops.CreateDelegate<Func<PathResult, int[]?>>();
        else missing.Add("PathResult.RoadStopCursors not found");

        // The step: kept to its floor after it was made, sent back a corner, or walked along the ground.
        const string wall = "IWalkability Vector3 CharacterHot& CharacterCold StepState& Vector2& Single";
        if (Try("steps", [nameof(PlacePostfix), nameof(WallPostfix)], () =>
            {
                harmony.Patch(Move("Place", "World Int32 CharacterHot& CharacterHot& CharacterCold StepState& Single Single Single Boolean"),
                    postfix: Own(nameof(PlacePostfix)));
                harmony.Patch(Move("OffTheWall", wall), postfix: Own(nameof(WallPostfix)));
            }))
        {
            fixes |= PathFix.Floors;
            const string hold = "World Int32 CharacterHot& CharacterCold StepState& Single Single";
            if (Try(Name(PathFix.Corners), [nameof(HoldPostfix), nameof(CornerPostfix)], () =>
                {
                    harmony.Patch(Move("CornerPassed", "IWalkability CharacterHot& CharacterHot& CharacterCold Vector2 Single Boolean Boolean Single Single Single"),
                        postfix: Own(nameof(CornerPostfix)));
                    harmony.Patch(Move("Hold", hold), postfix: Own(nameof(HoldPostfix)));
                })) fixes |= PathFix.Corners;
            if (Try(Name(PathFix.Slopes), [nameof(HoldPrefix)], () => harmony.Patch(Move("Hold", hold), prefix: Own(nameof(HoldPrefix))))) fixes |= PathFix.Slopes;
        }

        if (Try(Name(PathFix.Followers), [nameof(AskFollowPrefix), nameof(ThinkFollowPrefix)], () =>
            {
                // AskFollowPath first: ThinkFollow's replacement, compiled when it is patched, would otherwise take its IL in without the prefix.
                harmony.Patch(Move("AskFollowPath", "CharacterHot& CharacterCold MoveFlags Boolean Vector2 Single Single"), prefix: Own(nameof(AskFollowPrefix)));
                var think = asm.GetType(Movement)?.GetMethods(any).Where(m => m.Name == "ThinkFollow" && m.GetParameters() is [{ } first, ..] && first.ParameterType == typeof(World)).ToList();
                if (think is not [var only]) throw new MissingMethodException("MovementSystem.ThinkFollow not found");
                looked["MovementSystem.ThinkFollow"] = Gate.Fingerprint(only);
                harmony.Patch(only, prefix: Own(nameof(ThinkFollowPrefix)));
            })) fixes |= PathFix.Followers;

        if (Try(Name(PathFix.Wait), [nameof(SpeedPostfix)], () =>
                harmony.Patch(Move("PathSpeed", "World Int32 CharacterHot& CharacterHot& CharacterCold"), postfix: Own(nameof(SpeedPostfix)))))
            fixes |= PathFix.Wait;

        if (s_navOf is not null && Try(Name(PathFix.Recover), [nameof(BlockedPrefix)], () =>
                harmony.Patch(Move("AsksAgainBlocked", "World CharacterHot& CharacterCold"), prefix: Own(nameof(BlockedPrefix)))))
            fixes |= PathFix.Recover;

        // The routes: a search knows its navmesh, not its world.
        if (s_navOf is not null && s_stops is not null)
        {
            if (Try(Name(PathFix.Loops), [nameof(RoadPostfix)], () =>
                    harmony.Patch(Find(typeof(NavmeshWalkability), "WalkRoadWaypoints",
                        "NavWorld& Vector3 Vector3 RoadWaypoint[] Int32 NavAgent Boolean Boolean Int32 RoadExitProof"), postfix: Own(nameof(RoadPostfix)))))
                fixes |= PathFix.Loops;
            if (Try(Name(PathFix.Straight), [nameof(FindPathPostfix)], () =>
                    harmony.Patch(Find(typeof(NavmeshWalkability), "FindPath", "Vector3 Vector3 NavAgent List`1"), postfix: Own(nameof(FindPathPostfix)))))
                fixes |= PathFix.Straight;
        }
        if (Try(Name(PathFix.Lead), [nameof(StepBodyPrefix), nameof(StepBodyPostfix), nameof(StepBodyFinalizer), nameof(NotePushPrefix), nameof(InTheWayPrefix)], () =>
            {
                var note = Move("NotePushOut", "Int32 CharacterCold Vector2 Single SeparationState&");
                var way = Move("InTheWay", "CharacterHot& CharacterCold Boolean");
                var step = Move("StepBody", "World Int32 CharacterHot& CharacterHot& CharacterCold StepState&");
                harmony.Patch(way, prefix: Own(nameof(InTheWayPrefix)));
                harmony.Patch(note, prefix: Own(nameof(NotePushPrefix)));
                harmony.Patch(step, prefix: Own(nameof(StepBodyPrefix)), postfix: Own(nameof(StepBodyPostfix)), finalizer: Own(nameof(StepBodyFinalizer)));
            })) fixes |= PathFix.Lead | ((fixes & PathFix.Floors) != 0 ? PathFix.Free : 0);
        if (Try(Name(PathFix.Hops), [nameof(SearchPrefix), nameof(SearchPostfix), nameof(SearchTranspiler), nameof(SearchLimit), nameof(PastLimit), nameof(DeadPrefix), nameof(DeadPostfix)], () =>
            {
                var rough = Find(typeof(NavmeshWalkability), "Rough", "Vector3 Vector3 NavAgent Func`2");
                if (rough.ReturnType != typeof(List<Vector3>)) throw new MissingMethodException("NavmeshWalkability.Rough returns something else");
                var searches = typeof(NavQuery).GetMethods(any).Where(m => m.Name == "RunSearch").ToList();
                if (searches is not [var only]) throw new MissingMethodException("NavQuery.RunSearch not found");
                looked["NavQuery.RunSearch"] = Gate.Fingerprint(only);
                var p = only.GetParameters();
                if (only.ReturnType != typeof(int) || p.Length < 8 || p[1].ParameterType != typeof(Vector3) || p[3].ParameterType != typeof(Vector3)
                    || p[4].ParameterType != typeof(NavAgent) || p[6].ParameterType != typeof(long)) throw new MissingMethodException("NavQuery.RunSearch takes other parameters");
                int reads = PatchProcessor.GetOriginalInstructions(only).Count(IsLimit);
                if (reads < 6) throw new MissingMethodException($"NavQuery.RunSearch reads its limit {reads} times, fewer than 6");
                harmony.Patch(only, prefix: Own(nameof(SearchPrefix)), postfix: Own(nameof(SearchPostfix)), transpiler: Own(nameof(SearchTranspiler)));
                harmony.Patch(rough, prefix: Own(nameof(DeadPrefix)), postfix: new HarmonyMethod(Own(nameof(DeadPostfix)).method, Priority.First));
            })) fixes |= PathFix.Hops;
        if (Try(Name(PathFix.Room), [nameof(PortalsTranspiler), nameof(RoomOf)], () =>
            {
                var portals = typeof(NavQuery).GetMethods(any).Where(m => m.Name == "Portals" && m.GetParameters().Any(p => p.ParameterType == typeof(NavAgent))).ToList();
                if (portals is not [var only]) throw new MissingMethodException("NavQuery.Portals not found");
                looked["NavQuery.Portals"] = Gate.Fingerprint(only);
                int reads = PatchProcessor.GetOriginalInstructions(only).Count(ReadsRadius);
                if (reads != 1) throw new MissingMethodException($"NavQuery.Portals reads the walker's radius {reads} times, not once");
                harmony.Patch(only, transpiler: Own(nameof(PortalsTranspiler)));
            })) fixes |= PathFix.Room;
        if (s_navOf is not null && Try(Name(PathFix.Piers), [nameof(RoughPostfix), nameof(ObstaclesPostfix), nameof(PlayerRoutePrefix)], () =>
            {
                s_rough = Find(typeof(NavmeshWalkability), "Rough", "Vector3 Vector3 NavAgent Func`2").CreateDelegate<RoughRoute>();
                s_footprints = typeof(NavSystem).GetField("_footprints", any) is { } f && f.FieldType == typeof(Lazy<BuildingFootprints>) ? f
                    : throw new MissingMethodException("NavSystem._footprints not found");
                s_database = typeof(BuildingFootprints).GetField("_db", any) is { } d && d.FieldType == typeof(Meitou.Data.GameDatabase) ? d
                    : throw new MissingMethodException("BuildingFootprints._db not found");
                harmony.Patch(Find(typeof(NavSystem), "UpdatePlayerRoute", ""), prefix: Own(nameof(PlayerRoutePrefix)));
                harmony.Patch(Find(typeof(BuildingFootprints), "Obstacles", "IEnumerable`1 WorldLevelData Func`3"), postfix: Own(nameof(ObstaclesPostfix)));
                harmony.Patch(Find(typeof(NavmeshWalkability), "Rough", "Vector3 Vector3 NavAgent Func`2"), postfix: Own(nameof(RoughPostfix)));
            })) fixes |= PathFix.Piers;

        s_available = fixes;
        LookedUp = looked;
        Missing = missing.Count == 0 ? null : string.Join("; ", missing);
        var changed = looked.Where(p => KnownPrints.PathFixes.GetValueOrDefault(p.Key) != p.Value).Select(p => p.Key).ToList();
        log($"path fixes installed: {Describe(fixes).Replace("path fixes: ", "")}{(Missing is null ? "" : " (left out: " + Missing + ")")}; "
            + (changed.Count == 0 ? $"their {looked.Count} methods are as on MeitouClient {KnownPrints.Version}."
                : $"{changed.Count} of their {looked.Count} methods changed since MeitouClient {KnownPrints.Version} ({string.Join(", ", changed)})."));
        return fixes;
    }

    #endregion
}
