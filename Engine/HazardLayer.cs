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
/// The hazard state one search runs under: the sites it counts (after the pre-test and the exemptions) and whether acid counts. Also the memo
/// key's hazard part: equal states give equal costs, whoever asks.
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
/// The hazard layer's targets on one line of MeitouClient versions: the methods it patches and the anchors it reads, each with its canonical
/// fingerprint (2.1.1; up to 2.1.0 the IL size), and the game's reader list. A set is used only when every one is found exactly as specified;
/// otherwise the layer stays off for the session, with a notice.
/// </summary>
public sealed record HazardTargetSet(string Versions, TargetSpec Expand, TargetSpec Relax, TargetSpec TryCross, TargetSpec FindCorridor, TargetSpec Search,
    TargetSpec Answer, TargetSpec LongRoute, TargetSpec Exact, TargetSpec[] Roads, TargetSpec[] Anchors, bool HitLimit)
{
    /// <summary>Each target's canonical fingerprint on the versions of this set, by <see cref="TargetSpec.ToString"/> (2.1.1).</summary>
    public IReadOnlyDictionary<string, string> Prints { get; init; } = new Dictionary<string, string>();

    /// <summary>The game's reader list on the versions of this set (<see cref="Gate.Readers"/>, 2.1.1).</summary>
    public IReadOnlyList<string> Readers { get; init; } = [];

    /// <summary>Every target: the patched ones and the anchors.</summary>
    public IEnumerable<TargetSpec> All => [Expand, Relax, TryCross, FindCorridor, Search, Answer, LongRoute, Exact, .. Roads, .. Anchors];
}

/// <summary>The hazard layer's target sets (IL sizes from PathfindingLab results/hazard-210-measure-report.md section 1, re-read per version;
/// fingerprints and reader lists from PathfindingLab Lab211 "prints", 2.1.1).</summary>
public static class HazardTargets
{
    const string Query = "Meitou.Simulation.Navigation.NavQuery";
    const string Walk = "Meitou.Simulation.Navigation.NavmeshWalkability";
    const string Paths = "Meitou.Simulation.Movement.PathService";

