namespace MeitouPathfinding;

/// <summary>
/// A set of values for the settings the profile governs (<see cref="Ui.ProfileSync"/>), chosen on the Mods page or stepped through with the
/// profile key.
/// </summary>
public enum PathProfile
{
    /// <summary>
    /// The base game's values: no race and no route changes (the original-mod check still runs).
    /// </summary>
    VanillaSafe,

    /// <summary>
    /// SCAR's Pathfinding Fix's level: human footprint 3.25 scaled by size, acceleration at least 24, water and acid avoided at 9, roads as the base game.
    /// </summary>
    Balanced,

    /// <summary>
    /// Dimencia's Pathfinding Fix's level: human footprint 2.5 scaled by size, acceleration at least 30, water and acid avoided at 30, the player's
    /// road preference 0.36.
    /// </summary>
    Aggressive,

    /// <summary>
    /// The governed settings were changed by hand and match no profile.
    /// </summary>
    Custom,
}
