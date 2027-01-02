using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;
using Meitou.Simulation.Population;

namespace MeitouPathfinding.Engine;

/// <summary>The hazard layer's state after install.</summary>
public enum LayerState
{
    /// <summary>Not installed.</summary>
    Off,
    /// <summary>Installed and running.</summary>
    Active,
    /// <summary>Left out at start: something it hooks into is gone or no longer fits, or a patch failed.</summary>
    Refused,
    /// <summary>Turned off while running, after repeated faults.</summary>
    Faulted,
}

/// <summary>
/// The hazard layer's settings (2.1.0; the host's, sent as the <c>hazard-tuning</c> command). <see cref="Town"/> multiplies the cost inside a
/// hostile town site, <see cref="Acid"/> the cost of deep water in an acidic-water region (on top of the walker's own water cost); <see cref="Cap"/>
/// caps the polygon's whole cost factor (0: no cap), never below the walker's own factor. <see cref="Margin"/>: the pre-test's widening of the
/// start-to-goal segment. <see cref="PlayerOutposts"/>: player factions' towns (placed and built) count as hostile sites too. Fixed, not settings:
/// the pre-test, the fallback, the hostile rule (either side's relation at or below -30), the counted site types and the exempt start and goal
/// sites.
/// </summary>
public sealed record HazardSettings(bool On = true, bool Towns = true, bool AcidWater = true, float Town = 3, float Acid = 3, float Cap = 25,
    float Margin = 1000, bool PlayerOutposts = false)
{
    /// <summary>The layer off: nothing counts.</summary>
    public static readonly HazardSettings Off = new(On: false);

    /// <summary>The settings in words.</summary>
    public string Describe() => !On || !Towns && !AcidWater ? "off"
        : $"hostile towns {(Towns ? "x" + Num(Town) : "off")}, acid water {(AcidWater ? "x" + Num(Acid) + " the water cost" : "off")}, "
          + $"cap {(Cap > 0 ? Num(Cap) + " per unit" : "none")}, margin {Num(Margin)}{(PlayerOutposts ? ", player towns count" : "")}";

    static string Num(float f) => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>One town site the layer can count: its index in PopulationData.Sites (or -1 - the number of a player-built town), centre, radius, type.</summary>
public readonly record struct HazardSite(int Index, float X, float Z, float Radius, TownType Type);

/// <summary>
/// What the layer knows of the map that does not change with relations: the town sites it counts and the acidic water of each 4,608 cell (from
/// the world's biome map and the BIOME_GROUP's "acidic water"). Polygon tables are built against one of these; a new one (a site replaced, a
/// player town built or removed) makes new tables.
/// </summary>
public sealed class HazardGeometry
{
    /// <summary>The site types the layer counts (placed towns; not spawned camps or nests, nor points of interest).</summary>
    public static readonly TownType[] Counted = [TownType.Town, TownType.Village, TownType.Outpost, TownType.SlaveCamp, TownType.Military, TownType.Prison];

    public readonly HazardSite[] Sites;
    public readonly float[] AcidCells;
    readonly int[][] _byCell;
    readonly string _signature;

    HazardGeometry(HazardSite[] sites, float[] acid)
    {
        Sites = sites;
        AcidCells = acid;
        var cells = new List<int>[WeatherAreas.Cells * WeatherAreas.Cells];
        for (int i = 0; i < sites.Length; i++)
        {
            var s = sites[i];
            var (x0, z0) = WeatherAreas.CellOf(s.X - s.Radius, s.Z - s.Radius);
            var (x1, z1) = WeatherAreas.CellOf(s.X + s.Radius, s.Z + s.Radius);
            for (int cz = Math.Max(0, z0); cz <= Math.Min(WeatherAreas.Cells - 1, z1); cz++)
                for (int cx = Math.Max(0, x0); cx <= Math.Min(WeatherAreas.Cells - 1, x1); cx++)
                    (cells[cz * WeatherAreas.Cells + cx] ??= []).Add(i);
        }
        _byCell = cells.Select(l => l?.ToArray() ?? []).ToArray();
        _signature = string.Join(";", sites.Select(s => $"{s.Index}:{s.X}:{s.Z}:{s.Radius}:{(int)s.Type}")) + "|" + string.Join(",", acid);
    }

    /// <summary>A made-up geometry (the tests' synthetic meshes).</summary>
    public static HazardGeometry Synthetic(HazardSite[] sites, float[] acid) => new(sites, acid);

    /// <summary>
    /// The geometry of <paramref name="data"/>'s placed sites and <paramref name="towns"/> (player-built towns: centre, radius; may be empty),
    /// and the acidic water of <paramref name="biomes"/> by <paramref name="weather"/>'s regions; <paramref name="previous"/> when nothing changed.
    /// </summary>
    public static HazardGeometry From(PopulationData data, BiomeMap? biomes, WeatherData weather, IReadOnlyList<(int Number, Vector3 At, float Radius)> towns,
        HazardGeometry? previous = null)
    {
        var sites = new List<HazardSite>();
        foreach (var s in data.Sites)
            if (Array.IndexOf(Counted, s.Town.Type) >= 0 && s.Town.Radius > 0)
                sites.Add(new(s.Index, s.Position.X, s.Position.Z, s.Town.Radius, s.Town.Type));
        foreach (var t in towns)
            if (t.Radius > 0) sites.Add(new(-1 - t.Number, t.At.X, t.At.Z, t.Radius, TownType.Town));
        float[] acid;
        if (previous is not null && ReferenceEquals(previous._biomes, biomes) && ReferenceEquals(previous._weather, weather)) acid = previous.AcidCells;
        else
        {
            acid = new float[WeatherAreas.Cells * WeatherAreas.Cells];
            if (biomes is not null)
            {
                var byId = weather.Regions.GroupBy(r => r.StringId).ToDictionary(g => g.Key, g => g.First().AcidicWater);
                for (int cz = 0; cz < WeatherAreas.Cells; cz++)
                    for (int cx = 0; cx < WeatherAreas.Cells; cx++)
                        if (biomes.GroupOf(cx, cz) is var g and >= 0 && byId.TryGetValue(biomes.Groups[g].Id, out float a)) acid[cz * WeatherAreas.Cells + cx] = a;
            }
        }
        var made = new HazardGeometry([.. sites], acid) { _biomes = biomes, _weather = weather };
        return previous is not null && previous._signature == made._signature ? previous : made;
    }

    object? _biomes, _weather;

    public float AcidAt(float x, float z)
    {
        var (cx, cz) = WeatherAreas.CellOf(x, z);
        return WeatherAreas.InMap(cx, cz) ? AcidCells[cz * WeatherAreas.Cells + cx] : 0;
    }

    public int[] SitesNearCell(int cx, int cz) => WeatherAreas.InMap(cx, cz) ? _byCell[cz * WeatherAreas.Cells + cx] : [];

    /// <summary>Whether any cell has acidic water.</summary>
    public bool AnyAcid => Array.Exists(AcidCells, a => a > 0);
}

/// <summary>Who asks: the walker's faction, whether it is immune to acid, and whether the layer leaves it alone (player, player's follower, animal).</summary>
public readonly record struct HazardWalker(int Faction, bool AcidImmune, bool Excluded, ExclusionReason Why = ExclusionReason.None);

/// <summary>Why the layer leaves a character alone.</summary>
public enum ExclusionReason { None, Player, PlayerSquadOrFaction, Animal }

/// <summary>
/// The immutable hostility snapshot, made in the world's serial phase: for each faction the sites of <see cref="Geometry"/> it is hostile to
/// (either side's relation at or below -30 now), and each character's <see cref="HazardWalker"/>. Path threads only read it.
/// </summary>
public sealed class HazardSnapshot
{
    public readonly HazardGeometry Geometry;
    public readonly HazardSettings Settings;

    /// <summary>Per faction: the positions in Geometry.Sites of hostile sites (ascending).</summary>
    public readonly int[][] Hostile;
    public readonly Dictionary<CharacterId, HazardWalker> Walkers;

    public HazardSnapshot(HazardGeometry geometry, HazardSettings settings, int[][] hostile, Dictionary<CharacterId, HazardWalker> walkers) =>
        (Geometry, Settings, Hostile, Walkers) = (geometry, settings, hostile, walkers);

    /// <summary>
    /// The snapshot of <paramref name="world"/>: the hostility rows for every faction (<paramref name="townOwners"/>: the owner faction of each
    /// player-built town in <paramref name="geometry"/>, by number), and every living character's walker class.
    /// </summary>
    public static HazardSnapshot Build(World world, PopulationData data, HazardGeometry geometry, HazardSettings settings, IReadOnlyDictionary<int, int> townOwners)
    {
        var rel = data.Relations;
        int factions = Math.Max(rel.Count, data.Factions.Count);
        var siteFaction = geometry.Sites.Select(s => s.Index >= 0 ? data.FactionOfSite(s.Index) : townOwners.GetValueOrDefault(-1 - s.Index, -1)).ToArray();
        var playerSite = geometry.Sites.Select((s, i) => s.Index < 0 || siteFaction[i] >= 0 && data.IsPlayerFaction(world, siteFaction[i])).ToArray();
        var hostile = HostileRows(factions, siteFaction, playerSite, rel.IsHostile, settings.PlayerOutposts);
        return new(geometry, settings, hostile, Classify(world, f => data.IsPlayerFaction(world, f)));
    }

    /// <summary>
    /// For each of <paramref name="factions"/> factions, the sites (positions in <paramref name="siteFaction"/>, the owner of each) it counts as
    /// hostile: another faction's site where either side's relation is hostile (<paramref name="hostile"/>(a, b): a's view of b at or below -30).
    /// A player faction's site (<paramref name="playerSite"/>) only with <paramref name="playerOutposts"/>.
    /// </summary>
    public static int[][] HostileRows(int factions, int[] siteFaction, bool[] playerSite, Func<int, int, bool> hostile, bool playerOutposts)
    {
        var rows = new int[factions][];
        var row = new List<int>();
        for (int f = 0; f < factions; f++)
        {
            row.Clear();
            for (int i = 0; i < siteFaction.Length; i++)
            {
                int owner = siteFaction[i];
                if (owner < 0 || owner == f || playerSite[i] && !playerOutposts) continue;
                if (hostile(f, owner) || hostile(owner, f)) row.Add(i);
            }
            rows[f] = [.. row];
        }
        return rows;
    }

    /// <summary>
    /// Every character's walker class: players, anyone in a player's squad or a player faction (<paramref name="playerFaction"/>), and animals
    /// are left alone.
    /// </summary>
    public static Dictionary<CharacterId, HazardWalker> Classify(World world, Func<int, bool> playerFaction)
    {
        var walkers = new Dictionary<CharacterId, HazardWalker>();
        var table = world.Characters;
        var playerSquads = new HashSet<int>();
        for (int slot = 0; slot < table.HighWater; slot++)
            if (table.Cold(slot) is { IsPlayer: true, SquadId: >= 0 } p) playerSquads.Add(p.SquadId);
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } c) continue;
            var why = c.IsPlayer ? ExclusionReason.Player
                : playerFaction(c.Faction) || c.SquadId >= 0 && playerSquads.Contains(c.SquadId) ? ExclusionReason.PlayerSquadOrFaction
                : Meitou.Simulation.Factions.SquadRegistry.IsAnimal(c) ? ExclusionReason.Animal
                : ExclusionReason.None;
            bool immune = c.Race?.ImmuneTo(WeatherAffecting.Acid) == true;
            walkers[table.IdOf(slot)] = new(c.Faction, immune, why != ExclusionReason.None, why);
        }
        return walkers;
    }

    /// <summary>The positions in Geometry.Sites whose disc holds <paramref name="p"/> (the exempt sites of a start or goal).</summary>
    public void SitesHolding(Vector3 p, List<int> into)
    {
        var (cx, cz) = WeatherAreas.CellOf(p.X, p.Z);
        foreach (int i in Geometry.SitesNearCell(cx, cz))
        {
            var s = Geometry.Sites[i];
            float dx = p.X - s.X, dz = p.Z - s.Z;
            if (dx * dx + dz * dz <= s.Radius * s.Radius && !into.Contains(i)) into.Add(i);
        }
    }
}

