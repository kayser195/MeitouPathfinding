using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The two versions the notices name (2.1.1): this mod's and the running MeitouClient's, and the notice for a part left off because the version
/// has not been checked.
/// </summary>
static class Versions
{
    /// <summary>"Pathfinding 2.1.1": the mod as its notices name it.</summary>
    public static string Mod => "Pathfinding " + (typeof(Versions).Assembly.GetName().Version?.ToString(3) ?? "?");

    /// <summary>
    /// "Pathfinding 2.1.1: engine guards off, because MeitouClient 0.48.0 has not been checked with this version of the mod. The game's own path
    /// search runs and nothing is broken; an updated MeitouPathfinding is needed to turn them on."
    /// </summary>
    public static string Unchecked(string what, string meanwhile, string them) =>
        $"{Mod}: {what}, because MeitouClient {Gate.GameVersion} has not been checked with this version of the mod. "
        + $"{char.ToUpperInvariant(meanwhile[0])}{meanwhile[1..]}; an updated MeitouPathfinding is needed to turn {them} on.";
}
