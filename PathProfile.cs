namespace MeitouPathfinding;

/// <summary>
/// A set of values for the settings the profile governs (<see cref="Ui.ProfileSync"/>), chosen on the Mods page or stepped through with the
/// profile key.
/// </summary>
public enum PathProfile
{
    /// <summary>
    /// The base game's values: no race and no route changes (the original-mod check and the separate placeholder fix still run).
    /// </summary>
    VanillaSafe,

    /// <summary>
    /// SCAR's Pathfinding Fix's level: races wider than 4.5 at 0.8125 of their footprint (at least 4.5), acceleration at least 24, water
    /// avoidance 9 for land races under 6, roads as the base game.
    /// </summary>
    Balanced,

    /// <summary>
    /// Dimencia's Pathfinding Fix's level: races wider than 4.5 at 0.625 of their footprint (at least 4.5), acceleration at least 30, water
    /// avoidance 30 for every land race below it, the player's road preference 0.36.
    /// </summary>
    Aggressive,

    /// <summary>
    /// The governed settings were changed by hand and match no profile.
    /// </summary>
    Custom,
}
