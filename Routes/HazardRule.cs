using Meitou.Data.Gameplay.Bodies;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The water factor of a path: the cost one unit of water has against one of dry ground (MeitouClient takes this or the time the water takes,
/// whichever is more, docs/game/pathfinding.md "Water costs"). The navmesh holds only water, so this is water avoidance, every lake and river
/// alike. The game's factor is the race's <c>water avoidance</c> a, as a + 1 (or 1 / (1 - a)
/// below 0; <c>RaceData.WaterAvoidance</c>), halved for the player's faction. Races that like water (any negative value: the Crab -1, fishmen -3,
/// Big-Bones and Leviathan -4, raptors and the Swamp Turtle -10; <see cref="Bodies.RaceRule.IsWaterLoving"/>) are left alone. Every other race is
/// a land race and is lifted, animals and robots included.
/// </summary>
static class HazardRule
{
    /// <summary>
    /// The water factor a character of <paramref name="race"/> gets under <paramref name="tuning"/>: the tuning's avoidance when it is on, the race is
    /// not water-loving, its own value is under <see cref="RouteTuning.LiftBelow"/> and the tuning is the higher, else the game's; halved for the
    /// player when <paramref name="playerHalf"/>.
    /// </summary>
    public static float Factor(RaceData race, bool playerHalf, RouteTuning tuning)
    {
        bool raise = tuning.Hazards && !Bodies.RaceRule.IsWaterLoving(race.WaterAvoidanceRaw) && race.WaterAvoidanceRaw < tuning.LiftBelow
            && tuning.Hazard > race.WaterAvoidanceRaw;
        float factor = raise ? Raised(tuning.Hazard) : race.WaterAvoidance;
        return playerHalf ? factor * 0.5f : factor;
    }

    /// <summary>
    /// The factor of an avoidance of at least 0, as <c>RaceData.WaterAvoidance</c> turns one (a + 1), for a value that is no race's.
    /// </summary>
    static float Raised(float avoidance) => avoidance + 1;
}
