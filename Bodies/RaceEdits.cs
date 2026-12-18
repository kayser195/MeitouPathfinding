using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace MeitouPathfinding.Bodies;

/// <summary>
/// What one start's data pass did: the tuning, how many races there were, and how many footprints, accelerations and placeholder races it
/// changed.
/// </summary>
sealed record BodyOutcome(BodyTuning Applied, int Races, int Footprints, int Accelerations, int Placeholders);

/// <summary>
/// The data pass: every RACE in the merged data, after every file and the other code mods' data phases, tuned by <see cref="RaceRule"/>. The
/// changes are part of the navmesh cache key (docs/modding.md "Data phase"), so a changed tuning rebuilds the navmesh cache at the next start.
/// </summary>
static class RaceEdits
{
    const string FootprintField = "pathfind footprint radius";

    const string AccelerationField = "pathfind acceleration";

    const string WaterField = "water avoidance";

    /// <summary>
    /// Tunes the races of <paramref name="context"/>'s data; with <paramref name="detail"/>, logs each race changed.
    /// </summary>
    public static BodyOutcome Apply(ModDataContext context, BodyTuning tuning, bool detail)
    {
        var data = context.Data;
        var races = data.OfType(FcsRecordType.Race).ToList();
        float human = HumanFootprint(data);
        int footprints = 0, accelerations = 0, placeholders = 0;
        foreach (var race in races)
        {
            var body = Body(race);
            var result = RaceRule.Tune(body, human, tuning);
            bool footprint = result.Footprint != body.Footprint, acceleration = result.Acceleration != body.Acceleration;
            if (!footprint && !acceleration) continue;

            var edit = context.Edit(race.StringId);
            if (footprint) edit.Floats[FootprintField] = result.Footprint;
            if (acceleration) edit.Floats[AccelerationField] = result.Acceleration;

            if (footprint) footprints++;
            if (acceleration) accelerations++;
            if (result.PlaceholderFixed) placeholders++;
            if (detail) context.Log(Line(race, body, result));
        }
        return new BodyOutcome(tuning, races.Count, footprints, accelerations, placeholders);
    }

    /// <summary>
    /// A race's values as the game reads them (missing: footprint 4, acceleration 20, water 0; a missing hull never matches the placeholder).
    /// </summary>
    public static RaceBody Body(GameRecord race) => new(
        race.GetFloat(FootprintField, RaceRule.DefaultFootprint),
        race.GetFloat(AccelerationField, RaceRule.DefaultAcceleration),
        race.GetFloat(WaterField),
        race.GetFloat("hull size X", float.NaN),
        race.GetFloat("hull size Y", float.NaN),
        race.GetFloat("hull size Z", float.NaN),
        IsVanilla(race));

    /// <summary>
    /// Whether one of the base game's own files (<see cref="LoadOrder.BaseFiles"/>) defines <paramref name="race"/>.
    /// </summary>
    public static bool IsVanilla(GameRecord race) => LoadOrder.BaseFiles.Contains(race.DefinedBy, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The human-sized race's footprint (Greenlander's, from the data).
    /// </summary>
    public static float HumanFootprint(GameDatabase data) =>
        data.Find(CharacterGenerator.DefaultRaceId)?.GetFloat(FootprintField, RaceRule.DefaultFootprint) ?? RaceRule.DefaultFootprint;

    static string Line(GameRecord race, RaceBody body, RaceResult result) =>
        $"  {race.Name} ({race.StringId}): footprint {BodyTuning.Num(body.Footprint)} -> {BodyTuning.Num(result.Footprint)}, "
        + $"acceleration {BodyTuning.Num(body.Acceleration)} -> {BodyTuning.Num(result.Acceleration)}"
        + (result.PlaceholderFixed ? " (placeholder values)" : "");
}
