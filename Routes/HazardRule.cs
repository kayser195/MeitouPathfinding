using Meitou.Data.Gameplay.Bodies;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The water factor of a path: the cost one unit of water has against one of dry ground (MeitouClient takes this or the time the water takes,
/// whichever is more, docs/game/pathfinding.md "Water costs"). The navmesh holds only water, so this is water avoidance, every lake and river
/// alike. The game's factor is the race's <c>water avoidance</c> a, as a + 1 (or 1 / (1 - a)
/// below 0; <c>RaceData.WaterAvoidance</c>), halved for the player's faction. Dimencia's Pathfinding Fix sets a = 30 on 44 races and SCAR's a = 9
/// on 17; both leave the races that like water alone (fishmen -3, Big-Bones and Leviathan -4, raptors and the Swamp Turtle -10), which is the
/// rule here: a race whose data value is at or below <see cref="AmphibiousAt"/> keeps it.
/// </summary>
static class HazardRule
{
    /// <summary>
    /// The data value at or below which a race counts as amphibious (the Crab, -1, is the lowest either original changed).
    /// </summary>
    public const float AmphibiousAt = -2;

    /// <summary>
    /// The water factor a character of <paramref name="race"/> gets under <paramref name="tuning"/>: the tuning's avoidance when it is on, the race is
    /// not amphibious, its own value is under <see cref="RouteTuning.LiftBelow"/> and the tuning is the higher, else the game's; halved for the player when <paramref name="playerHalf"/>.
    /// </summary>
    public static float Factor(RaceData race, bool playerHalf, RouteTuning tuning)
    {
        bool raise = tuning.Hazards && race.WaterAvoidanceRaw > AmphibiousAt && race.WaterAvoidanceRaw < tuning.LiftBelow
            && tuning.Hazard > race.WaterAvoidanceRaw;
        float factor = raise ? Raised(tuning.Hazard) : race.WaterAvoidance;
        return playerHalf ? factor * 0.5f : factor;
    }

    /// <summary>
    /// The factor of an avoidance of at least 0, as <c>RaceData.WaterAvoidance</c> turns one (a + 1), for a value that is no race's.
    /// </summary>
    static float Raised(float avoidance) => avoidance + 1;
}