/// <summary>A request's hazard context: whose search, its exempt sites (those holding the request's start or goal), the snapshot it reads.</summary>
public sealed class HazardContext(HazardSnapshot snapshot, int faction, bool immune, int[] exempt)
{
    public readonly HazardSnapshot Snapshot = snapshot;
    public readonly int Faction = faction;
    public readonly bool Immune = immune;
    public readonly int[] Exempt = exempt;

    public static HazardContext For(HazardSnapshot s, int faction, bool immune, Vector3 from, Vector3 to)
    {
        var exempt = new List<int>();
        s.SitesHolding(from, exempt);
        s.SitesHolding(to, exempt);
        exempt.Sort();
        return new(s, faction, immune, [.. exempt]);
    }
}

/// <summary>
/// The hazard state one search runs under: the sites it counts (after the pre-test and the exemptions) and whether acid counts. Equal states give
/// equal costs, whoever asks.
/// </summary>
public sealed class HazardKey(HazardSettings settings, HazardGeometry geometry, int[] sites, bool acid) : IEquatable<HazardKey>
{
    public readonly HazardSettings Settings = settings;
    public readonly HazardGeometry Geometry = geometry;
    public readonly int[] Sites = sites;
    public readonly bool Acid = acid;

    public bool Counts(int site)
    {
        var s = Sites;
        for (int i = 0; i < s.Length; i++)
            if (s[i] == site) return true;
        return false;
    }

