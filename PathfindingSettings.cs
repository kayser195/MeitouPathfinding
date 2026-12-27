using Meitou.Modding;

namespace MeitouPathfinding;

/// <summary>
/// The mod's settings on the Settings screen's Mods page (docs/modding.md "Settings"). The body settings are read once, by the data pass at the
/// game's start, and say "next start"; the route settings act at once through <see cref="Routes.RouteSystem"/>. The "In force" rows show what
/// the running game uses; typing in them changes nothing.
/// </summary>
public sealed class PathfindingSettings
{
    /// <summary>
    /// The sub-group of the race settings read at the game's start.
    /// </summary>
    const string Bodies = "Bodies (next start)";

    /// <summary>
    /// The sub-group of the settings that act at once.
    /// </summary>
    const string Routes = "Routes (live)";

    /// <summary>
    /// The sub-group of the read-only rows.
    /// </summary>
    const string InForce = "In force";

    /// <summary>
    /// The sub-group of the engine guards (1.2.0), read when the game starts.
    /// </summary>
    const string Engine = "Engine guards";

    /// <summary>
    /// The sub-group of the engine guards' read-only counters.
    /// </summary>
    const string SoFar = "Engine guards and walker fixes: so far";

    /// <summary>
    /// The sub-group of the walker fixes (1.3.0), which act at once.
    /// </summary>
    const string WalkerFixes = "Walker fixes (live, NPCs only)";

    /// <summary>
    /// The sub-group of the hazard layer (2.1.0), which acts at once (the host's settings, sent as the hazard-tuning command).
    /// </summary>
    const string Hazards = "Hostile towns and acid water (live, NPCs only)";

