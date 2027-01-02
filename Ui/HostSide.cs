using Meitou.Modding;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The mod on the host's thread: the frame view, the route link, the overlapping-mod notice, the settings' notices and the "In force" rows.
/// Everything here runs on the host's thread (the frame, the settings page and the keys).
/// </summary>
sealed class HostSide(PathfindingSettings settings, ProfileSync profiles, RouteLink routes, PathFixLink fixes, HazardLink hazards, OverlappingMods overlapping,
    BodyOutcome? bodies, SavedSettings.Migration migration, Action<string> log)
{
    /// <summary>
    /// The carried-over values of an older settings file still to set: on the first frame, once the game keeps what a mod sets (it starts to
    /// after every mod's <c>Initialize</c>); then the profile is checked against them.
    /// </summary>
    IReadOnlyList<(string Key, object Value)> _upgrades = migration.Changes;

    /// <summary>
    /// The one-time notice of a profile that took the 2.0.0 values, shown on the first frame in a world; null when there is none (or shown).
    /// </summary>
    string? _updatedNotice = migration.Notice ? SavedSettings.UpdatedNotice : null;

    /// <summary>
    /// The one-time notice still to show (the tests' host has no frame view).
    /// </summary>
    public string? PendingNotice => _updatedNotice;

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
    int _counterFrames;

    /// <summary>
    /// The hazard layer's notice already shown (once a session, in a world).
    /// </summary>
    string? _hazardNotice;

    /// <summary>The path fixes' notice shown last (3.0.0).</summary>
    string? _pathFixNotice;

    /// <summary>
    /// Once a frame: keeps the view, sends the route tuning when it changed, shows the overlapping-mod notice.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _frame = frame;
        Step(frame.TitleOpen);

        if (!frame.TitleOpen && _updatedNotice is { } updated)
        {
            _updatedNotice = null;
            frame.Notify(updated);
        }

        if (!frame.TitleOpen && InForce.HazardNotice(HazardTuning.From(settings), HazardLayer.State) is { } hazard && hazard != _hazardNotice)
        {
            _hazardNotice = hazard;
            log(hazard);
            frame.Notify(hazard);
        }

        if (!frame.TitleOpen && InForce.PathFixNotice(PathFixLink.From(settings), PathFixes.Available) is { } left && left != _pathFixNotice)
        {
            _pathFixNotice = left;
            log(left);
            frame.Notify(left);
        }

        overlapping.Frame(frame);
    }

    /// <summary>
    /// The part of <see cref="Frame"/> that needs no frame view (the tests' host runs it alone): the carried-over settings on the first call, the
    /// links, the rows.
    /// </summary>
    public void Step(bool titleOpen)
    {
        if (_upgrades.Count > 0)
        {
            profiles.Upgrade(_upgrades);
            profiles.Reconcile();
            log("settings carried over from an older version: " + string.Join(", ", _upgrades.Select(u => u.Key + " " + u.Value)));
            if (migration.Updated is { } profile)
                log($"profile {profile}: the saved values were 1.x's {profile} preset and now are 2.0.0's"
                    + (migration.Notice ? " (" + SavedSettings.UpdatedNotice + ")" : " (the same values)") + ".");
            _upgrades = [];
            Refresh();
        }

        bool sent = routes.Frame(titleOpen);
        sent |= fixes.Frame(titleOpen);
        sent |= hazards.Frame(titleOpen);
        if (sent || titleOpen) Refresh();
        else if (++_counterFrames >= 60) RefreshCounters();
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
        string text = "Races: " + settings.Shown.Races + " | Routes: " + settings.Shown.Routes + " | Paths and walking: " + settings.Shown.PathFixes
            + " | Hostile towns and acid water: " + settings.Shown.Hazards;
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
        RefreshCounters();
    }

    /// <summary>
    /// Sets the path fixes' and the hazard layer's rows from their counters.
    /// </summary>
    void RefreshCounters()
    {
        _counterFrames = 0;
        settings.Shown.PathFixes = InForce.PathFixes(PathFixLink.From(settings), PathFixes.Applied, PathFixes.Available, PathFixes.Acted);
        settings.Shown.Hazards = InForce.Hazards(hazards.Sent, HazardLayer.State, HazardLayer.Counters);
        long now = Environment.TickCount64;
        if (_hazardLoggedAt == 0) _hazardLoggedAt = now;
        if (now - _hazardLoggedAt >= HazardLogEveryMs && HazardLayer.Counters.Searches != _hazardLogged)
        {
            _hazardLoggedAt = now;
            _hazardLogged = HazardLayer.Counters.Searches;
            var c = HazardLayer.Counters;
            log("hostile towns and acid water so far: " + settings.Shown.Hazards + $" (towns {c.SearchesTowns}, acid {c.SearchesAcid}; searches cut by the limit "
                + $"after a raised cost {c.LimitCuts}; requests {c.Requests}, with a context {c.RequestsWithContext}, left alone: player {c.LeftPlayer}, "
                + $"squad or faction {c.LeftSquad}, animal {c.LeftAnimal})");
            log("paths and walking so far: " + settings.Shown.PathFixes + ".");
        }
        if (PathFixes.Applied is { } applied && applied != _fixesLogged)
        {
            _fixesLogged = applied;
            log($"the world applied the host's switches: {PathFixes.Describe(applied)}.");
        }
    }

    /// <summary>
    /// The hazard layer's row and the path fixes' in the log every 5 minutes of real time (checked at the rows' refresh) while it has seen searches since the last
    /// line, so a log shows what they did.
    /// </summary>
    const long HazardLogEveryMs = 5 * 60 * 1000;

    long _hazardLoggedAt;
    long _hazardLogged;

    /// <summary>
    /// The path fixes in force when the log last said so.
    /// </summary>
    PathFix? _fixesLogged;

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
