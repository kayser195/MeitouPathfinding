using Meitou.Modding;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The mod on the host's thread: the frame view, the route link, the overlapping-mod notice, the settings' notices and the "In force" rows.
/// Everything here runs on the host's thread (the frame, the settings page and the keys).
/// </summary>
sealed class HostSide(PathfindingSettings settings, ProfileSync profiles, RouteLink routes, WalkerLink walkers, OverlappingMods overlapping, BodyOutcome? bodies,
    IReadOnlyList<(string Key, object Value)> upgrades, Action<string> log)
{
    /// <summary>
    /// The carried-over values of a 1.0.0 settings file still to set: on the first frame, once the game keeps what a mod sets (it starts to after
    /// every mod's <c>Initialize</c>); then the profile is checked against them.
    /// </summary>
    IReadOnlyList<(string Key, object Value)> _upgrades = upgrades;

    /// <summary>
    /// The notice for a changed setting read only at the game's start.
    /// </summary>
    const string RestartNotice = ": takes effect after the game restarts.";

    /// <summary>
    /// The interface's frame view, kept from the frame callback; null before the first frame.
    /// </summary>
    ModFrame? _frame;

    /// <summary>
    /// Frames since the engine rows were last refreshed.
    /// </summary>
    int _engineFrames;

    /// <summary>
    /// The engine guards' notice already shown (once a session, in a world).
    /// </summary>
    string? _engineNotice;

    /// <summary>
    /// Once a frame: keeps the view, sends the route tuning when it changed, shows the overlapping-mod notice.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _frame = frame;
        Step(frame.TitleOpen);

        if (!frame.TitleOpen && EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember) is { } notice && notice != _engineNotice)
        {
            _engineNotice = notice;
            log(notice);
            frame.Notify(notice);
        }

        overlapping.Frame(frame);
    }

    /// <summary>
    /// The part of <see cref="Frame"/> that needs no frame view (the tests' host runs it alone): the carried-over settings on the first call, the
    /// two links, the rows.
    /// </summary>
    public void Step(bool titleOpen)
    {
        if (_upgrades.Count > 0)
        {
            profiles.Upgrade(_upgrades);
            profiles.Reconcile();
            log("settings carried over from an older version: " + string.Join(", ", _upgrades.Select(u => u.Key + " " + u.Value)));
            _upgrades = [];
            Refresh();
        }

        bool sent = routes.Frame(titleOpen);
        sent |= walkers.Frame(titleOpen);
        if (sent || titleOpen) Refresh();
        else if (++_engineFrames >= 60) RefreshEngine();
    }

    /// <summary>
    /// One changed setting: the profile's notice, else the restart notice of a setting read at start; then the rows.
    /// </summary>
    public void Changed(ModSetting setting)
    {
        if (profiles.Applying) return;

        Tell(profiles.Changed(setting) ?? RestartText(setting));
        Refresh();
    }

    /// <summary>
    /// The "Show what is in force" button: both rows on the notice line (in a world) and in the log.
    /// </summary>
    public void Show()
    {
        Refresh();
        string text = "Races: " + settings.Shown.Races + " | Routes: " + settings.Shown.Routes + " | Engine guards: " + settings.Shown.Engine
            + "; skipped " + settings.Shown.Skipped + "; remembered " + settings.Shown.Remembered + " | Walker fixes: " + settings.Shown.Walkers + "; back-off " + settings.Shown.BackOff + "; followers " + settings.Shown.Followers + "; recovery " + settings.Shown.Recover
            + "; long steps " + settings.Shown.LongSteps + "; floor band " + settings.Shown.FloorBand;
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
        RefreshEngine();
    }

    /// <summary>
    /// Sets the engine guards' rows from their counters.
    /// </summary>
    void RefreshEngine()
    {
        _engineFrames = 0;
        EngineRows.Fill(settings.Shown, EngineGuards.Counters, EngineGuards.Guard, EngineGuards.Remember);
        var status = Walkers.Status;
        InForce.Walkers(settings.Shown, WalkerLink.From(settings), walkers.Sent, Walkers.Available, status, Walkers.Counters);
        if (status.CommandsApplied != _walkerCommandsLogged && status.Applied is { } applied)
        {
            _walkerCommandsLogged = status.CommandsApplied;
            log($"walker fixes: the world applied the host's switches at tick {status.AppliedTick}: {applied.Describe()}.");
        }
    }

    /// <summary>
    /// The walker commands applied when the log last said so (one line each time the world applies the host's switches).
    /// </summary>
    long _walkerCommandsLogged;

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