    public bool Equals(HazardKey? o) => o is not null && Acid == o.Acid && Settings.Equals(o.Settings) && ReferenceEquals(Geometry, o.Geometry)
        && Sites.AsSpan().SequenceEqual(o.Sites);

    public override bool Equals(object? obj) => obj is HazardKey k && Equals(k);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Acid);
        h.Add(Settings);
        foreach (int s in Sites) h.Add(s);
        return h.ToHashCode();
    }
}

/// <summary>
/// One navmesh's polygon table: for each polygon, the first counted site whose disc holds its centre (-1: none; <see cref="More"/> lists the
/// rest where discs overlap) and the acidic water of deep-water polygons (0 elsewhere). A pure function of the mesh and the geometry.
/// </summary>
sealed class PolygonTable
{
    public readonly HazardGeometry Geometry;
    public readonly short[] Site;
    public readonly float[] Acid;
    public readonly Dictionary<int, int[]>? More;
    public readonly bool Any;

    public PolygonTable(ZoneNavMesh mesh, HazardGeometry g)
    {
        Geometry = g;
        int n = mesh.PolygonCount;
        Site = new short[n];
        Acid = new float[n];
        Dictionary<int, int[]>? more = null;
        var near = new List<int>();
        bool any = false;
        for (int p = 0; p < n; p++)
        {
            var c = mesh.Centre(p);
            Site[p] = -1;
            if (mesh.Areas[p] == NavArea.WaterDeep && g.AcidAt(c.X, c.Z) is var a and > 0)
            {
                Acid[p] = a;
                any = true;
            }
            var (cx, cz) = WeatherAreas.CellOf(c.X, c.Z);
            near.Clear();
            foreach (int i in g.SitesNearCell(cx, cz))
            {
                var s = g.Sites[i];
                float dx = c.X - s.X, dz = c.Z - s.Z;
                if (dx * dx + dz * dz <= s.Radius * s.Radius) near.Add(i);
            }
            if (near.Count == 0) continue;
            any = true;
            Site[p] = (short)near[0];
            if (near.Count > 1) (more ??= [])[p] = [.. near.Skip(1)];
        }
        More = more;
        Any = any;
    }
}

/// <summary>
/// The hazard layer's targets: the methods it patches and the anchors it reads, with the fingerprints of the MeitouClient version they were read
/// on. Each is found by what the layer needs of it (2.3.0), the search's own steps under another name too (2.4.0); changed code only fills the log
/// line. TryCross, LongRoute and the road walks may be gone (the layer then leaves their part out).
/// </summary>
public sealed record HazardTargetSet(string Versions, TargetSpec Expand, TargetSpec Relax, TargetSpec TryCross, TargetSpec Search, TargetSpec Answer,
    TargetSpec LongRoute, TargetSpec[] Roads, TargetSpec[] Anchors)
{
    /// <summary>Each target's canonical fingerprint on the set's version, by <see cref="TargetSpec.ToString"/> (2.1.1).</summary>
    public IReadOnlyDictionary<string, string> Prints { get; init; } = new Dictionary<string, string>();

    /// <summary>Every target: the patched ones and the anchors.</summary>
    public IEnumerable<TargetSpec> All => [Expand, Relax, TryCross, Search, Answer, LongRoute, .. Roads, .. Anchors];
}

/// <summary>The hazard layer's targets (fingerprints: <see cref="KnownPrints"/>).</summary>
public static class HazardTargets
{
    const string Query = "Meitou.Simulation.Navigation.NavQuery";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";
    const string Paths = "Meitou.Simulation.Movement.PathService";

    /// <summary>
    /// The layer's targets, with the code of MeitouClient <see cref="KnownPrints.Version"/>. The anchors are the cost
    /// functions the transpilers read around (not patched): Factor's and TravelFactor's code is what the layer multiplies.
    /// </summary>
    public static readonly HazardTargetSet Current = new(KnownPrints.Version,
        new(Query, "Expand", ["CorridorSearch&", "Int32", "ZoneNavMesh", "Int32"], true),
        new(Query, "RelaxPortal", ["CorridorSearch&", "Int32", "NavRef", "Single", "Int32", "Byte", "Vector3", "Vector3", "GateSearchCache"], true),
        new(Query, "TryCross", ["NavRef", "NavRef", "NavAgent", "Vector3", "Vector3&", "Single&"], true),
        new(Query, "RunSearch", ["NavRef", "Vector3", "NavRef", "Vector3", "NavAgent", "String", "Int64", "GateSearchCache", "SearchScratch&"], true),
        new(Paths, "Answer", ["PathRequest"], true),
        new(Walk, "LongRoute", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Boolean", "List`1"], true),
        [
            new(Walk, "ContinueRoad", ["Vector3", "Vector3", "RoadWaypoint[]", "Int32", "RoadExitProof", "NavAgent"], true),
            new(Walk, "WalkRoadWaypoints", ["NavWorld&", "Vector3", "Vector3", "RoadWaypoint[]", "Int32", "NavAgent", "Boolean", "Boolean", "Int32",
                "RoadExitProof"], true),
        ],
        [
            new(Query, "Factor", ["Byte", "NavAgent"], false),
            new(Query, "TravelFactor", ["NavRef", "NavAgent"], false),
            new(Query, "Relax", ["CorridorSearch&", "Int32", "ZoneNavMesh", "Int32", "NavRef", "Single"], false),
            new(Query, "Search", ["CorridorSearch&", "NavRef", "Int64", "GateSearchCache", "Int32"], false),
            new(Query, "TryFindCorridor", ["Vector3", "Vector3", "NavAgent", "Func`2", "NavRef&", "PathResult&", "Boolean"], false),
            new(Query, "FindPathToward", ["Vector3", "Vector3", "NavAgent"], false),
        ])
    {
        Prints = KnownPrints.Hazard,
    };
}

