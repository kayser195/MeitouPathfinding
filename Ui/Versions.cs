using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The two versions the notices name: this mod's and the running MeitouClient's, and the notice for a part that does not fit it (2.3.0; a version
/// or code that merely is not known gives no notice, only a log line).
/// </summary>
static class Versions
{
    /// <summary>"Pathfinding 2.3.0": the mod as its notices name it.</summary>
    public static string Mod => "Pathfinding " + (typeof(Versions).Assembly.GetName().Version?.ToString(3) ?? "?");

    /// <summary>
    /// "Pathfinding 2.3.0: hostile towns and acid water off, because MeitouClient 0.60.0 no longer has something they need (see the log).
    /// NPC paths are the game's own; the rest of the mod runs on."
    /// </summary>
    public static string DoesNotFit(string what, string meanwhile) =>
        $"{Mod}: {what} off, because MeitouClient {Gate.GameVersion} no longer has something this part needs (see the log). {meanwhile}; the rest of the mod runs on.";
}
