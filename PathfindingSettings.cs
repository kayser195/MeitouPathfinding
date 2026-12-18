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
    /// The settings read only by the data pass at the game's start; a change of one is told to take effect after a restart.
    /// </summary>
    public static readonly IReadOnlySet<string> RestartOnly = new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(TuneBodies), nameof(WideFootprintScale), nameof(ScaleBySize), nameof(Acceleration), nameof(FixPlaceholderRaces),
    };

    /// <summary>
    /// The layout of the saved settings this version writes (<see cref="SettingsLayout"/>): 2 since 1.1.0, when the human footprint gave way to
    /// the wide-race scale and the water lift got its threshold. A file without it is from 1.0.0 and is carried over (<see cref="SavedSettings.Upgrade"/>).
    /// </summary>
    public const int CurrentLayout = 2;

    /// <summary>
    /// The profile; choosing one sets the governed settings below.
    /// </summary>
    [Setting("Pathfinding profile", Hint = "VanillaSafe: the base game's values. Balanced: SCAR's level, sized per race. Aggressive: Dimencia's "
        + "level, sized per race. Only races wider than 4.5 get a smaller footprint, never below 4.5. Changing a governed setting makes it Custom. "
        + "Ctrl+Shift+N steps through them.")]
    public PathProfile Profile { get; set; } = PathProfile.Balanced;

    /// <summary>
    /// Whether the data pass changes the races' footprint and acceleration.
    /// </summary>
    [Setting("Tune race footprints and acceleration (next start)", Hint = "Races wider than 4.5 (Garru, bulls, Bonedogs, Beak Things) get a "
        + "smaller path footprint, never below 4.5, so they detour less; humans and smaller races keep theirs. Quicker acceleration makes "
        + "characters reach their speed sooner and stop on their spot. Every race, vanilla or modded. Takes effect after a restart.",
        SubGroup = Bodies, Header = true)]
    public bool TuneBodies { get; set; } = true;

    /// <summary>
    /// The factor a race wider than <see cref="Bodies.RaceRule.WideFrom"/> has its footprint multiplied by when <see cref="ScaleBySize"/> is on
    /// (never below <see cref="Bodies.RaceRule.WideFrom"/>).
    /// </summary>
    [Setting("Wide race footprint scale (next start)", Hint = "A race wider than 4.5 gets its footprint times this, never below 4.5: Balanced "
        + "0.8125 (a Bonedog 10 to 8.1), Aggressive 0.625 (to 6.25). 1 leaves every footprint as in the data.", Min = 0.5, Max = 1,
        Step = 0.0625, SubGroup = Bodies, VisibleWhen = nameof(TuneBodies))]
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
    /// human values Dimencia's mod gives every race.
    /// </summary>
    [Setting("Scale by race size (next start)", Hint = "On: a wide race's footprint is scaled (a Beak Thing 16 to 13 in Balanced) and it gets "
        + "the acceleration target divided by its size. Off: every wide race gets 4.5 and every race the full acceleration target, near "
        + "Dimencia's mod; amphibious races (fishmen, raptors, turtles, leviathans) are left alone, as in that mod.", SubGroup = Bodies,
        VisibleWhen = nameof(TuneBodies))]
    public bool ScaleBySize { get; set; } = true;

    /// <summary>
    /// The least <c>pathfind acceleration</c> a human-sized race gets (never lowered).
    /// </summary>
    [Setting("Acceleration at least (next start)", Hint = "RACE pathfind acceleration: humans 20, Garru and bulls 4. SCAR's mod sets 24, "
        + "Dimencia's 30. Races already quicker keep their value.", Min = 10, Max = 60, Step = 1, SubGroup = Bodies,
        VisibleWhen = nameof(TuneBodies))]
    public float Acceleration { get; set; } = 24;

    /// <summary>
    /// Whether land races' paths avoid water more than the race's data says.
    /// </summary>
    [Setting("Raise water avoidance", Hint = "Raises how much a path through water costs, so characters walk round lakes and rivers instead of "
        + "wading in. MeitouClient already keeps paths from swimming where walking round is quicker; this adds a preference on top. Amphibious "
        + "races (fishmen, raptors, turtles, leviathans) keep their own value. Acts at once.", SubGroup = Routes, Header = true)]
    public bool AvoidHazards { get; set; } = true;

    /// <summary>
    /// The <c>water avoidance</c> a lifted land race's paths use.
    /// </summary>
    [Setting("Water avoidance", Hint = "RACE water avoidance: Greenlanders 6, Shek 10. SCAR's mod sets 9, Dimencia's 30. The player's own "
        + "characters count half, as in the base game.", Min = 0, Max = 40, Step = 1, SubGroup = Routes, VisibleWhen = nameof(AvoidHazards))]
    public float HazardAvoidance { get; set; } = 9;

    /// <summary>
    /// Only races whose own <c>water avoidance</c> is under this are lifted to <see cref="HazardAvoidance"/>.
    /// </summary>
    [Setting("Only races with water avoidance under", Hint = "Balanced 6: only races that barely avoid water (hivers 5, Scorchlanders 4) are "
        + "lifted; Greenlanders (6) and Shek (10) keep theirs. Aggressive 30: every land race below the setting.", Min = 0, Max = 40, Step = 1,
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
    [Setting("Player road preference", Hint = "0 never takes the roads. The base game's Nameless 0.3, SCAR's mod 0.1, Dimencia's 0.36.", Min = 0,
        Max = 1, Step = 0.02, SubGroup = Routes, VisibleWhen = nameof(PlayerRoads))]
    public float RoadPreference { get; set; } = 0.3f;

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
}