/// <summary>The hazard layer's counters (this session, every world).</summary>
public readonly record struct HazardCounters(
    long Requests, long RequestsWithContext, long LeftPlayer, long LeftSquad, long LeftAnimal, long LeftUnknown,
    long Searches, long SearchesTouched, long SearchesTowns, long SearchesAcid, long SkippedPreTest, long SkippedLong,
    long Detours, long Capped, long LimitCuts, long FallbackRuns, long FallbackFound, long Snapshots, double SnapshotMs, long Tables, long TablePolygons,
    double TableMs, long Faults);

/// <summary>
/// The hazard layer (2.1.0): NPC paths avoid hostile placed towns and acidic deep water by a cost factor, never forbidding a way. Transpilers on
/// NavQuery.Expand and RelaxPortal (their one Factor call) and TryCross (its one TravelFactor call) multiply the polygon's cost factor by its
/// hazard factor; a prefix on RunSearch, which every search goes through, decides its hazard state (the pre-test); PathService.Answer's prefix and
/// finalizer put the request's context in a thread-static slot; searches inside LongRoute and the road walks, those with a deadline (a client's
/// proposal), with closed doors or with a portal cache (the gate pass) are left alone.
/// <para>The layer never decides whether a goal is reachable. A costed search that explored all it could reach covered the same ground as one at
/// the game's costs, so it fails exactly when that one does, and the nearest point the game then reads from its tree is the same (by a way round
/// the hazards). One the iteration limit cut short covered other ground, so it is run again at once at the game's own costs
/// (<see cref="SearchPostfix"/>): what the game reads afterwards (the path, the tree of a failed search, the ground its unreachable memory keeps)
/// is then its own. Up to 2.3.0 the whole exact search was run again instead, and nearest-point searches were left alone; since MeitouClient
/// 0.55.0 the game answers a failed search's nearest point from that search's tree (2.4.0).</para>
/// </summary>
public static partial class HazardLayer
{
    public const int FaultLimit = 3;

    static readonly ConditionalWeakTable<PathService, Holder> s_worlds = new();

    sealed class Holder
    {
        public volatile HazardSnapshot? Snapshot;
    }

    static volatile bool s_on;
    static bool s_installed;
    static LayerState s_state = LayerState.Off;
    static string? s_why;
    static Action<string> s_log = _ => { };
    static Func<bool>? s_hitLimit;
    static MethodInfo? s_search, s_expand, s_relax, s_cross;
    static int s_faultLogged;

    /// <summary>The target set in use, or null.</summary>
    public static HazardTargetSet? Set { get; private set; }

    /// <summary>The targets whose code is not the known one (their names; the log's).</summary>
    public static IReadOnlyList<string> Changed { get; private set; } = [];

    /// <summary>The layer's state: Active (installed, follows the world's tuning), Refused (something it needs is gone or no longer fits), Faulted (3 faults), Off.</summary>
    public static (LayerState State, string? Why) State => (s_state, s_why);

    /// <summary>Whether the layer runs (installed and not faulted).</summary>
    public static bool Running => s_on;

    /// <summary>
    /// The lab's context for searches asked outside PathService.Answer (the identity and thread proofs ask the navmesh directly); null in the
    /// game, where only Answer gives a search a context.
    /// </summary>
    public static HazardContext? LabContext;

    // ---- per-thread state ----

    [ThreadStatic] static HazardContext? t_context;
    [ThreadStatic] static HazardKey? t_search;
    [ThreadStatic] static NavWorld? t_world;
    [ThreadStatic] static int t_long;
    [ThreadStatic] static int t_suppress;
    [ThreadStatic] static bool t_cut;
    [ThreadStatic] static bool t_met;
    [ThreadStatic] static PolygonTable? t_lastTable;
    [ThreadStatic] static ZoneNavMesh? t_lastMesh;

    static readonly ConditionalWeakTable<ZoneNavMesh, PolygonTable> s_tables = new();
    static readonly object s_build = new();

    // ---- counters ----

    static long s_requests, s_withContext, s_leftPlayer, s_leftSquad, s_leftAnimal, s_leftUnknown, s_searches, s_touched, s_towns, s_acid,
        s_skipPre, s_skipLong, s_detours, s_capped, s_limitCuts, s_fallbackRuns, s_fallbackFound, s_snapshots, s_snapshotTicks,
        s_tablesBuilt, s_tablePolygons, s_tableTicks, s_faults;

    /// <summary>Hook runs by name (the tests' proof that every installed patch executes).</summary>
    internal static readonly Dictionary<string, long> HookRuns = [];
    internal static bool CountHooks;

    static void Ran(MethodBase? method, string hook)
    {
        if (!CountHooks) return;
        string key = (method?.Name ?? "?") + ":" + hook;
        lock (HookRuns) HookRuns[key] = HookRuns.GetValueOrDefault(key) + 1;
    }

    /// <summary>
    /// Tests only: the layer without the fallback (to reproduce the false Unreachable it prevents): a search cut at the limit is not run again.
    /// </summary>
    internal static bool NoFallback;

    /// <summary>Tests only: lets <see cref="Install"/> run again after a refusal (nothing was patched).</summary>
    internal static void ResetInstallForTests()
    {
        if (Set is not null) return;
        s_installed = false;
        (s_state, s_why) = (LayerState.Off, null);
    }

    /// <summary>Tests only: takes the patches off again.</summary>
    internal static void UninstallForTests(Harmony harmony)
    {
        harmony.UnpatchAll(harmony.Id);
        Set = null;
        s_on = false;
        ResetInstallForTests();
    }

    public static HazardCounters Counters => new(
        Read(ref s_requests), Read(ref s_withContext), Read(ref s_leftPlayer), Read(ref s_leftSquad), Read(ref s_leftAnimal), Read(ref s_leftUnknown),
        Read(ref s_searches), Read(ref s_touched), Read(ref s_towns), Read(ref s_acid), Read(ref s_skipPre), Read(ref s_skipLong),
        Read(ref s_detours), Read(ref s_capped), Read(ref s_limitCuts), Read(ref s_fallbackRuns), Read(ref s_fallbackFound), Read(ref s_snapshots),
        Read(ref s_snapshotTicks) * 1000.0 / Stopwatch.Frequency, Read(ref s_tablesBuilt), Read(ref s_tablePolygons),
        Read(ref s_tableTicks) * 1000.0 / Stopwatch.Frequency, Read(ref s_faults));

    static long Read(ref long v) => Interlocked.Read(ref v);