    static TargetSpec Expand(int il) => new(Query, "Expand", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32"], il, true);
    static readonly TargetSpec Relax = new(Query, "Relax", ["CorridorSearch&", "Node", "ZoneNavMesh", "Int32", "NavRef", "Single"], 473, true);
    static readonly TargetSpec TryCross = new(Query, "TryCross", ["NavRef", "NavRef", "NavAgent", "Vector3", "Vector3&", "Single&"], 167, true);
    static TargetSpec Answer(int il) => new(Paths, "Answer", ["PathRequest"], il, true);

    /// <summary>The cost functions the transpilers read around (not patched): Factor's and TravelFactor's code is what the layer multiplies.</summary>
    static readonly TargetSpec[] Costs =
    [
        new(Query, "Factor", ["Byte", "NavAgent"], 33, false),
        new(Query, "TravelFactor", ["NavRef", "NavAgent"], 38, false),
        new(Query, "FindPathToward", ["Vector3", "Vector3", "NavAgent"], 107, false),
    ];

    static readonly TargetSpec[] Roads038 =
    [
        new(Walk, "ContinueRoad", ["Vector3", "Vector3", "RoadWaypoint[]", "Int32", "RoadExitProof", "NavAgent"], 550, true),
        new(Walk, "WalkRoadWaypoints", ["NavWorld&", "Vector3", "Vector3", "RoadWaypoint[]", "Int32", "NavAgent", "Boolean", "Boolean", "Int32",
            "RoadExitProof"], 1303, true),
    ];

    static TargetSpec LongRoute6(int il) => new(Walk, "LongRoute", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Boolean", "List`1"], il, true);
    static readonly TargetSpec Exact038 = new(Walk, "Exact", ["NavQuery", "Vector3", "Vector3", "NavAgent", "Boolean"], 254, true);

    public static readonly HazardTargetSet Before038 = new("0.33.0-0.37.0", Expand(253), Relax, TryCross, Targets.FindCorridor, Targets.Search, Answer(229),
        new(Walk, "LongRoute", ["NavWorld", "Vector3", "Vector3", "NavAgent", "Boolean"], 670, true),
        new(Walk, "Exact", ["NavWorld", "Vector3", "Vector3", "NavAgent"], 216, true), [], Costs, false)
    {
        Prints = KnownPrints.HazardBefore038,
        Readers = KnownPrints.ReadersBefore038,
    };

    public static readonly HazardTargetSet From038 = new("0.38.1, 0.40.0", Expand(253), Relax, TryCross, Targets.FindCorridor, Targets.Search, Answer(432),
        LongRoute6(582), Exact038, Roads038, [.. Costs, new(Walk, "Exact", ["NavWorld", "Vector3", "Vector3", "NavAgent"], 24, false)], false)
    {
        Prints = KnownPrints.Hazard038,
        Readers = KnownPrints.Readers038,
    };

    public static readonly HazardTargetSet From041 = From038 with
    {
        Versions = "0.41.0, 0.42.0", FindCorridor = Targets.FindCorridor041, HitLimit = true, Prints = KnownPrints.Hazard041, Readers = KnownPrints.Readers038,
    };

    public static readonly HazardTargetSet From045 = From041 with
    {
        Versions = "0.45.0", Expand = Expand(155), Prints = KnownPrints.Hazard045, Readers = KnownPrints.Readers045,
    };

    public static readonly HazardTargetSet From046 = From045 with
    {
        Versions = "0.46.1, 0.46.2, 0.47.1", Answer = Answer(479), LongRoute = LongRoute6(453), Prints = KnownPrints.Hazard046, Readers = KnownPrints.Readers046,
    };

    /// <summary>Every set, newest first.</summary>
    public static readonly HazardTargetSet[] Sets = [From046, From045, From041, From038, Before038];

    /// <summary>The first set whose every target checks out, with its checks; otherwise null and why (the closest set's first difference).</summary>
    public static (HazardTargetSet? Set, IReadOnlyList<TargetCheck> Checks, string? Problem) Resolve(IReadOnlyList<HazardTargetSet>? sets = null)
    {
        sets ??= Sets;
        List<TargetCheck>? best = null;
        HazardTargetSet? bestSet = null;
        string? bestReaders = null;
        foreach (var set in sets)
        {
            var checks = Checks(set);
            string? readers = Gate.ReadersDiffer(set.Readers);
            if (checks.All(c => c.Ok) && readers is null) return (set, checks, null);
            if (best is null || Targets.Bad(checks, readers) < Targets.Bad(best, bestReaders)) (best, bestSet, bestReaders) = (checks, set, readers);
        }
        if (best is null) return (null, [], "no target set");
        return (null, best, $"{Targets.First(best, bestReaders)} (closest: the set for {bestSet!.Versions}; {Targets.Bad(best, bestReaders)} of "
            + $"{best.Count + 1} checks differ)");
    }

    /// <summary>The checks of every target of <paramref name="set"/> against its fingerprints.</summary>
    public static List<TargetCheck> Checks(HazardTargetSet set) =>
        [.. set.All.Select(s => Targets.Check(s, set.Prints.GetValueOrDefault(s.ToString()) ?? "none"))];
}

/// <summary>The hazard layer's counters (this session, every world).</summary>
public readonly record struct HazardCounters(
    long Requests, long RequestsWithContext, long LeftPlayer, long LeftSquad, long LeftAnimal, long LeftUnknown,
    long Searches, long SearchesTouched, long SearchesTowns, long SearchesAcid, long SkippedPreTest, long SkippedLong, long SkippedNearest,
    long Detours, long Capped, long LimitCuts, long FallbackRuns, long FallbackFound, long Snapshots, double SnapshotMs, long Tables, long TablePolygons,
    double TableMs, long MemoHitsKeyed, long Faults);

/// <summary>
/// The hazard layer (2.1.0): NPC paths avoid hostile placed towns and acidic deep water by a cost factor, never forbidding a way. Transpilers on
/// NavQuery.Expand and Relax (their one Factor call) and TryCross (its one TravelFactor call) multiply the polygon's cost factor by its hazard
/// factor; a prefix on the 8-argument FindCorridor decides each search's hazard state (the pre-test); PathService.Answer's prefix and finalizer
/// put the request's context in a thread-static slot; searches inside LongRoute and the road walks, nearest-point searches and searches with
/// closed doors (the gate pass) are left alone. The fallback: when the layer touched one of an exact search's corridor searches and the iteration
/// limit cut it short, and the exact search found nothing, it is run again at the game's own costs, so the layer never decides whether a goal is
/// reachable (nor what the game's unreachable memory stores).
/// </summary>
public static class HazardLayer
{
    public const int FaultLimit = 3;

    static readonly ConditionalWeakTable<PathService, Holder> s_worlds = new();

    sealed class Holder
    {
        public volatile HazardSnapshot? Snapshot;
    }

    static volatile bool s_on;
    static bool s_installed;
    static GuardState s_state = GuardState.Off;
    static string? s_why;
    static Action<string> s_log = _ => { };
    static Access? s_access;
    static MethodInfo? s_exact, s_expand, s_relax, s_cross;
    static int s_faultLogged;

    /// <summary>The target set in use, or null.</summary>
    public static HazardTargetSet? Set { get; private set; }

    /// <summary>The checks made at install.</summary>
    public static IReadOnlyList<TargetCheck> Checks { get; private set; } = [];

    /// <summary>The layer's state: Active (installed, follows the world's tuning), Refused (unknown version), Faulted (3 faults), Off.</summary>
    public static (GuardState State, string? Why) State => (s_state, s_why);

    /// <summary>Whether the layer was refused at start because no known set matches this MeitouClient version (2.1.1: the notice's case).</summary>
    public static bool UnknownVersion { get; private set; }

    /// <summary>Whether the layer runs (installed and not faulted).</summary>
    public static bool Running => s_on;

    /// <summary>The iteration limit of the running game's search (100,000).</summary>
    public static int MaxIterations => s_access?.MaxIterations ?? 100_000;

    /// <summary>
    /// The lab's context for searches asked outside PathService.Answer (the identity and thread proofs ask the navmesh directly); null in the
    /// game, where only Answer gives a search a context.
    /// </summary>
    public static HazardContext? LabContext;

    // ---- per-thread state ----

    [ThreadStatic] static HazardContext? t_context;
    [ThreadStatic] static HazardKey? t_search;
    [ThreadStatic] static int t_long;
    [ThreadStatic] static int t_suppress;
    [ThreadStatic] static bool t_exactCut;
    [ThreadStatic] static bool t_met;
    [ThreadStatic] static int t_iterations;
    [ThreadStatic] static PolygonTable? t_lastTable;
    [ThreadStatic] static ZoneNavMesh? t_lastMesh;

    static readonly ConditionalWeakTable<ZoneNavMesh, PolygonTable> s_tables = new();
    static readonly object s_build = new();

    // ---- counters ----

    static long s_requests, s_withContext, s_leftPlayer, s_leftSquad, s_leftAnimal, s_leftUnknown, s_searches, s_touched, s_towns, s_acid,
        s_skipPre, s_skipLong, s_skipNearest, s_detours, s_capped, s_limitCuts, s_fallbackRuns, s_fallbackFound, s_snapshots, s_snapshotTicks,
        s_tablesBuilt, s_tablePolygons, s_tableTicks, s_memoKeyed, s_faults;

    /// <summary>Hook runs by name (the tests' proof that every installed patch executes).</summary>
    internal static readonly Dictionary<string, long> HookRuns = [];
    internal static bool CountHooks;

    static void Ran(MethodBase? method, string hook)
    {
        if (!CountHooks) return;
        string key = (method?.Name ?? "?") + ":" + hook;
        lock (HookRuns) HookRuns[key] = HookRuns.GetValueOrDefault(key) + 1;
    }

    /// <summary>Tests only: leaves the hazard state out of the memo key (to show what it prevents).</summary>
    internal static bool KeyDisabled;

    /// <summary>
    /// Tests only: the lab's layer without the fallback (to reproduce the false Unreachable it prevents): no rerun, and the nearest-point search
    /// costed too.
    /// </summary>
    internal static bool NoFallback;

    /// <summary>Tests only: lets <see cref="Install"/> run again after a refusal (nothing was patched).</summary>
    internal static void ResetInstallForTests()
    {
        if (Set is not null) return;
        s_installed = false;
        UnknownVersion = false;
        (s_state, s_why) = (GuardState.Off, null);
    }

    public static HazardCounters Counters => new(
        Read(ref s_requests), Read(ref s_withContext), Read(ref s_leftPlayer), Read(ref s_leftSquad), Read(ref s_leftAnimal), Read(ref s_leftUnknown),
        Read(ref s_searches), Read(ref s_touched), Read(ref s_towns), Read(ref s_acid), Read(ref s_skipPre), Read(ref s_skipLong), Read(ref s_skipNearest),
        Read(ref s_detours), Read(ref s_capped), Read(ref s_limitCuts), Read(ref s_fallbackRuns), Read(ref s_fallbackFound), Read(ref s_snapshots),
        Read(ref s_snapshotTicks) * 1000.0 / Stopwatch.Frequency, Read(ref s_tablesBuilt), Read(ref s_tablePolygons),
        Read(ref s_tableTicks) * 1000.0 / Stopwatch.Frequency, Read(ref s_memoKeyed), Read(ref s_faults));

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
            ["hazard.skippedPreTest"] = c.SkippedPreTest, ["hazard.skippedLong"] = c.SkippedLong, ["hazard.skippedNearest"] = c.SkippedNearest,
            ["hazard.detours"] = c.Detours, ["hazard.capped"] = c.Capped, ["hazard.limitCuts"] = c.LimitCuts,
            ["hazard.fallbackRuns"] = c.FallbackRuns, ["hazard.fallbackFound"] = c.FallbackFound, ["hazard.snapshots"] = c.Snapshots,
            ["hazard.tables"] = c.Tables, ["hazard.tablePolygons"] = c.TablePolygons, ["hazard.memoHitsKeyed"] = c.MemoHitsKeyed, ["hazard.faults"] = c.Faults,
        };
    }

    public static void ResetCounters()
    {
        s_requests = s_withContext = s_leftPlayer = s_leftSquad = s_leftAnimal = s_leftUnknown = 0;
        s_searches = s_touched = s_towns = s_acid = s_skipPre = s_skipLong = s_skipNearest = s_detours = s_capped = s_limitCuts = 0;
        s_fallbackRuns = s_fallbackFound = s_memoKeyed = 0;
    }

    /// <summary>The memo key's hazard part for the search running on this thread (null: the layer leaves it alone, so the key is 2.0.0's).</summary>
    public static object? KeyNow => KeyDisabled ? null : t_search;

    // ---- install ----

    /// <summary>
    /// Installs the layer's patches for the session when the running MeitouClient's methods are exactly those of one of <paramref name="sets"/>;
    /// otherwise patches nothing and the layer stays off (a notice in the log and on the settings page). Each patch does nothing until a world's
    /// tuning publishes a snapshot that switches the layer on.
    /// </summary>
    public static void Install(Harmony harmony, Action<string>? log = null, IReadOnlyList<HazardTargetSet>? sets = null)
    {
        if (log is not null) s_log = log;
        if (s_installed) return;
        s_installed = true;

        var (set, checks, problem) = HazardTargets.Resolve(sets);
        Checks = checks;
        if (set is null)
        {
            UnknownVersion = true;
            Refuse($"{problem} (this MeitouClient version's search differs from the ones the layer was proven on)");
            return;
        }
        MethodInfo Of(TargetSpec s) => Targets.Method(checks.First(c => c.Spec == s));
        var (access, why) = Access.Build(Of(set.FindCorridor), Of(set.Search), set.HitLimit);
        if (access is null)
        {
            Refuse(why!);
            return;
        }
        s_access = access;
        s_exact = Of(set.Exact);
        (s_expand, s_relax, s_cross) = (Of(set.Expand), Of(set.Relax), Of(set.TryCross));
        try
        {
            harmony.Patch(Of(set.Expand), transpiler: Hook(nameof(ExpandTranspiler)));
            harmony.Patch(Of(set.Relax), transpiler: Hook(nameof(RelaxTranspiler)));
            harmony.Patch(Of(set.TryCross), transpiler: Hook(nameof(CrossTranspiler)));
            harmony.Patch(Of(set.FindCorridor), prefix: Hook(nameof(CorridorPrefix), Priority.First + 100), postfix: Hook(nameof(CorridorPostfix), Priority.Normal));
            harmony.Patch(Of(set.Search), postfix: Hook(nameof(SearchPostfix), Priority.Normal));
            harmony.Patch(Of(set.Answer), prefix: Hook(nameof(AnswerPrefix)), finalizer: Hook(nameof(AnswerFinalizer)));
            foreach (var road in new[] { set.LongRoute }.Concat(set.Roads))
                harmony.Patch(Of(road), prefix: Hook(nameof(LongPrefix)), finalizer: Hook(nameof(LongFinalizer)));
            harmony.Patch(s_exact, prefix: Hook(nameof(ExactPrefix)), postfix: Hook(nameof(ExactPostfix), Priority.Low));
        }
        catch (Exception e)
        {
            // Patches already made stay, but with the layer off each one gives the game's value (no search has a hazard state).
            Refuse($"a patch failed: {e.GetType().Name}: {e.Message}");
            return;
        }
        Set = set;
        (s_state, s_why) = (GuardState.Active, null);
        s_on = true;
        s_log($"hazard layer: installed (target set for MeitouClient {set.Versions}: {checks.Count} targets checked, {checks.Count(c => c.Spec.Patched)} patched); "
            + "it acts when the world's hazard tuning switches it on.");
    }

    static HarmonyMethod Hook(string name, int priority = Priority.Normal) =>
        new(typeof(HazardLayer).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!) { priority = priority };

    static void Refuse(string why)
    {
        Set = null;
        (s_state, s_why) = (GuardState.Refused, why);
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
        (s_state, s_why) = (GuardState.Faulted, $"{n} faults, the last in {where}: {e.GetType().Name}");
    }

    internal static void ResetForTests()
    {
        s_faults = 0;
        s_faultLogged = 0;
        if (Set is not null)
        {
            s_on = true;
            (s_state, s_why) = (GuardState.Active, null);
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

    static void AnswerPrefix(PathService __instance, PathRequest __0, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(AnswerPrefix));
        t_context = null;
        t_search = null;
        if (!s_on) return;
        try
        {
            if (!s_worlds.TryGetValue(__instance, out var h) || h.Snapshot is not { Settings.On: true } s) return;
            Interlocked.Increment(ref s_requests);
            t_context = ContextFor(s, __0.Character, __0.From, __0.To, count: true);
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

    static void CorridorPrefix(Vector3 __1, Vector3 __3, NavAgent __4, bool __5, long __7, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(CorridorPrefix));
        t_search = null;
        t_iterations = -1;
        t_met = false;
        SearchMemo.ClearLastHit();
        if ((t_context ?? LabContext) is not { } c || !s_on) return;
        try
        {
            Interlocked.Increment(ref s_searches);
            if (t_long > 0)
            {
                Interlocked.Increment(ref s_skipLong);
                return;
            }
            if (__5 && !NoFallback)
            {
                Interlocked.Increment(ref s_skipNearest);
                return;
            }
            if (t_suppress > 0 || __4 is null || __4.DoorsClosed || __7 != 0) return;
            t_search = Decide(c, __1, __3);
            if (t_search is null)
            {
                Interlocked.Increment(ref s_skipPre);
                return;
            }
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

    static void SearchPostfix(object __result, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(SearchPostfix));
        if (t_search is null || s_access is not { } a) return;
        try
        {
            t_iterations = a.Iterations(__result);
        }
        catch (Exception e)
        {
            Fault("the iteration reader", e);
        }
    }

    /// <summary>
    /// After a touched corridor search: whether the iteration limit cut it short. The search ran: its own iteration count (Search's loop stops at
    /// MaxIterations + 1, on every version). A memo hit (no search ran): the remembered search's count (the memo key holds the hazard state, so it
    /// was a search under the same costs). Skipped by the region guard (neither): the goal is proven out of reach at any cost, not a limit cut.
    /// </summary>
    static void CorridorPostfix(NavQuery.Corridor? __result, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(CorridorPostfix));
        if (t_search is null) return;
        try
        {
            int iterations = t_iterations;
            if (iterations < 0 && SearchMemo.LastHit is { } hit)
            {
                iterations = hit.Iterations;
                Interlocked.Increment(ref s_memoKeyed);
            }
            if (iterations > MaxIterations)
            {
                t_exactCut = true;
                Interlocked.Increment(ref s_limitCuts);
            }
            if (t_met && __result is not null) Interlocked.Increment(ref s_detours);
        }
        catch (Exception e)
        {
            Fault("the limit-cut check", e);
        }
    }

    /// <summary>Whether the last corridor search on this thread was touched and cut short by the limit (the tests' view of the detection).</summary>
    internal static bool LastCut => t_search is not null && (t_iterations > MaxIterations || t_iterations < 0 && SearchMemo.LastHit?.Iterations > MaxIterations);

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

    // ---- the fallback: the layer never decides whether a path is found ----

    static void ExactPrefix(MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(ExactPrefix));
        if (t_suppress == 0) t_exactCut = false;
    }

    static void ExactPostfix(object? __instance, ref PathResult __result, object[] __args, MethodBase __originalMethod)
    {
        Ran(__originalMethod, nameof(ExactPostfix));
        if (__result.Found || !t_exactCut || t_suppress > 0 || s_exact is null || NoFallback) return;
        t_exactCut = false;
        Interlocked.Increment(ref s_fallbackRuns);
        t_suppress++;
        try
        {
            __result = (PathResult)s_exact.Invoke(__instance, __args)!;
            if (__result.Found) Interlocked.Increment(ref s_fallbackFound);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            Fault("the fallback's exact search", e.InnerException);
        }
        catch (Exception e)
        {
            Fault("the fallback's exact search", e);
        }
        finally
        {
            t_suppress--;
        }
    }

    // ---- transpilers: exactly one call each, else the patch fails and the layer is refused ----

    static IEnumerable<CodeInstruction> ExpandTranspiler(IEnumerable<CodeInstruction> code) =>
        After(code, AccessTools.Method(typeof(NavQuery), "Factor"), "Expand",
            [new(OpCodes.Ldarg_3), new(OpCodes.Ldarg_S, (byte)4), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleExpand))]);

    static IEnumerable<CodeInstruction> RelaxTranspiler(IEnumerable<CodeInstruction> code) =>
        After(code, AccessTools.Method(typeof(NavQuery), "Factor"), "Relax",
            [new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_S, (byte)5), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleRelax))]);

    static IEnumerable<CodeInstruction> CrossTranspiler(IEnumerable<CodeInstruction> code) =>
        After(code, AccessTools.Method(typeof(NavQuery), "TravelFactor"), "TryCross",
            [new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1), CodeInstruction.Call(typeof(HazardLayer), nameof(ScaleCross))]);

    static IEnumerable<CodeInstruction> After(IEnumerable<CodeInstruction> code, MethodInfo target, string where, CodeInstruction[] add)
    {
        var list = code.ToList();
        int at = -1, found = 0;
        for (int i = 0; i < list.Count; i++)
            if (list[i].Calls(target))
            {
                found++;
                at = i;
            }
        if (found != 1) throw new InvalidOperationException($"{where}: {found} calls to {target.Name}, expected exactly 1");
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

    static float ScaleRelax(float factor, NavQuery q, NavRef to)
    {
        if (CountHooks) Ran(s_relax, "Scale");
        if (t_search is not { } k) return factor;
        try
        {
            return Final(k, factor, q.World.Mesh(to.Zone), to.Polygon);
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
