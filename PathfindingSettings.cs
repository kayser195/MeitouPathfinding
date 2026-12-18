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
        nameof(TuneBodies), nameof(HumanFootprint), nameof(ScaleBySize), nameof(Acceleration),
    };

    /// <summary>
    /// The profile; choosing one sets the governed settings below.
    /// </summary>
    [Setting("Pathfinding profile", Hint = "VanillaSafe: the base game's values. Balanced: SCAR's level, sized per race. Aggressive: Dimencia's "
        + "level, sized per race. Changing a governed setting makes it Custom. Ctrl+Shift+N steps through them.")]
    public PathProfile Profile { get; set; } = PathProfile.Balanced;

    /// <summary>
    /// Whether the data pass changes the races' footprint and acceleration.
    /// </summary>
    [Setting("Tune race footprints and acceleration (next start)", Hint = "Smaller path footprints squeeze through gaps instead of detouring or "
        + "getting stuck; quicker acceleration keeps squads together. Every race, vanilla or modded. Takes effect after a restart.",
        SubGroup = Bodies, Header = true)]
    public bool TuneBodies { get; set; } = true;

    /// <summary>
    /// The footprint a human-sized race gets; other races in proportion when <see cref="ScaleBySize"/> is on.
    /// </summary>
    [Setting("Human footprint radius (next start)", Hint = "The base game's human is 4; Dimencia's mod sets 2.5, SCAR's leaves humans at 4. "
        + "No race is made wider than in its data.", Min = 1.5, Max = 6, Step = 0.25, SubGroup = Bodies, VisibleWhen = nameof(TuneBodies))]
    public float HumanFootprint { get; set; } = 3.25f;

    /// <summary>
    /// Whether larger races keep their size relative to a human (footprint in proportion, acceleration divided by the size), instead of the flat
    /// human values Dimencia's mod gives every race.
    /// </summary>
    [Setting("Scale by race size (next start)", Hint = "On: a Beak Thing (16) keeps four times a human's footprint and gets a quarter of the "
        + "acceleration target. Off: every race gets the human values, as in Dimencia's mod.", SubGroup = Bodies,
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
    /// Whether paths avoid water, acid lakes included, more than the race's data says.
    /// </summary>
    [Setting("Avoid water and acid", Hint = "Raises how much a path through water costs, so characters walk round lakes and acid pools instead of "
        + "wading in. Amphibious races (fishmen, raptors, turtles, leviathans) keep their own value. Acts at once.", SubGroup = Routes, Header = true)]
    public bool AvoidHazards { get; set; } = true;

    /// <summary>
    /// The <c>water avoidance</c> a land race's paths use at least.
    /// </summary>
    [Setting("Water and acid avoidance", Hint = "RACE water avoidance: Greenlanders 6, Shek 10. SCAR's mod sets 9, Dimencia's 30. The player's "
        + "own characters count half, as in the base game.", Min = 0, Max = 40, Step = 1, SubGroup = Routes, VisibleWhen = nameof(AvoidHazards))]
    public float HazardAvoidance { get; set; } = 9;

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
