using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace MeitouPathfinding.Bodies;

/// <summary>
/// What the data pass changed: the tuning it applied, the races it looked at and how many got a new footprint or acceleration.
/// </summary>
sealed record BodyOutcome(BodyTuning Applied, int Races, int Footprints, int Accelerations);

/// <summary>
/// The data pass over every RACE in the merged data (vanilla, the DLCs and every enabled mod's), in the late pass so races other code mods add
/// are included. Only the two fields the rule changes are written, and only where the value differs; every other field, and every race the rule
/// leaves alone, keeps the data's value. The changes are made before the population, combat and formations read the races, and enter the
/// navmesh cache key (docs/modding.md "Data phase"), so a changed tuning rebuilds the navmesh cache at the next start.
/// </summary>
static class RaceEdits
{
    /// <summary>
    /// The RACE field of the path footprint.
    /// </summary>
    const string FootprintField = "pathfind footprint radius";

    /// <summary>
    /// The RACE field of the path acceleration.
    /// </summary>
    const string AccelerationField = "pathfind acceleration";

    /// <summary>
    /// Tunes every race by <paramref name="tuning"/>, logging each changed race through the context when <paramref name="detail"/> is set.
    /// </summary>
    public static BodyOutcome Apply(ModDataContext context, BodyTuning tuning, bool detail)
    {
        var races = context.Data.OfType(FcsRecordType.Race).ToList();
        if (!tuning.On) return new BodyOutcome(tuning, races.Count, 0, 0);

        float human = HumanFootprint(context.Data);
        int footprints = 0, accelerations = 0;
        foreach (var race in races)
        {
            float footprint = race.GetFloat(FootprintField, RaceRule.DefaultFootprint);
            float acceleration = race.GetFloat(AccelerationField, RaceRule.DefaultAcceleration);
            var (newFootprint, newAcceleration) = RaceRule.Tune(footprint, acceleration, human, tuning);
            if (newFootprint == footprint && newAcceleration == acceleration) continue;

            var edit = context.Edit(race.StringId);
            if (newFootprint != footprint) edit.Floats[FootprintField] = newFootprint;
            if (newAcceleration != acceleration) edit.Floats[AccelerationField] = newAcceleration;

            if (newFootprint != footprint) footprints++;
            if (newAcceleration != acceleration) accelerations++;
            if (detail) context.Log(Line(race, footprint, newFootprint, acceleration, newAcceleration));
        }
        return new BodyOutcome(tuning, races.Count, footprints, accelerations);
    }

    /// <summary>
    /// The human footprint every size is measured against: the default race's (Greenlander, the engine's default footprint), as the data has it.
    /// </summary>
    static float HumanFootprint(GameDatabase data) =>
        data.Find(CharacterGenerator.DefaultRaceId)?.GetFloat(FootprintField, RaceRule.DefaultFootprint) ?? RaceRule.DefaultFootprint;

    /// <summary>
    /// One race's change for the log.
    /// </summary>
    static string Line(GameRecord race, float footprint, float newFootprint, float acceleration, float newAcceleration) =>
        $"  {race.Name} ({race.StringId}): footprint {BodyTuning.Num(footprint)} -> {BodyTuning.Num(newFootprint)}, "
        + $"acceleration {BodyTuning.Num(acceleration)} -> {BodyTuning.Num(newAcceleration)}";
}
