namespace MeitouPathfinding;

/// <summary>
/// A set of values for the settings the profile governs (<see cref="Ui.ProfileSync"/>), chosen on the Mods page or stepped through with the
/// profile key.
/// </summary>
public enum PathProfile
{
    /// <summary>
    /// The base game's values: no race and no route changes (the overlapping-mod check and the separate placeholder fix still run).
    /// </summary>
    VanillaSafe,

    /// <summary>
    /// The default: races wider than 4.5 at the smaller of their footprint and half their hull width (at least 4.5), acceleration at least 24,
    /// water avoidance 6 for land races under 6, roads as the base game.
    /// </summary>
    Balanced,

    /// <summary>
    /// The strongest preset: Balanced's footprint times 0.9 (at least 4.5), acceleration at least 30, water avoidance 10 for every land race
    /// under 10, roads as the base game.
    /// </summary>
    Aggressive,

    /// <summary>
    /// The governed settings were changed by hand and match no profile.
    /// </summary>
    Custom,
}
