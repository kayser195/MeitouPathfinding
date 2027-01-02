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
    /// The sub-group of the path fixes' and the hazard layer's read-only counters.
    /// </summary>
    const string SoFar = "So far";

    /// <summary>
    /// The sub-group of the path fixes (3.0.0), which act at once.
    /// </summary>
    const string PathFixes = "Paths and walking (live, everyone)";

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
    };

    /// <summary>
    /// The layout of the saved settings this version writes (<see cref="SettingsLayout"/>): 2 since 1.1.0, when the human footprint gave way to
    /// the wide-race scale and the water lift got its threshold; 3 since 1.3.0, when the walker fixes joined the profiles; 4 since 2.0.0, when the
    /// presets became the mod's own (the footprint scale applies to the half-hull rule, and the water value moved to a new key with a new default).
    /// 5 since 2.1.0, when the hostile-town and acid-water settings joined the profiles; 6 since 3.0.0, when the path fixes did and the
    /// walker fixes went. A file without it is from 1.0.0 and is carried over (<see cref="SavedSettings.Upgrades"/>), as is every older layout.
    /// </summary>
    public const int CurrentLayout = 7;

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
    /// A long trip is planned on a map of the ground alone, so characters far from a pier you built swam beside it (3.0.0, <see cref="Engine.PathFix.Piers"/>).
    /// </summary>
    [Setting("Far routes use your piers and bridges", Hint = "A long trip is planned on a map of the ground alone, so characters far from a pier you built swam beside it. This adds "
        + "your walkable buildings over water (piers, bridges, modded ones too) to that map, and they take one when it is the "
        + "better way. Acts at once.",
        SubGroup = PathFixes, Header = true)]
    public bool PiersOnFarRoutes { get; set; } = true;

    /// <summary>
    /// On stairs, ramps and piers the game can put a walker on the floor above or below its path, let it step off an edge, or hold it at a wall of another floor (3.0.0, <see cref="Engine.PathFix.Floors"/>).
    /// </summary>
    [Setting("Keep to the path's floor", Hint = "On stairs, ramps and piers the game can put a walker on the floor above or below its path, let it step off an edge, or "
        + "hold it at a wall of another floor. This keeps it on the floor its path is on. Acts at once.",
        SubGroup = PathFixes)]
    public bool KeepToPathFloor { get; set; } = true;

    /// <summary>
    /// A long route by road points can go out to one and come back the same way (3.0.0, <see cref="Engine.PathFix.Loops"/>).
    /// </summary>
    [Setting("No loops in long routes", Hint = "A long route by road points can go out to one and come back the same way. This leaves such a loop out where the way is "
        + "clear. Acts at once.",
        SubGroup = PathFixes)]
    public bool CutRouteLoops { get; set; } = true;

    /// <summary>
    /// A walker that cut a corner and gets nowhere at the wall goes back to the corner and round it (3.0.0, <see cref="Engine.PathFix.Corners"/>).
    /// </summary>
    [Setting("Free walkers rubbing at walls", Hint = "A walker that cut a corner and gets nowhere at the wall goes back to the corner and round it. One that stands beside "
        + "the start of its path (in the water at a pier's edge) steps over onto it. Acts at once.",
        SubGroup = PathFixes)]
    public bool FreeAtWalls { get; set; } = true;

    /// <summary>
    /// A walker held on a slope too steep to walk follows the ground to the nearest firm ground (3.0.0, <see cref="Engine.PathFix.Slopes"/>).
    /// </summary>
    [Setting("Walk down from steep ground", Hint = "A walker held on a slope too steep to walk follows the ground to the nearest firm ground. Rarely "
        + "needed. Acts at once.",
        SubGroup = PathFixes)]
    public bool DownSteepGround { get; set; } = true;

    /// <summary>
    /// A follower far behind asks for a new path only when the one it follows has moved by a share of the way left, not every 2 metres (3.0.0, <see cref="Engine.PathFix.Followers"/>).
    /// </summary>
    [Setting("Followers ask for paths less often", Hint = "A follower far behind asks for a new path only when the one it follows has moved by a share of the way left, not every "
        + "2 metres. Saves the game work; the group walks as before. Acts at once.",
        SubGroup = PathFixes)]
    public bool FollowersAskLess { get; set; } = true;

    /// <summary>
    /// Small kinks in a path, as on a pier whose pieces stand a little out of line, are walked straight where nothing stands between (3.0.0, <see cref="Engine.PathFix.Straight"/>).
    /// </summary>
    [Setting("Straighter walking", Hint = "Small kinks in a path, as on a pier whose pieces stand a little out of line, are walked straight where nothing stands "
        + "between. Acts at once.",
        SubGroup = PathFixes)]
    public bool StraighterPaths { get; set; } = true;

    /// <summary>
    /// A path's corners keep farther from walls and drops where there is room, as on stairs (3.1.0, <see cref="Engine.PathFix.Room"/>).
    /// </summary>
    [Setting("Keep away from edges", Hint = "Where there is room, walkers keep farther from walls and drops, so they no longer walk along the very edge of stairs "
        + "and ramps. Narrow ways are used as before. Acts at once.",
        SubGroup = PathFixes)]
    public bool KeepFromEdges { get; set; } = true;

    /// <summary>
    /// A leader on its way is not pushed about by its own squad, which makes way (3.1.0, <see cref="Engine.PathFix.Lead"/>).
    /// </summary>
    [Setting("Leaders get through their own group", Hint = "A leader that turns round in the middle of its group is no longer pushed about by it: the others make "
        + "way. Herds of large animals stood jammed for a minute. In a fight nothing changes. Acts at once.",
        SubGroup = PathFixes)]
    public bool LeadersGetThrough { get; set; } = true;

    /// <summary>
    /// A walker that gets nowhere for 8 seconds of walking follows its path's own line for 4, past bodies and the walls it rubs at (3.1.0, <see cref="Engine.PathFix.Free"/>).
    /// </summary>
    [Setting("Free walkers stuck on the spot", Hint = "Someone who walks for 8 seconds without getting nearer, thrown to and fro at a wall or in a crowd, follows the "
        + "line of their path for 4 seconds, past bodies and the wall they rub at. Someone trapped on a ledge climbs across to the next walkable ground on their way. Acts at once.",
        SubGroup = PathFixes)]
    public bool FreeStuckWalkers { get; set; } = true;

    /// <summary>A large animal's search for a place close by ends after 6,000 polygons instead of 100,000 (3.1.0, <see cref="Engine.PathFix.Hops"/>).</summary>
    [Setting("Shorter searches", Hint = "Large animals following their herd look only so far for a way to a place close by, and go as near as they can. "
        + "A patrol with no route across the map is not searched one again every few seconds. Saves processor time. Acts at once.",
        SubGroup = PathFixes)]
    public bool ShortHerdSearches { get; set; } = true;

    /// <summary>
    /// One of your characters that others are told to follow slows down while the last of them falls more than 12 metres behind, down to a bit under that one's own speed, so a Garru keeps up (3.0.0, <see cref="Engine.PathFix.Wait"/>).
    /// </summary>
    [Setting("Wait for followers", Hint = "One of your characters that others are told to follow slows down while the last of them falls more than 12 metres "
        + "behind, down to a bit under that one's own speed, so a Garru keeps up. In a fight nobody waits. Off: the leader keeps "
        + "its own speed. Acts at once.",
        SubGroup = PathFixes)]
    public bool WaitForFollowers { get; set; } = true;

    /// <summary>
    /// An NPC stuck off the walkable ground is put back on it (since 1.3.0, one of the path fixes since 3.0.0, <see cref="Engine.PathFix.Recover"/>).
    /// </summary>
    [Setting("Put stuck NPCs back on walkable ground", Hint = "An NPC that ended up off the walkable ground can stand there for minutes, trying again and again. When its tries "
        + "are used up, this puts it back on the last good point of its path, at most 3 metres away. Never your own characters. Acts at once.",
        SubGroup = PathFixes)]
    public bool RecoverOffMesh { get; set; } = true;

    /// <summary>
    /// Retired in 3.0.0 (an NPC's waits between tries; the game holds such asks itself). Hidden, so an older file still reads as written.
    /// </summary>
    [Setting("Back off after unreachable answers (retired)", Hint = "No longer used.", SubGroup = PathFixes, VisibleWhen = nameof(Retired))]
    public bool BackOffUnreachable { get; set; } = true;

    /// <summary>
    /// Retired in 3.0.0 (the long steps of far NPCs; the game tests them itself now). Hidden, so an older file still reads as written.
    /// </summary>
    [Setting("Test long steps in pieces (retired)", Hint = "No longer used.", SubGroup = PathFixes, VisibleWhen = nameof(Retired))]
    public bool LongStepsInPieces { get; set; } = true;

    /// <summary>
    /// Retired in 3.0.0 (it made a walker held at a wall give its walk up again and again; <see cref="KeepToPathFloor"/> does its work). Hidden,
    /// so an older file still reads as written.
    /// </summary>
    [Setting("Walls from the walker's own floor only (retired)", Hint = "No longer used: see Keep to the path's floor.", SubGroup = PathFixes,
        VisibleWhen = nameof(Retired))]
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
    /// The path fixes' state and counters (3.0.0); read-only.
    /// </summary>
    [Setting("Paths and walking so far", Hint = "How often each of the paths and walking fixes acted since the game started, for every walker. Off: "
        + "its switch is off, or the host's is. Not available: it does not fit this MeitouClient or kept failing, see the log (read-only).",
        SubGroup = SoFar, MaxLength = 400)]
    public string PathFixesRow
    {
        get => Shown.PathFixes;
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

    /// <summary>The "Paths and walking so far" text (3.0.0).</summary>
    public string PathFixes { get; set; } = "waiting for a world";

    /// <summary>The "Hostile towns and acid water so far" text (2.1.0).</summary>
    public string Hazards { get; set; } = "waiting for a world";
}
