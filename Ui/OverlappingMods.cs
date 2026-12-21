using Meitou.Modding;

namespace MeitouPathfinding.Ui;

/// <summary>
/// Finds known pathfinding data mods that set the same race values in the loaded files (<c>GameDatabase.Files</c>: a mod by its <c>mods.cfg</c> name,
/// <c>&lt;stem&gt;.mod</c>). Their fixed values would be the "data" this mod scales from, so the races would be tuned twice, and their water
/// values would stand under this mod's live ones; the player is told to disable them: a warning in the log at start, and a notice each time a
/// world is entered.
/// </summary>
sealed class OverlappingMods
{
    /// <summary>
    /// The file names of the data mods that set fixed race footprint, acceleration and water values.
    /// </summary>
    static readonly string[] Overlapping = ["DimenciaPathfindingFix.mod", "SCAR's pathfinding fix.mod"];

    /// <summary>
    /// The notice for the loaded overlapping mods, or null when none is loaded.
    /// </summary>
    readonly string? _notice;

    /// <summary>
    /// Whether the notice was shown since the title screen was last open.
    /// </summary>
    bool _shown;

    /// <summary>
    /// Looks for the overlapping mods among <paramref name="loaded"/> and logs a warning through <paramref name="log"/> for each.
    /// </summary>
    public OverlappingMods(IEnumerable<string> loaded, Action<string> log)
    {
        var found = Overlapping.Where(o => loaded.Contains(o, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (string file in found)
            log($"WARNING: {file} is enabled too. Its fixed race values stack with this mod's tuning: disable it in the launcher.");

        if (found.Count > 0) _notice = "MeitouPathfinding: disable " + string.Join(" and ", found) + " in the launcher to avoid tuning races twice.";
    }

    /// <summary>
    /// Whether an overlapping mod is loaded.
    /// </summary>
    public bool Found => _notice is not null;

    /// <summary>
    /// Once a frame: shows the notice on the first frame of each world.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        if (_notice is null) return;
        if (frame.TitleOpen)
        {
            _shown = false;
            return;
        }

        if (_shown) return;

        _shown = true;
        frame.Notify(_notice, error: true);
    }
}
