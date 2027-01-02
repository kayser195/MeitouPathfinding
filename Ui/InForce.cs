using MeitouPathfinding.Bodies;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The texts of the "In force" rows: what the races got at this start (and what the next start will give them, when the settings now differ),
/// and what the running world's routes use.
/// </summary>
static class InForce
{
    /// <summary>
    /// The "Races now" text for the data pass's <paramref name="outcome"/> (null: it did not run) and the settings' tuning <paramref name="next"/>.
    /// </summary>
    public static string Races(BodyOutcome? outcome, BodyTuning next)
    {
        if (outcome is null) return "not applied: the game's data pass did not run";

        string now = $"{outcome.Applied.Describe()}: {outcome.Footprints} footprints and {outcome.Accelerations} accelerations of "
            + $"{outcome.Races} races ({outcome.Placeholders} placeholder races fixed)";
        return next == outcome.Applied ? now : now + ". Next start: " + next.Describe();
    }

    /// <summary>
    /// The "Routes now" text: the tuning the world was sent, or that none was. On a joined player's game the host's tuning is the one in force.
    /// </summary>
    public static string Routes(RouteTuning? sent) => sent is { } tuning ? tuning.Describe() : "waiting for a world";

    /// <summary>
    /// The "Hostile towns and acid water so far" text (2.1.0): the layer's state and the tuning this host sent the world (null: none yet), then
    /// the NPC searches it touched, the detours, the fallback reruns, the false Unreachable answers they prevented, and faults.
    /// </summary>
    public static string Hazards(HazardTuning? sent, (LayerState State, string? Why) state, HazardCounters c)
    {
        string head = state.State switch
        {
            LayerState.Refused => "off: does not fit this MeitouClient (see the log)",
            LayerState.Faulted => "turned off for the session: " + state.Why,
            LayerState.Off => "not installed",
            _ => sent is null ? "waiting for a world" : sent.Value.Describe(),
        };
        string share = c.Searches > 0 ? $" ({(100.0 * c.SearchesTouched / c.Searches).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} %)" : "";
        return $"{head}; {N(c.SearchesTouched)} of {N(c.Searches)} NPC searches touched{share}, {N(c.Detours)} detours, {N(c.FallbackRuns)} fallback reruns, "
            + $"{N(c.FallbackFound)} false Unreachable prevented, {N(c.Faults)} faults";
    }

    /// <summary>The notice for a layer the settings want that is not running (refused at start or faulted), or null.</summary>
    public static string? HazardNotice(HazardTuning wanted, (LayerState State, string? Why) state) =>
        !wanted.On || state.State is not (LayerState.Refused or LayerState.Faulted) ? null
            : state.State == LayerState.Refused ? Versions.DoesNotFit("hostile towns and acid water", "NPC paths are the game's own")
            : $"{Versions.Mod}: hostile towns and acid water off ({state.Why}). NPC paths are the game's own.";

    /// <summary>The "Paths and walking so far" text (3.0.0): for each fix how often it acted, or why it does not.</summary>
    public static string PathFixes(PathFix wanted, PathFix? world, PathFix available, Func<PathFix, long> acted) =>
        string.Join(", ", Engine.PathFixes.Each.Select(fix => Engine.PathFixes.Name(fix) + " "
            + ((available & fix) == 0 ? "not available" : ((world ?? wanted) & fix) == 0 ? "off" : N(acted(fix)))));

    /// <summary>The notice for path fixes the settings want that could not be installed or kept failing (3.0.0), or null.</summary>
    public static string? PathFixNotice(PathFix wanted, PathFix available)
    {
        var off = Engine.PathFixes.Each.Where(fix => (wanted & ~available & fix) != 0).Select(Engine.PathFixes.Name).ToList();
        return off.Count == 0 ? null : $"{Versions.Mod}: off: {string.Join(", ", off)}. {(off.Count > 1 ? "They do" : "It does")} not fit MeitouClient "
            + $"{Gate.GameVersion} or kept failing (see the log). The rest of the mod runs on.";
    }

    static string N(long n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