    /// <summary>The counters by name, for the telemetry mod and the sandbox runs.</summary>
    public static IReadOnlyDictionary<string, long> Snapshot()
    {
        var c = Counters;
        return new Dictionary<string, long>
        {
            ["hazard.requests"] = c.Requests, ["hazard.requestsWithContext"] = c.RequestsWithContext,
            ["hazard.leftPlayer"] = c.LeftPlayer, ["hazard.leftSquad"] = c.LeftSquad, ["hazard.leftAnimal"] = c.LeftAnimal, ["hazard.leftUnknown"] = c.LeftUnknown,
            ["hazard.searches"] = c.Searches, ["hazard.touched"] = c.SearchesTouched, ["hazard.touchedTowns"] = c.SearchesTowns, ["hazard.touchedAcid"] = c.SearchesAcid,
            ["hazard.skippedPreTest"] = c.SkippedPreTest, ["hazard.skippedLong"] = c.SkippedLong,
            ["hazard.detours"] = c.Detours, ["hazard.capped"] = c.Capped, ["hazard.limitCuts"] = c.LimitCuts,
            ["hazard.fallbackRuns"] = c.FallbackRuns, ["hazard.fallbackFound"] = c.FallbackFound, ["hazard.snapshots"] = c.Snapshots,
            ["hazard.tables"] = c.Tables, ["hazard.tablePolygons"] = c.TablePolygons, ["hazard.faults"] = c.Faults,
            ["hazard.farRoutes"] = FarCounters.Routes, ["hazard.farTouched"] = FarCounters.Touched, ["hazard.farRound"] = FarCounters.Round, ["hazard.farFaults"] = Read(ref s_farFaults),
        };
    }

    public static void ResetCounters()
    {
        s_requests = s_withContext = s_leftPlayer = s_leftSquad = s_leftAnimal = s_leftUnknown = 0;
        s_searches = s_touched = s_towns = s_acid = s_skipPre = s_skipLong = s_detours = s_capped = s_limitCuts = 0;
        s_fallbackRuns = s_fallbackFound = 0;
    }

    // ---- install ----

    /// <summary>
    /// Finds what the layer needs on the running MeitouClient and installs its patches for the session, whatever the version (2.3.0); when
    /// something it cannot do without is gone or no longer fits, the layer stays off (a notice, and why in the log). Each patch does nothing until
    /// a world's tuning publishes a snapshot that switches the layer on. <paramref name="set"/>: the targets (tests pass changed ones).
    /// </summary>
    public static void Install(Harmony harmony, Action<string>? log = null, HazardTargetSet? set = null)
    {
        if (log is not null) s_log = log;
        if (s_installed) return;
        s_installed = true;
        try
        {
            if (Prepare(harmony, set ?? HazardTargets.Current) is { } problem) Refuse(problem);
        }
        catch (Exception e)
        {
            // Patches already made stay, but with the layer off each one gives the game's value (no search has a hazard state).
            Refuse($"a patch failed: {e.GetType().Name}: {e.Message}");
        }
    }

    static string? Prepare(Harmony harmony, HazardTargetSet set)
    {
        if (Gate.MissingFrom(typeof(HazardLayer), [.. Hooks]) is { } gone) return gone;

        // The search's own steps are found by what they do when the game has renamed or split them (0.55.0 did both).
        var search = Targets.Find(set.Search, IsSearch, anyName: true);
        var expand = Targets.Find(set.Expand, m => MeshArg(m) >= 0 && CostCalls(m, "Factor") > 0, anyName: true);
        var relax = Targets.Find(set.Relax, m => m.GetParameters().Count(p => p.ParameterType == typeof(NavRef)) == 1 && CostCalls(m, "Factor") > 0, anyName: true);
        var answer = Targets.Find(set.Answer, m => Targets.IndexOf(m, typeof(PathRequest)) >= 0);
        if (new[] { search, expand, relax, answer }.FirstOrDefault(t => !t.Ok) is { } bad) return bad.Problem;
        if (Costs(expand.Method!, "Factor") is { } noExpand) return noExpand;
        if (Costs(relax.Method!, "Factor") is { } noRelax) return noRelax;

        // Without these the layer still works: the long routes' legs then count the hazards too, a short cut across two polygons costs what the
        // game says, and every failed search counts as cut short when the game no longer tells which were.
        var left = new List<string>();
        s_hitLimit = HitLimitReader();
        if (s_hitLimit is null) left.Add("the game's note that a search ran to the limit is gone");
        var cross = Targets.Find(set.TryCross, m => !m.IsStatic && m.GetParameters().Count(p => p.ParameterType == typeof(NavRef)) == 2);
        string? noCross = cross.Problem ?? Costs(cross.Method!, "TravelFactor");
        if (noCross is not null) left.Add(noCross);
        var roads = new List<MethodBase>();
        foreach (var road in new[] { set.LongRoute }.Concat(set.Roads))
        {
            var found = Targets.Find(road, _ => true);
            if (found.Ok) roads.Add(found.Method!);
            else left.Add(found.Problem!);
        }

        (s_search, s_expand, s_relax, s_cross) = (Targets.Method(search), Targets.Method(expand), Targets.Method(relax), noCross is null ? Targets.Method(cross) : null);
        harmony.Patch(s_expand, transpiler: Hook(nameof(ExpandTranspiler)));
        harmony.Patch(s_relax, transpiler: Hook(nameof(RelaxTranspiler)));
        if (s_cross is not null) harmony.Patch(s_cross, transpiler: Hook(nameof(CrossTranspiler)));
        harmony.Patch(s_search, prefix: Hook(nameof(SearchPrefix)), postfix: Hook(nameof(SearchPostfix)));
        harmony.Patch(answer.Method, prefix: Hook(nameof(AnswerPrefix)), finalizer: Hook(nameof(AnswerFinalizer)));
        foreach (var road in roads) harmony.Patch(road, prefix: Hook(nameof(LongPrefix)), finalizer: Hook(nameof(LongFinalizer)));
        if (InstallFar(harmony) is { } noFar) left.Add(noFar);

        Set = set;
        Changed = Targets.Changed(set.All, set.Prints);
        (s_state, s_why) = (LayerState.Active, null);
        s_on = true;
        s_log($"hazard layer: installed ({Targets.Say(Changed)}{(Changed.Count > 0 ? ", the layer stays on" : "")}"
            + $"{(left.Count > 0 ? "; done without: " + string.Join(", ", left) : "")}); it acts when the world's hazard tuning switches it on.");
        return null;
    }

