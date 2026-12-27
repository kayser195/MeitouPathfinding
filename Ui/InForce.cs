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
    /// The walker fixes' five rows (1.3.1): whether the walkers system runs and what the world uses, then for each fix its switch, how often it
    /// acted and its faults. <paramref name="wanted"/>: the settings' switches; <paramref name="sent"/>: what this host sent the world (null: none
    /// yet); the status and counters from <see cref="Walkers"/>.
    /// </summary>
    public static void Walkers(InForceTexts shown, WalkerTuning wanted, WalkerTuning? sent, WalkerTuning available, WalkerStatus status,
        WalkerCounters c)
    {
        var world = status.Applied;
        shown.Walkers = SystemLine(world, sent, status, available);
        shown.BackOff = Fix(wanted.BackOff, world?.BackOff, available.BackOff,
            $"{N(c.BackOffs)} waits, {N(c.AsksHeld)} asks held", c.BackOffFaults, $" ({N(c.ProvisionalBackOffs)} Provisional)");
        shown.Followers = Fix(wanted.BackOff, world?.BackOff, available.BackOff,
            $"{N(c.FollowerWaits)} waits, {N(c.FollowerAsksHeld)} asks held, {N(c.FollowerRunsEnded)} ended", c.BackOffFaults);
        shown.Recover = Fix(wanted.Recover, world?.Recover, available.Recover,
            $"{N(c.Recoveries)} put back, {N(c.BesideRecoveries)} beside, {N(c.CursorBacks)} cursors back", c.RecoverFaults);
        shown.LongSteps = Fix(wanted.LongSteps, world?.LongSteps, available.LongSteps, $"{N(c.LongSteps)} steps in pieces", c.LongStepFaults);
        shown.FloorBand = Fix(wanted.FloorBand, world?.FloorBand, available.FloorBand, $"{N(c.FloorBands)} wall tests, {N(c.SeamDrops)} seams left out", c.FloorBandFaults);
    }

    /// <summary>The "Walker fixes so far" line: whether the walkers system runs and how many fixes the world uses.</summary>
    static string SystemLine(WalkerTuning? world, WalkerTuning? sent, WalkerStatus status, WalkerTuning available)
    {
        if (status.WorldsReady == 0 || status.LastTick < 0) return "system not running yet (no world)";

        string fixes = world is { } t ? $"world uses {Count(t)} of 4 fixes" : sent is null ? "waiting for the host's switches"
            : "switches sent, not applied yet";
        string missing = Count(available) < 4 ? $", {4 - Count(available)} off (see the log)" : "";
        return $"system running (tick {N(status.LastTick)}); {fixes}{missing}";
    }

    /// <summary>One fix's line: its state, what it did, its faults (then <paramref name="more"/>), short enough for the row's box.</summary>
    static string Fix(bool wanted, bool? inWorld, bool available, string acted, long faults, string more = "")
    {
        string state = !available ? "off: does not fit this MeitouClient, or kept failing (see the log)"
            : inWorld == true ? "on"
            : wanted && inWorld is null ? "on (not in world yet)"
            : wanted ? "on (host: off)"
            : "off";
        return $"{state}: {acted}, {N(faults)} faults{more}";
    }

    /// <summary>
    /// The "Hostile towns and acid water so far" text (2.1.0): the layer's state and the tuning this host sent the world (null: none yet), then
    /// the NPC searches it touched, the detours, the fallback reruns, the false Unreachable answers they prevented, and faults.
    /// </summary>
    public static string Hazards(HazardTuning? sent, (GuardState State, string? Why) state, HazardCounters c)
    {
        string head = state.State switch
        {
            GuardState.Refused => "off: does not fit this MeitouClient (see the log)",
            GuardState.Faulted => "turned off for the session: " + state.Why,
            GuardState.Off => "not installed",
            _ => sent is null ? "waiting for a world" : sent.Value.Describe(),
        };
        string share = c.Searches > 0 ? $" ({(100.0 * c.SearchesTouched / c.Searches).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} %)" : "";
        return $"{head}; {N(c.SearchesTouched)} of {N(c.Searches)} NPC searches touched{share}, {N(c.Detours)} detours, {N(c.FallbackRuns)} fallback reruns, "
            + $"{N(c.FallbackFound)} false Unreachable prevented, {N(c.Faults)} faults";
    }

    /// <summary>The notice for a layer the settings want that is not running (refused at start or faulted), or null.</summary>
    public static string? HazardNotice(HazardTuning wanted, (GuardState State, string? Why) state) =>
        !wanted.On || state.State is not (GuardState.Refused or GuardState.Faulted) ? null
            : state.State == GuardState.Refused ? Versions.DoesNotFit("hostile towns and acid water", "NPC paths are the game's own")
            : $"{Versions.Mod}: hostile towns and acid water off ({state.Why}). NPC paths are the game's own.";

    /// <summary>The notice for walker fixes the settings want that could not be installed or kept failing (2.3.0), or null.</summary>
    public static string? WalkerNotice(WalkerTuning wanted, WalkerTuning available)
    {
        var off = new List<string>();
        if (wanted.BackOff && !available.BackOff) off.Add("back-off");
        if (wanted.Recover && !available.Recover) off.Add("off-mesh recovery");
        if (wanted.LongSteps && !available.LongSteps) off.Add("long steps in pieces");
        if (wanted.FloorBand && !available.FloorBand) off.Add("wall floor band");
        return off.Count == 0 ? null : $"{Versions.Mod}: walker fix{(off.Count > 1 ? "es" : "")} off ({string.Join(", ", off)}): "
            + $"{(off.Count > 1 ? "they do" : "it does")} not fit MeitouClient {Gate.GameVersion} or kept failing (see the log). The rest of the mod runs on.";
    }

    static int Count(WalkerTuning t) => (t.BackOff ? 1 : 0) + (t.Recover ? 1 : 0) + (t.LongSteps ? 1 : 0) + (t.FloorBand ? 1 : 0);

    static string N(long n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
