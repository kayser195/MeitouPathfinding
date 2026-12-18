using Meitou.Modding;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The mod on the host's thread: the frame view, the route link, the original-mod notice, the settings' notices and the "In force" rows.
/// Everything here runs on the host's thread (the frame, the settings page and the keys).
/// </summary>
sealed class HostSide(PathfindingSettings settings, ProfileSync profiles, RouteLink routes, OriginalMods originals, BodyOutcome? bodies,
    Action<string> log)
{
    /// <summary>
    /// The notice for a changed setting read only at the game's start.
    /// </summary>
    const string RestartNotice = ": takes effect after the game restarts.";

    /// <summary>
    /// The interface's frame view, kept from the frame callback; null before the first frame.
    /// </summary>
    ModFrame? _frame;

    /// <summary>
    /// Once a frame: keeps the view, sends the route tuning when it changed, shows the original-mod notice.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _frame = frame;
        if (routes.Frame(frame) || frame.TitleOpen) Refresh();

        originals.Frame(frame);
    }

    /// <summary>
    /// One changed setting: the profile's notice, else the restart notice of a setting read at start; then the rows.
    /// </summary>
    public void Changed(ModSetting setting)
    {
        Tell(profiles.Changed(setting) ?? RestartText(setting));
        Refresh();
    }

    /// <summary>
    /// The "Show what is in force" button: both rows on the notice line (in a world) and in the log.
    /// </summary>
    public void Show()
    {
        Refresh();
        string text = "Races: " + settings.Shown.Races + " | Routes: " + settings.Shown.Routes;
        log(text);
        if (_frame is { TitleOpen: false } frame) frame.Notify(text);
    }

    /// <summary>
    /// Sets the "In force" rows' texts from the data pass's outcome, the settings and the tuning the world was sent.
    /// </summary>
    public void Refresh()
    {
        settings.Shown.Races = InForce.Races(bodies, BodyTuning.From(settings));
        settings.Shown.Routes = InForce.Routes(routes.Sent);
    }

    /// <summary>
    /// The restart notice of <paramref name="setting"/>, or null when it acts at once.
    /// </summary>
    static string? RestartText(ModSetting setting) =>
        PathfindingSettings.RestartOnly.Contains(setting.Key) ? setting.Label + RestartNotice : null;

    /// <summary>
    /// Shows <paramref name="text"/> on the notice line in a world, or logs it on the title screen (no notice line there).
    /// </summary>
    void Tell(string? text)
    {
        if (text is null) return;

        if (_frame is { TitleOpen: false } frame) frame.Notify(text);
        else log(text);
    }
}
