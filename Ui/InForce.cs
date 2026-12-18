using MeitouPathfinding.Bodies;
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
}