    /// <summary>Every hook, for the link check.</summary>
    static readonly string[] Hooks =
    [
        nameof(AnswerPrefix), nameof(AnswerFinalizer), nameof(LongPrefix), nameof(LongFinalizer), nameof(SearchPrefix), nameof(SearchPostfix),
        nameof(ScaleExpand), nameof(ScaleRelax), nameof(ScaleCross),
    ];

    /// <summary>Expand's mesh parameter, when the polygon (an int) comes right after it; or -1.</summary>
    static int MeshArg(MethodBase m) =>
        Targets.IndexOf(m, typeof(ZoneNavMesh)) is >= 0 and var i && m.GetParameters() is var p && i + 1 < p.Length && p[i + 1].ParameterType == typeof(int) ? i : -1;

    /// <summary>
    /// Whether <paramref name="m"/> is the search every corridor goes through: it gives the last node (an int) and has, by name, what the pre-test
    /// and the fallback read. The names are what Harmony hands the hook its arguments by, so more or reordered parameters do no harm.
    /// </summary>
    static bool IsSearch(MethodInfo m)
    {
        bool Has(string name, Type? type) => m.GetParameters().Any(p => p.Name == name && (type is null ? !p.ParameterType.IsValueType : p.ParameterType == type));
        return !m.IsStatic && m.ReturnType == typeof(int) && Has("start", typeof(NavRef)) && Has("startPoint", typeof(Vector3)) && Has("goal", typeof(NavRef))
            && Has("goalPoint", typeof(Vector3)) && Has("agent", typeof(NavAgent)) && Has("startDoor", typeof(string))
            && Has("deadline", typeof(long)) && Has("cache", null);
    }

    /// <summary>Reads whether the last search on this thread ran to the iteration limit without its goal; null when the game keeps no such note.</summary>
    static Func<bool>? HitLimitReader()
    {
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        if (typeof(NavQuery).GetField("s_searchScratch", any) is not { IsStatic: true } scratch) return null;
        if (scratch.FieldType.GetField("HitLimit", any) is not { } hit || hit.FieldType != typeof(bool)) return null;
        var read = new DynamicMethod("HitLimit", typeof(bool), [], typeof(NavQuery), true);
        var il = read.GetILGenerator();
        il.Emit(OpCodes.Ldsfld, scratch);
        il.Emit(OpCodes.Ldfld, hit);
        il.Emit(OpCodes.Ret);
        return read.CreateDelegate<Func<bool>>();
    }

    static int CostCalls(MethodBase m, string factor) => PatchProcessor.GetOriginalInstructions(m).Count(c => Asks(c, factor));

    /// <summary>Null when <paramref name="m"/> asks NavQuery.<paramref name="factor"/> for a cost exactly once, else what is wrong.</summary>
    static string? Costs(MethodBase m, string factor) =>
        CostCalls(m, factor) is var n and not 1 ? $"{m.DeclaringType?.Name}.{m.Name} asks for the ground's cost {n} times, not once" : null;

    static bool Asks(CodeInstruction c, string factor) =>
        (c.opcode == OpCodes.Call || c.opcode == OpCodes.Callvirt) && c.operand is MethodInfo f && f.DeclaringType == typeof(NavQuery) && f.Name == factor
        && f.ReturnType == typeof(float);

    static HarmonyMethod Hook(string name, int priority = Priority.Normal) =>
        new(typeof(HazardLayer).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!) { priority = priority };

    static void Refuse(string why)
    {
        Set = null;
        (s_state, s_why) = (LayerState.Refused, why);
        s_on = false;
        s_log("hazard layer left out, NPC paths do not avoid hostile towns or acid water this session: " + why);
    }

    /// <summary>Counts a fault in the layer's code (here or the mod's snapshot builder); the third turns the layer off for the session.</summary>
    public static void Fault(string where, Exception e)
    {
        long n = Interlocked.Increment(ref s_faults);
        t_search = null;
        if (Interlocked.Exchange(ref s_faultLogged, 1) == 0) s_log($"hazard layer: fault in {where}: {e.GetType().Name}: {e.Message}");
        if (n < FaultLimit) return;
        if (s_on) s_log($"hazard layer turned off for the session: {n} faults, the last in {where}: {e.GetType().Name}");
        s_on = false;
        (s_state, s_why) = (LayerState.Faulted, $"{n} faults, the last in {where}: {e.GetType().Name}");
    }

    internal static void ResetForTests()
    {
        s_faults = s_farFaults = 0;
        s_faultLogged = 0;
        if (Set is not null)
        {
            s_on = true;
            (s_state, s_why) = (LayerState.Active, null);
        }
    }

    // ---- publishing (the world's serial phase) ----

    /// <summary>Gives <paramref name="paths"/>' requests <paramref name="snapshot"/> (null: the layer leaves them alone).</summary>
    public static void Publish(PathService paths, HazardSnapshot? snapshot, double ms = 0)
    {
        s_worlds.GetValue(paths, _ => new Holder()).Snapshot = snapshot;
        if (snapshot is null) return;
        Interlocked.Increment(ref s_snapshots);
        Interlocked.Add(ref s_snapshotTicks, (long)(ms * Stopwatch.Frequency / 1000));
    }

    /// <summary>The snapshot <paramref name="paths"/>' requests read, or null.</summary>
    public static HazardSnapshot? Published(PathService paths) => s_worlds.TryGetValue(paths, out var h) ? h.Snapshot : null;

    // ---- the request context ----