    /// <summary>
    /// The settings read only by the data pass at the game's start; a change of one is told to take effect after a restart.
    /// </summary>
    public static readonly IReadOnlySet<string> RestartOnly = new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(TuneBodies), nameof(HullFootprintScale), nameof(ScaleBySize), nameof(Acceleration), nameof(FixPlaceholderRaces),
        nameof(SkipHopelessSearches), nameof(RememberRepeatedRequests),
    };

    /// <summary>
    /// The layout of the saved settings this version writes (<see cref="SettingsLayout"/>): 2 since 1.1.0, when the human footprint gave way to
    /// the wide-race scale and the water lift got its threshold; 3 since 1.3.0, when the walker fixes joined the profiles; 4 since 2.0.0, when the
    /// presets became the mod's own (the footprint scale applies to the half-hull rule, and the water value moved to a new key with a new default).
    /// 5 since 2.1.0, when the hostile-town and acid-water settings joined the profiles. A file without it is from 1.0.0 and is carried over
    /// (<see cref="SavedSettings.Upgrades"/>), as are layout 2, 3 and 4 files.
    /// </summary>
    public const int CurrentLayout = 5;

    /// <summary>
    /// The profile; choosing one sets the governed settings below.
    /// </summary>
    [Setting("Pathfinding profile", Hint = "VanillaSafe: the base game's values. Balanced: moderate values, sized per race. Aggressive: the "
        + "strongest values, sized per race. Only races wider than 4.5 get a smaller footprint, never below 4.5. Changing a governed setting makes it Custom. "
        + "Ctrl+Shift+N steps through them.")]
    public PathProfile Profile { get; set; } = PathProfile.Balanced;

    /// <summary>
    /// Whether the data pass changes the races' footprint and acceleration.
    /// </summary>
    [Setting("Tune race footprints and acceleration (next start)", Hint = "Races wider than 4.5 whose path footprint is wider than their body "
        + "(Bonedogs, Beak Things, Cage Beasts, Skimmers) get a smaller one, never below 4.5, so they detour less; humans and smaller races keep "
        + "theirs. Quicker acceleration makes characters reach their speed sooner and stop on their spot. Every race, vanilla or modded. Takes "
        + "effect after a restart.",
        SubGroup = Bodies, Header = true)]
    public bool TuneBodies { get; set; } = true;

    /// <summary>
    /// The factor the body footprint of a race wider than <see cref="Bodies.RaceRule.WideFrom"/> (the smaller of its footprint and half its hull
    /// width) is multiplied by when <see cref="ScaleBySize"/> is on (never below <see cref="Bodies.RaceRule.WideFrom"/>, never above its own). 2.0.0;
    /// the step holds every value 1.x could save.
    /// </summary>
    [Setting("Wide race footprint scale (next start)", Hint = "A race wider than 4.5 gets the smaller of its footprint and half its hull width "
        + "(its body), times this, never below 4.5 and never wider than its own: Balanced 1 (a Bonedog 10 to 5, a Beak Thing 16 to 9, a "
        + "Leviathan 40 to 37.5), Aggressive 0.9 (to 4.5, 8.1 and 33.75). Races no wider than their body (Garru, bulls, crabs) keep theirs at 1.",
        Min = 0.5, Max = 1, Step = 0.0125, SubGroup = Bodies, VisibleWhen = nameof(TuneBodies))]
    public float HullFootprintScale { get; set; } = 1f;

    /// <summary>
    /// Retired in 2.0.0: 1.x's footprint scale (times the race's own footprint, default 0.8125). Kept as a hidden setting so a 1.x settings file
    /// reads as 1.x wrote it (a default is not kept in the file); <see cref="SavedSettings.Upgrades"/> moves a Custom value to
    /// <see cref="HullFootprintScale"/>.
    /// </summary>
    [Setting("Wide race footprint scale, 1.x (retired)", Hint = "No longer used: 2.0.0 scales the body footprint.", Min = 0.5, Max = 1,
        Step = 0.0625, SubGroup = Bodies, VisibleWhen = nameof(Retired))]
    public float WideFootprintScale { get; set; } = 0.8125f;

    /// <summary>
    /// Retired in 1.1.0 (humans keep their footprint now); kept as a hidden setting so a 1.0.0 settings file still loads into it, and
    /// <see cref="SavedSettings.Upgrade"/> turns it into <see cref="WideFootprintScale"/> (its value over the human's 4).
    /// </summary>
    [Setting("Human footprint radius (retired)", Hint = "No longer used: humans keep their footprint.", Min = 1.5, Max = 6, Step = 0.25,
        SubGroup = Bodies, VisibleWhen = nameof(Retired))]
    public float HumanFootprint { get; set; } = 3.25f;

    /// <summary>
    /// The layout of the saved settings (<see cref="CurrentLayout"/>; 0 in a 1.0.0 file, which never had it). Hidden.
    /// </summary>
    [Setting("Settings layout", Hint = "Internal: which version wrote these settings.", Min = 0, Max = 100, SubGroup = Bodies,
        VisibleWhen = nameof(Retired))]
    public int SettingsLayout { get; set; }

    /// <summary>
    /// Always false: hides the retired and internal settings on the page.
    /// </summary>
    public bool Retired => false;

    /// <summary>
    /// Whether races that hold the placeholder values (footprint, acceleration, water avoidance and hull all 3) and that no base-game file defines
    /// get the human's acceleration. Independent of the profile.
    /// </summary>
    [Setting("Fix placeholder race values (next start)", Hint = "Some modded races hold 3 for footprint, acceleration, water avoidance and hull "
        + "size, so they start and stop very slowly (acceleration 3; a human has 20). This gives those races acceleration 20 and changes "
        + "nothing else. Base-game races are never touched (Leviathan and Big-Bones keep 3 on purpose). Applies in every profile, VanillaSafe "
        + "too. Takes effect after a restart.", SubGroup = Bodies)]
    public bool FixPlaceholderRaces { get; set; } = true;

    /// <summary>
    /// Whether larger races keep their size relative to a human (footprint in proportion, acceleration divided by the size), instead of the flat
    /// human values for every race.
    /// </summary>
    [Setting("Scale by race size (next start)", Hint = "On: a wide race's footprint follows its body (a Beak Thing 16 to 9 in Balanced) and it "
        + "gets the acceleration target divided by its size. Off: every wide race gets 4.5 and every race the full acceleration target; "
        + "water-loving races (any negative water avoidance: fishmen, crabs, raptors, turtles, leviathans) are left alone.", SubGroup = Bodies,
        VisibleWhen = nameof(TuneBodies))]
    public bool ScaleBySize { get; set; } = true;

    /// <summary>
    /// The least <c>pathfind acceleration</c> a human-sized race gets (never lowered).
    /// </summary>
    [Setting("Acceleration at least (next start)", Hint = "RACE pathfind acceleration: humans 20, Garru and bulls 4. Balanced 24 and "
        + "Aggressive 30 are a tuning choice: 0.5 s and 0.4 s from standing to the top run speed (12 / acceleration seconds). Races already "
        + "quicker keep their value.", Min = 10, Max = 60, Step = 1, SubGroup = Bodies,
        VisibleWhen = nameof(TuneBodies))]
    public float Acceleration { get; set; } = 24;

    /// <summary>
    /// Whether land races' paths avoid water more than the race's data says.
    /// </summary>
    [Setting("Raise water avoidance", Hint = "Raises how much a path through water costs, so characters walk round lakes and rivers instead of "
        + "wading in. MeitouClient already keeps paths from swimming where walking round is quicker; this adds a preference on top. Water-loving "
        + "races (any negative water avoidance in the data: fishmen, crabs, raptors, turtles, leviathans) keep their own value. Acts at once.",
        SubGroup = Routes, Header = true)]
    public bool AvoidHazards { get; set; } = true;

    /// <summary>
    /// The <c>water avoidance</c> a lifted land race's paths use (2.0.0: a new key, so a 1.x file's value, whose default was 9, still reads as it was).
    /// </summary>
    [Setting("Water avoidance", Hint = "RACE water avoidance: Greenlanders 6, Shek 10. Balanced 6: no land race avoids water less than a "
        + "Greenlander. Aggressive 10: none less than a Shek. The player's own characters count half, as in the base game.", Min = 0, Max = 40,
        Step = 1, SubGroup = Routes, VisibleWhen = nameof(AvoidHazards))]
    public float WaterAvoidance { get; set; } = 6;

    /// <summary>
    /// Retired in 2.0.0: 1.x's water value (default 9), kept hidden so a 1.x file reads as written; <see cref="SavedSettings.Upgrades"/> moves a
    /// Custom value to <see cref="WaterAvoidance"/>.
    /// </summary>
    [Setting("Water avoidance, 1.x (retired)", Hint = "No longer used: see Water avoidance.", Min = 0, Max = 40, Step = 1, SubGroup = Routes,
        VisibleWhen = nameof(Retired))]
    public float HazardAvoidance { get; set; } = 9;

    /// <summary>
    /// Only races whose own <c>water avoidance</c> is under this are lifted to <see cref="HazardAvoidance"/>.
    /// </summary>
    [Setting("Only races with water avoidance under", Hint = "Balanced 6: only races that barely avoid water (hivers 5, Scorchlanders 4) are "
        + "lifted; Greenlanders (6) and Shek (10) keep theirs. Aggressive 10: every land race under 10 (Greenlanders too); Shek keep theirs.",
        Min = 0, Max = 40, Step = 1,
        SubGroup = Routes, VisibleWhen = nameof(AvoidHazards))]
    public float HazardLiftBelow { get; set; } = 6;

    /// <summary>
    /// Whether the player's characters use <see cref="RoadPreference"/> instead of their faction's.
    /// </summary>
    [Setting("Set the player's road preference", Hint = "How readily the player's squads take the roads on long trips. Off: the faction's own "
        + "(Nameless 0.3). Acts at once.", SubGroup = Routes)]
    public bool PlayerRoads { get; set; }

    /// <summary>
    /// The road preference of the player's characters while <see cref="PlayerRoads"/> is on.
    /// </summary>
    [Setting("Player road preference", Hint = "0 never takes the roads, 1 always where they lead. The base game's Nameless 0.3. No profile "
        + "sets it.", Min = 0,
        Max = 1, Step = 0.02, SubGroup = Routes, VisibleWhen = nameof(PlayerRoads))]
    public float RoadPreference { get; set; } = 0.3f;

    /// <summary>
    /// Whether the region guard is installed at the game's start (<see cref="MeitouPathfinding.Engine.EngineGuards"/>): an exact path search whose
    /// goal is proven out of the walker's reach is skipped. No profile governs it; it changes no answer.
    /// </summary>
    [Setting("Skip hopeless searches (next start)", Hint = "Skips a path search that cannot succeed: the goal lies outside the area the walker "
        + "can reach at its size (a nook or sliver narrower than its body), proven from region labels made in the background. The game would "
        + "search every polygon it can reach (up to 100,000, a tenth of a second each) and find nothing; the answer is the same, only sooner. "
        + "Every player in multiplayer needs the mod (the game checks that mods match). Takes effect after a restart.", SubGroup = Engine,
        Header = true)]
    public bool SkipHopelessSearches { get; set; } = true;

    /// <summary>
    /// Whether the search memo is installed at the game's start: a costly search asked again with exactly the same inputs on the same navmesh and
    /// door state gets the remembered outcome. No profile governs it; it changes no answer.
    /// </summary>
    [Setting("Remember repeated requests (next start)", Hint = "Remembers costly path searches (1,000 polygons and more) by everything they "
        + "read: the same walker size and costs, the same start and goal points, the same navmesh and door state. Asked again, the remembered "
        + "result is given instead of searching again; any navmesh change or door opened or closed forgets them all. Bounded memory (512 "
        + "searches). The answer is the same, only sooner. Takes effect after a restart.", SubGroup = Engine)]
    public bool RememberRepeatedRequests { get; set; } = true;

    /// <summary>
    /// Whether an NPC that got no path waits longer before its next walk (1.3.0; <see cref="Engine.Walkers"/>).
    /// </summary>
    [Setting("Back off after unreachable answers", Hint = "An NPC whose walk found no path (a goal behind a shut gate, an island) waits "
        + "2 s before asking again as in the base game, then 4, 8, 16, 32 and at most 60 s for each further no-path while it stays where it is. "
        + "Repeated Provisional answers for the same walk (a search that stopped at its limit) count too, from the second on. A full path "
        + "found, any door opened or shut, or a move ends the wait, so a gate that opens is answered at once. Player characters never "
        + "wait. Changes NPC behaviour. Acts at once.", SubGroup = WalkerFixes, Header = true)]
    public bool BackOffUnreachable { get; set; } = true;

    /// <summary>
    /// Whether an NPC stuck off the navmesh at the block limit is put back on its path (1.3.0).
    /// </summary>
    [Setting("Recover walkers stuck off the navmesh", Hint = "An NPC whose walk is blocked so often that the game would give it up, standing on "
        + "something with no navmesh (more than 6 above or below it), is put back on the last waypoint it passed that is on the navmesh (at most "
        + "30 away) and asks again; on the navmesh, when it can reach the waypoint before but not its next one, it steps back to that one. At "
        + "most once a minute per walker; never a player character. Changes NPC behaviour. Acts at once.", SubGroup = WalkerFixes)]
    public bool RecoverOffMesh { get; set; } = true;

    /// <summary>
    /// Whether a long NPC step is tested in short pieces (1.3.0).
    /// </summary>
    [Setting("Test long steps in pieces", Hint = "Characters far from the camera move in long steps. The game tests a step only where it ends, "
        + "so on a steep stair a step that ends below the stair is refused and the walker stops. This walks a step longer than 5 in pieces of 3, as a walker at normal speed steps, and "
        + "takes it when every piece stands. NPCs only. Changes NPC behaviour. Acts at once.", SubGroup = WalkerFixes)]
    public bool LongStepsInPieces { get; set; } = true;

    /// <summary>
    /// Whether the movement wall test takes walls only from an NPC's own floor (1.3.0).
    /// </summary>
    [Setting("Walls from the walker's own floor only", Hint = "The game's wall test takes walls up to 16 above or below a walker, so in a "
        + "building whose floors are closer than that a wall of the floor below can hold a walker in place. This leaves out a wall whose height "
        + "is nearer another floor than the walker's own (floors within 1.5 of its own count as its own). One floor, or floors 32 or more apart: "
        + "unchanged. 1.3.3: also leaves out an edge where the floor goes on across it at the same height (a seam between two navmesh "
        + "pieces that were never joined, as in some modded buildings). NPCs only. Changes NPC behaviour. Acts at once.",
        SubGroup = WalkerFixes)]
    public bool WallFloorBand { get; set; } = true;

    /// <summary>
    /// Whether NPC paths avoid the town sites of factions hostile to them (2.1.0, <see cref="Engine.HazardLayer"/>).
    /// </summary>
    [Setting("Avoid hostile towns", Hint = "NPC paths go round the placed towns, villages, outposts, slave camps, military bases and prisons of "
        + "factions hostile to them (either side's relation -30 or below), when a way round costs less than the higher cost inside. Never "
        + "forbidden: when the only way leads through, they still go. A town holding the walk's start or goal costs nothing extra for that walk. "
        + "Not spawned camps or nests. Player characters, their squads and faction, and animals are never touched. Acts at once; in "
        + "multiplayer the host's settings apply.", SubGroup = Hazards, Header = true)]
    public bool AvoidHostileTowns { get; set; } = true;

    /// <summary>
    /// The cost factor inside a hostile town site.
    /// </summary>
    [Setting("Hostile town cost", Hint = "How many times the normal cost a path pays inside a hostile town. Balanced 3, Aggressive 5.",
        Min = 1, Max = 10, Step = 0.5, SubGroup = Hazards, VisibleWhen = nameof(AvoidHostileTowns))]
    public float HostileTownFactor { get; set; } = 3;

    /// <summary>
    /// Whether NPC paths avoid deep water in acidic-water regions (2.1.0).
    /// </summary>
    [Setting("Avoid acid water", Hint = "NPC paths pay more for deep water in the regions whose water is acidic (the game's region data), so "
        + "they swim it only when a way round costs more. Races immune to acid (hive drones, fishmen) are left alone. Not acid ground or acid "
        + "rain. Acts at once.", SubGroup = Hazards)]
    public bool AvoidAcidWater { get; set; } = true;

    /// <summary>
    /// The cost factor of acidic deep water, times the walker's own water cost.
    /// </summary>
    [Setting("Acid water cost", Hint = "How many times its own water cost a walker pays in acidic deep water. 3 in Balanced and Aggressive.",
        Min = 1, Max = 10, Step = 0.5, SubGroup = Hazards, VisibleWhen = nameof(AvoidAcidWater))]
    public float AcidWaterFactor { get; set; } = 3;

    /// <summary>
    /// The cap on a hazard polygon's whole cost factor (0: none).
    /// </summary>
    [Setting("Hazard cost cap", Hint = "The highest cost per unit a hostile town or acid water reaches, the walker's own costs included (never "
        + "below them). 25 keeps water-shy walkers' searches within the game's search limit. 0: no cap.", Min = 0, Max = 100, Step = 1,
        SubGroup = Hazards)]
    public float HazardCostCap { get; set; } = 25;

    /// <summary>
    /// How far from the straight line between start and goal a hazard is looked for.
    /// </summary>
    [Setting("Hazard search margin", Hint = "A walk counts a hostile town or acid water only when it lies within this distance of the straight "
        + "line from start to goal, so walks nowhere near one cost nothing extra to search.", Min = 250, Max = 5000, Step = 50, SubGroup = Hazards)]
    public float HazardMargin { get; set; } = 1000;

    /// <summary>
    /// Whether towns of player factions (placed and player-built) count as hostile sites for NPCs hostile to them.
    /// </summary>
    [Setting("Player towns count as hostile towns", Hint = "Off by default: NPCs walk to and through the player's outposts as in the base game. "
        + "On: NPCs of factions hostile to a player faction also go round its towns and outposts.", SubGroup = Hazards)]
    public bool PlayerOutpostsHostile { get; set; }

    /// <summary>
    /// The hazard layer's state and counters; read-only.
    /// </summary>
    [Setting("Hostile towns and acid water so far", Hint = "The layer's state as the world uses it; NPC searches it touched (and their share), "
        + "searches that met a higher cost and found a way (detours), exact searches run again at the game's costs after the search limit cut "
        + "a costed one short, how many of those found the way (a false Unreachable prevented), and faults (read-only).", SubGroup = Hazards,
        MaxLength = 300)]
    public string HazardRow
    {
        get => Shown.Hazards;
        set { }
    }

    /// <summary>
    /// The region guard's counters; read-only.
    /// </summary>
    [Setting("Searches skipped", Hint = "Hopeless searches skipped this session, the polygons they would have expanded (an estimate: the "
        + "walker's region, at most the limit), and how many would have run to the 100,000 limit (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string EngineSkipped
    {
        get => Shown.Skipped;
        set { }
    }

    /// <summary>
    /// The memo's counters; read-only.
    /// </summary>
    [Setting("Repeated searches remembered", Hint = "Searches answered from the memo this session and the polygons they would have expanded "
        + "(read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string EngineRemembered
    {
        get => Shown.Remembered;
        set { }
    }

    /// <summary>
    /// The labelling's counters; read-only.
    /// </summary>
    [Setting("Region labels", Hint = "Zone meshes labelled in the background and the time it took (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string EngineLabels
    {
        get => Shown.Labels;
        set { }
    }

    /// <summary>
    /// Whether each guard runs, and its faults; read-only.
    /// </summary>
    [Setting("Guards", Hint = "Whether each guard is active, and faults caught in their code (3 turn them off for the session). After a MeitouClient "
        + "update that changes the path search the guards stay on and check some of their answers against the game's own; one is off only when "
        + "something it needs is gone or an answer was wrong (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string EngineState
    {
        get => Shown.Engine;
        set { }
    }

    /// <summary>
    /// Whether the walker fixes' world side runs (1.3.1: beside the guards' rows, so it shows whenever they do); read-only.
    /// </summary>
    [Setting("Walker fixes so far", Hint = "Whether the walker fixes' system runs in the world, and how many of the four fixes the world uses (the "
        + "host's switches, sent to the world; read-only). The four rows below: each fix's switch, how often it acted since the game started and "
        + "faults caught in its code.", SubGroup = SoFar, MaxLength = 300)]
    public string WalkersInForce
    {
        get => Shown.Walkers;
        set { }
    }

    /// <summary>
    /// The back-off's state and counters; read-only.
    /// </summary>
    [Setting("Back-off so far", Hint = "The switch as the world uses it; no-path and repeated Provisional answers that made an NPC wait, the walk "
        + "asks held, and faults (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string WalkerBackOffRow
    {
        get => Shown.BackOff;
        set { }
    }

    /// <summary>
    /// The back-off's follower part (1.3.2): its counters; read-only.
    /// </summary>
    [Setting("Back-off for followers so far", Hint = "Under the back-off switch (1.3.2): NPC followers that got no path, or the same "
        + "Provisional answer again, and waited longer before their next path ask; asks held; runs ended early because the follower, its slot or "
        + "its leader moved, the leader changed or a door changed (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string WalkerFollowersRow
    {
        get => Shown.Followers;
        set { }
    }

    /// <summary>
    /// The off-mesh recovery's state and counters; read-only.
    /// </summary>
    [Setting("Off-mesh recovery so far", Hint = "The switch as the world uses it; walkers put back on the navmesh (from off it, or from just "
        + "beside it: 1.3.2), path cursors stepped back, and faults (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string WalkerRecoverRow
    {
        get => Shown.Recover;
        set { }
    }

    /// <summary>
    /// The long steps' state and counters; read-only.
    /// </summary>
    [Setting("Long steps so far", Hint = "The switch as the world uses it; long steps taken in pieces, and faults (read-only).", SubGroup = SoFar,
        MaxLength = 300)]
    public string WalkerLongStepsRow
    {
        get => Shown.LongSteps;
        set { }
    }

    /// <summary>
    /// The floor band's state and counters; read-only.
    /// </summary>
    [Setting("Wall floor band so far", Hint = "The switch as the world uses it; wall tests that left out a wall of another floor, walls left out "
        + "because the floor goes on across them at the same height (seams: 1.3.3), and faults (read-only).", SubGroup = SoFar, MaxLength = 300)]
    public string WalkerFloorBandRow
    {
        get => Shown.FloorBand;
        set { }
    }

    /// <summary>
    /// What the races got at this start, and what the next start will give them when that differs; read-only.
    /// </summary>
    [Setting("Races now", Hint = "What the data pass gave the races at this start (read-only).", SubGroup = InForce, MaxLength = 300)]
    public string RacesInForce
    {
        get => Shown.Races;
        set { }
    }

    /// <summary>
    /// What the running world's routes use; read-only.
    /// </summary>
    [Setting("Routes now", Hint = "What the running world's paths use (read-only).", SubGroup = InForce, MaxLength = 300)]
    public string RoutesInForce
    {
        get => Shown.Routes;
        set { }
    }

    /// <summary>
    /// The button that shows the rows above on the notice line and in the log.
    /// </summary>
    [Setting("Show what is in force", Button = "Show", SubGroup = InForce)]
    public Action ShowInForce => () => Shown.Show?.Invoke();

    /// <summary>
    /// The texts of the read-only rows and the button's action, set by the mod.
    /// </summary>
    internal InForceTexts Shown { get; } = new();
}

/// <summary>
/// The texts the "In force" rows show and the action of their button; replaced whole, so the page reads them from any thread.
/// </summary>
sealed class InForceTexts
{
    /// <summary>
    /// The "Races now" text.
    /// </summary>
    public string Races { get; set; } = "not applied: the game's data pass did not run";

    /// <summary>
    /// The "Routes now" text.
    /// </summary>
    public string Routes { get; set; } = "waiting for a world";

    /// <summary>
    /// The button's action.
    /// </summary>
    public Action? Show { get; set; }

    /// <summary>
    /// The "Searches skipped" text.
    /// </summary>
    public string Skipped { get; set; } = "none yet";

    /// <summary>
    /// The "Repeated searches remembered" text.
    /// </summary>
    public string Remembered { get; set; } = "none yet";

    /// <summary>
    /// The "Region labels" text.
    /// </summary>
    public string Labels { get; set; } = "none yet";

    /// <summary>
    /// The "Guards" text.
    /// </summary>
    public string Engine { get; set; } = "not installed";

    /// <summary>
    /// The "Walker fixes so far" text: whether the walkers system runs.
    /// </summary>
    public string Walkers { get; set; } = "waiting for a world";

    /// <summary>The "Back-off so far" text.</summary>
    public string BackOff { get; set; } = "waiting for a world";

    /// <summary>The "Back-off for followers so far" text (1.3.2).</summary>
    public string Followers { get; set; } = "waiting for a world";

    /// <summary>The "Off-mesh recovery so far" text.</summary>
    public string Recover { get; set; } = "waiting for a world";

    /// <summary>The "Long steps so far" text.</summary>
    public string LongSteps { get; set; } = "waiting for a world";

    /// <summary>The "Wall floor band so far" text.</summary>
    public string FloorBand { get; set; } = "waiting for a world";

    /// <summary>The "Hostile towns and acid water so far" text (2.1.0).</summary>
    public string Hazards { get; set; } = "waiting for a world";
}
