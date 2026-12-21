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
        string missing = Count(available) < 4 ? $", {4 - Count(available)} not on this game version" : "";
        return $"system running (tick {N(status.LastTick)}); {fixes}{missing}";
    }

    /// <summary>One fix's line: its state, what it did, its faults (then <paramref name="more"/>), short enough for the row's box.</summary>
    static string Fix(bool wanted, bool? inWorld, bool available, string acted, long faults, string more = "")
    {
        string state = !available ? "not on this game version"
            : inWorld == true ? "on"
            : wanted && inWorld is null ? "on (not in world yet)"
            : wanted ? "on (host: off)"
            : "off";
        return $"{state}: {acted}, {N(faults)} faults{more}";
    }

    static int Count(WalkerTuning t) => (t.BackOff ? 1 : 0) + (t.Recover ? 1 : 0) + (t.LongSteps ? 1 : 0) + (t.FloorBand ? 1 : 0);

    static string N(long n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