    static void AnswerPrefix(PathService __instance, object[] __args, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(AnswerPrefix));
        t_context = null;
        t_search = null;
        if (!s_on) return;
        try
        {
            if (!s_worlds.TryGetValue(__instance, out var h) || h.Snapshot is not { Settings.On: true } s) return;
            var request = __args.OfType<PathRequest>().First();
            Interlocked.Increment(ref s_requests);
            t_context = ContextFor(s, request.Character, request.From, request.To, count: true);
            if (t_context is not null) Interlocked.Increment(ref s_withContext);
        }
        catch (Exception e)
        {
            t_context = null;
            Fault("the request's context", e);
        }
    }

    /// <summary>The context a request of <paramref name="who"/> gets (null: layer off, unknown character, or one the layer leaves alone).</summary>
    public static HazardContext? ContextFor(HazardSnapshot s, CharacterId who, Vector3 from, Vector3 to, bool count = false)
    {
        if (!s.Settings.On || !s.Walkers.TryGetValue(who, out var w))
        {
            if (count) Interlocked.Increment(ref s_leftUnknown);
            return null;
        }
        if (w.Excluded)
        {
            if (count && w.Why == ExclusionReason.Player) Interlocked.Increment(ref s_leftPlayer);
            else if (count && w.Why == ExclusionReason.Animal) Interlocked.Increment(ref s_leftAnimal);
            else if (count) Interlocked.Increment(ref s_leftSquad);
            return null;
        }
        return HazardContext.For(s, w.Faction, w.AcidImmune, from, to);
    }

    static Exception? AnswerFinalizer(Exception? __exception, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(AnswerFinalizer));
        t_context = null;
        t_search = null;
        return __exception;
    }

    static void LongPrefix(MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(LongPrefix));
        t_long++;
    }

    static Exception? LongFinalizer(Exception? __exception, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(LongFinalizer));
        t_long = Math.Max(0, t_long - 1);
        return __exception;
    }

    /// <summary>Runs <paramref name="ask"/> with <paramref name="context"/> as this thread's request context (the tests' and lab's stand-in for Answer).</summary>
    public static T With<T>(HazardContext? context, Func<T> ask)
    {
        var old = t_context;
        t_context = context;
        try
        {
            return ask();
        }
        finally
        {
            t_context = old;
            t_search = null;
        }
    }

    // ---- the per-search decision (pre-test) and the limit-cut detection ----

    static void SearchPrefix(NavQuery __instance, Vector3 startPoint, Vector3 goalPoint, NavAgent agent, long deadline, object? cache, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(SearchPrefix));
        t_search = null;
        t_cut = false;
        t_met = false;
        if ((t_context ?? LabContext) is not { } c || !s_on) return;
        try
        {
            Interlocked.Increment(ref s_searches);
            if (t_long > 0)
            {
                Interlocked.Increment(ref s_skipLong);
                return;
            }
            if (t_suppress > 0 || agent is null || agent.DoorsClosed || deadline != 0 || cache is not null) return;
            t_search = Decide(c, startPoint, goalPoint);
            if (t_search is null)
            {
                Interlocked.Increment(ref s_skipPre);
                return;
            }
            t_world = __instance.World;
            Interlocked.Increment(ref s_touched);
            if (t_search.Sites.Length > 0) Interlocked.Increment(ref s_towns);
            if (t_search.Acid) Interlocked.Increment(ref s_acid);
        }
        catch (Exception e)
        {
            t_search = null;
            Fault("the search's hazard state", e);
        }
    }

    /// <summary>
    /// After a touched search that did not find its goal: when the iteration limit cut it short (the game's own note), it is run again at once at
    /// the game's own costs, and that is the answer.
    /// </summary>
    static void SearchPostfix(NavQuery __instance, ref int __result, NavRef start, Vector3 startPoint, NavRef goal, Vector3 goalPoint, NavAgent agent,
        string? startDoor, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(SearchPostfix));
        t_world = null;
        if (t_search is not { } state) return;
        try
        {
            if (__result >= 0)
            {
                if (t_met) Interlocked.Increment(ref s_detours);
                return;
            }
            if (s_hitLimit?.Invoke() == false) return;
            t_cut = true;
            Interlocked.Increment(ref s_limitCuts);
            if (NoFallback) return;

            Interlocked.Increment(ref s_fallbackRuns);
            t_suppress++;
            try
            {
                __result = (int)s_search!.Invoke(__instance, [.. s_search.GetParameters().Select(p => p.Name switch
                {
                    "start" => start, "startPoint" => startPoint, "goal" => goal, "goalPoint" => goalPoint, "agent" => agent, "startDoor" => startDoor,
                    _ => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : (object?)null,
                })])!;
            }
            finally
            {
                t_suppress--;
                (t_search, t_cut) = (state, true);
            }
            if (__result >= 0) Interlocked.Increment(ref s_fallbackFound);
        }
        catch (Exception e)
        {
            Fault("the fallback's search", (e as TargetInvocationException)?.InnerException ?? e);
        }
    }

    /// <summary>Whether the last search on this thread was touched and cut short by the limit (the tests' view of the detection).</summary>
    internal static bool LastCut => t_cut;

    /// <summary>Whether a search ran under a hazard state on this thread since the last request began (tests).</summary>
    internal static HazardKey? LastKey => t_search;

    /// <summary>
    /// The hazard state of a search from <paramref name="a"/> to <paramref name="b"/> for <paramref name="c"/>: the walker's hostile sites, less
    /// the exempt ones, whose disc the segment widened by the margin touches, and acid when the walker is not immune and an acidic cell lies within
    /// the margin of the segment. Null: nothing counts.
    /// </summary>
    public static HazardKey? Decide(HazardContext c, Vector3 a, Vector3 b)
    {
        var s = c.Snapshot;
        var set = s.Settings;
        if (!set.On) return null;
        var g = s.Geometry;
        var pa = new Vector2(a.X, a.Z);
        var pb = new Vector2(b.X, b.Z);
        List<int>? sites = null;
        if (set.Towns && (uint)c.Faction < (uint)s.Hostile.Length)
            foreach (int i in s.Hostile[c.Faction])
            {
                if (Array.BinarySearch(c.Exempt, i) >= 0) continue;
                var site = g.Sites[i];
                if (SegmentDistance(new(site.X, site.Z), pa, pb) > site.Radius + set.Margin) continue;
                (sites ??= []).Add(i);
            }
        bool acid = false;
        if (set.AcidWater && !c.Immune)
        {
            float m = set.Margin;
            var (x0, z0) = WeatherAreas.CellOf(MathF.Min(pa.X, pb.X) - m, MathF.Min(pa.Y, pb.Y) - m);
            var (x1, z1) = WeatherAreas.CellOf(MathF.Max(pa.X, pb.X) + m, MathF.Max(pa.Y, pb.Y) + m);
            for (int cz = Math.Max(0, z0); cz <= Math.Min(WeatherAreas.Cells - 1, z1) && !acid; cz++)
                for (int cx = Math.Max(0, x0); cx <= Math.Min(WeatherAreas.Cells - 1, x1) && !acid; cx++)
                    if (g.AcidCells[cz * WeatherAreas.Cells + cx] > 0)
                    {
                        var (rx0, rz0, rx1, rz1) = WeatherAreas.CellRect(cx, cz);
                        acid = SegmentRectDistance(pa, pb, rx0, rz0, rx1, rz1) <= m;
                    }
        }
        if (sites is null && !acid) return null;
        return new HazardKey(set, g, sites?.ToArray() ?? [], acid);
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float l2 = ab.LengthSquared();
        float t = l2 < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1);
        return Vector2.Distance(p, a + ab * t);
    }

    static float SegmentRectDistance(Vector2 a, Vector2 b, float x0, float z0, float x1, float z1)
    {
        static bool Inside(Vector2 p, float x0, float z0, float x1, float z1) => p.X >= x0 && p.X <= x1 && p.Y >= z0 && p.Y <= z1;
        if (Inside(a, x0, z0, x1, z1) || Inside(b, x0, z0, x1, z1)) return 0;
        // Sampled: the cells are 4,608 wide and the margin is hundreds, so 64 samples along the segment are exact enough for a pre-test.
        float best = float.MaxValue;
        for (int i = 0; i <= 64; i++)
        {
            var p = Vector2.Lerp(a, b, i / 64f);
            float dx = MathF.Max(MathF.Max(x0 - p.X, 0), p.X - x1), dz = MathF.Max(MathF.Max(z0 - p.Y, 0), p.Y - z1);
            best = MathF.Min(best, MathF.Sqrt(dx * dx + dz * dz));
        }
        return best;
    }

    // ---- transpilers: exactly one call each, else the patch fails and the layer is refused ----

    static IEnumerable<CodeInstruction> ExpandTranspiler(IEnumerable<CodeInstruction> code, MethodBase original)
    {
        int mesh = MeshArg(original) + (original.IsStatic ? 0 : 1);
        return After(code, "Factor", "Expand",
            [CodeInstruction.LoadArgument(mesh), CodeInstruction.LoadArgument(mesh + 1), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleExpand))]);
    }

    static IEnumerable<CodeInstruction> RelaxTranspiler(IEnumerable<CodeInstruction> code, MethodBase original) =>
        After(code, "Factor", "RelaxPortal",
            [CodeInstruction.LoadArgument(Targets.IndexOf(original, typeof(NavRef)) + (original.IsStatic ? 0 : 1)), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleRelax))]);

    static IEnumerable<CodeInstruction> CrossTranspiler(IEnumerable<CodeInstruction> code, MethodBase original) =>
        After(code, "TravelFactor", "TryCross",
            [CodeInstruction.LoadArgument(0), CodeInstruction.LoadArgument(Targets.IndexOf(original, typeof(NavRef)) + 1), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleCross))]);

    static IEnumerable<CodeInstruction> After(IEnumerable<CodeInstruction> code, string factor, string where, CodeInstruction[] add)
    {
        var list = code.ToList();
        int at = -1, found = 0;
        for (int i = 0; i < list.Count; i++)
            if (Asks(list[i], factor))
            {
                found++;
                at = i;
            }
        if (found != 1) throw new InvalidOperationException($"{where}: {found} calls to {factor}, expected exactly 1");
        list.InsertRange(at + 1, add);
        return list;
    }

    // ---- the factor ----

    static float ScaleExpand(float factor, ZoneNavMesh mesh, int p)
    {
        if (CountHooks) Ran(s_expand, "Scale");
        if (t_search is not { } k) return factor;
        try
        {
            return Final(k, factor, mesh, p);
        }
        catch (Exception e)
        {
            Fault("the cost factor", e);
            return factor;
        }
    }

    static float ScaleRelax(float factor, NavRef to)
    {
        if (CountHooks) Ran(s_relax, "Scale");
        if (t_search is not { } k || t_world is not { } world) return factor;
        try
        {
            return Final(k, factor, world.Mesh(to.Zone), to.Polygon);
        }
        catch (Exception e)
        {
            Fault("the cost factor", e);
            return factor;
        }
    }

    static float ScaleCross(float factor, NavQuery q, NavRef from)
    {
        if (CountHooks) Ran(s_cross, "Scale");
        if (t_search is not { } k) return factor;
        try
        {
            return Final(k, factor, q.World.Mesh(from.Zone), from.Polygon);
        }
        catch (Exception e)
        {
            Fault("the cost factor", e);
            return factor;
        }
    }

    /// <summary>
    /// The polygon's cost factor for the search's state: the walker's own <paramref name="factor"/> times town x acid, capped at the cap per unit
    /// but never below <paramref name="factor"/>.
    /// </summary>
    public static float Final(HazardKey k, float factor, ZoneNavMesh mesh, int p)
    {
        float m = Multiplier(k, mesh, p);
        if (m <= 1) return factor;
        t_met = true;
        float f = factor * m;
        float cap = k.Settings.Cap;
        if (cap > 0 && f > cap)
        {
            Interlocked.Increment(ref s_capped);
            return MathF.Max(factor, cap);
        }
        return f;
    }

    /// <summary>The polygon's hazard multiplier for the search's state: town x acid (1 outside every counted hazard).</summary>
    public static float Multiplier(HazardKey k, ZoneNavMesh mesh, int p)
    {
        var t = TableOf(mesh, k.Geometry);
        if (!t.Any) return 1;
        float m = 1;
        if (k.Acid && t.Acid[p] > 0) m *= k.Settings.Acid;
        if (k.Sites.Length > 0 && t.Site[p] >= 0)
        {
            bool inside = k.Counts(t.Site[p]);
            if (!inside && t.More is { } more && more.TryGetValue(p, out var rest))
                foreach (int i in rest)
                    if (k.Counts(i))
                    {
                        inside = true;
                        break;
                    }
            if (inside) m *= k.Settings.Town;
        }
        return m;
    }

    static PolygonTable TableOf(ZoneNavMesh mesh, HazardGeometry g)
    {
        if (ReferenceEquals(t_lastMesh, mesh) && t_lastTable is { } last && ReferenceEquals(last.Geometry, g)) return last;
        if (!s_tables.TryGetValue(mesh, out var t) || !ReferenceEquals(t.Geometry, g))
        {
            lock (s_build)
            {
                if (!s_tables.TryGetValue(mesh, out t) || !ReferenceEquals(t.Geometry, g))
                {
                    long t0 = Stopwatch.GetTimestamp();
                    t = new PolygonTable(mesh, g);
                    Interlocked.Add(ref s_tableTicks, Stopwatch.GetTimestamp() - t0);
                    Interlocked.Increment(ref s_tablesBuilt);
                    Interlocked.Add(ref s_tablePolygons, mesh.PolygonCount);
                    s_tables.AddOrUpdate(mesh, t);
                }
            }
        }
        t_lastMesh = mesh;
        t_lastTable = t;
        return t;
    }

    /// <summary>Forgets every polygon table (the tests' and the lab's cold start; the next search builds them again).</summary>
    public static void ClearTables()
    {
        lock (s_build) s_tables.Clear();
        t_lastMesh = null;
        t_lastTable = null;
    }
}
