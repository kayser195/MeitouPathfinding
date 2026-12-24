using System.Globalization;

namespace MeitouPathfinding.Bodies;

/// <summary>
/// The race tuning of one start: whether the profile's footprint and acceleration apply (<see cref="On"/>), the scale of a wide race's body
/// footprint, whether races are sized, the acceleration target, and the placeholder fix, which applies on its own.
/// </summary>
readonly record struct BodyTuning(bool On, float Scale, bool BySize, float Acceleration, bool FixPlaceholders)
{
    /// <summary>
    /// The tuning <paramref name="s"/> asks for.
    /// </summary>
    public static BodyTuning From(PathfindingSettings s) =>
        new(s.TuneBodies, s.HullFootprintScale, s.ScaleBySize, s.Acceleration, s.FixPlaceholderRaces);

    /// <summary>
    /// The tuning in words, for the log and the "In force" rows.
    /// </summary>
    public string Describe()
    {
        string placeholders = FixPlaceholders ? "placeholder races fixed" : "placeholder races as in the data";
        if (!On) return "base game values, " + placeholders;

        string footprint = BySize
            ? "races wider than 4.5 at the smaller of footprint and half hull" + (Scale == 1 ? "" : " x" + Num(Scale)) + " (at least 4.5)"
            : "races wider than 4.5 set to 4.5 (flat, water-loving left alone)";
        string acceleration = "acceleration at least " + Num(Acceleration) + (BySize ? " (less for large races)" : "");
        return footprint + ", " + acceleration + ", " + placeholders;
    }

    /// <summary>
    /// A number as the page shows it.
    /// </summary>
    public static string Num(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}

/// <summary>
/// One race's values as the data holds them (a missing field read as the game reads it), and whether a base-game file defines it.
/// </summary>
readonly record struct RaceBody(float Footprint, float Acceleration, float Water, float HullX, float HullY, float HullZ, bool Vanilla);

/// <summary>
/// What the tuning gives one race.
/// </summary>
readonly record struct RaceResult(float Footprint, float Acceleration, bool PlaceholderFixed);

/// <summary>
/// The per-race rule (docs: README "Per-race rules"). Footprints only shrink, and only for races wider than <see cref="WideFrom"/>, never below
/// it: sized, a race gets the smaller of its footprint and half its hull width (its body, <c>hull size X</c>), times the scale; acceleration only
/// rises; the placeholder fix raises acceleration alone.
/// </summary>
static class RaceRule
{
    /// <summary>
    /// The data's defaults when a race has no value (<c>RaceData</c>: footprint 4, acceleration 20).
    /// </summary>
    public const float DefaultFootprint = 4, DefaultAcceleration = 20;

    /// <summary>
    /// The footprint at and below which a race is left alone, and the least a wider one is given: MeitouClient's animal building-entry radius
    /// (<c>AnimalEntry.Radius</c>, under it an animal may enter buildings) and its wide-walker retry radius (<c>NavAgent.SqueezeRadius</c>), both
    /// 4.5. No race can newly cross under it.
    /// </summary>
    public const float WideFrom = 4.5f;

    /// <summary>
    /// Whether a race likes water: any negative <c>water avoidance</c> in its data (the Crab −1, fishmen −3, leviathans −4, raptors and turtles
    /// −10). Every other race is a land race (2.0.0; 1.x drew the line at −2, so the Crab counted as a land race).
    /// </summary>
    public static bool IsWaterLoving(float water) => water < 0;

    /// <summary>
    /// The value every placeholder field holds.
    /// </summary>
    public const float PlaceholderValue = 3;

    /// <summary>
    /// The acceleration a placeholder race gets: the base game's human value.
    /// </summary>
    public const float HumanAcceleration = 20;

    /// <summary>
    /// What <paramref name="tuning"/> gives <paramref name="race"/>, the human-sized race's footprint being <paramref name="human"/>.
    /// </summary>
    public static RaceResult Tune(RaceBody race, float human, BodyTuning tuning)
    {
        float acceleration = race.Acceleration;
        bool placeholder = tuning.FixPlaceholders && IsPlaceholder(race) && acceleration < HumanAcceleration;
        if (placeholder) acceleration = HumanAcceleration;

        var (footprint, tuned) = Profile(race.Footprint, acceleration, race.Water, race.HullX, human, tuning);
        return new RaceResult(footprint, tuned, placeholder);
    }

    /// <summary>
    /// Whether <paramref name="race"/> holds the placeholder pattern (footprint, acceleration, water avoidance and hull X, Y, Z all
    /// <see cref="PlaceholderValue"/>) and is not a base-game race.
    /// </summary>
    public static bool IsPlaceholder(RaceBody race) =>
        !race.Vanilla && race.Footprint == PlaceholderValue && race.Acceleration == PlaceholderValue && race.Water == PlaceholderValue
        && race.HullX == PlaceholderValue && race.HullY == PlaceholderValue && race.HullZ == PlaceholderValue;

    /// <summary>
    /// The profile's footprint and acceleration for a race of hull width <paramref name="hullX"/> (NaN when it has none): unchanged when the
    /// tuning is off, the footprint unknown, or (flat mode) the race water-loving.
    /// </summary>
    public static (float Footprint, float Acceleration) Profile(float footprint, float acceleration, float water, float hullX, float human,
        BodyTuning tuning)
    {
        if (!tuning.On || footprint <= 0 || human <= 0) return (footprint, acceleration);
        if (!tuning.BySize && IsWaterLoving(water)) return (footprint, acceleration);

        float size = tuning.BySize ? MathF.Max(1, footprint / human) : 1;
        return (Footprint(footprint, hullX, human, tuning), MathF.Max(acceleration, tuning.Acceleration / size));
    }

    /// <summary>
    /// A race's body footprint: the smaller of its footprint and half its hull width; its footprint when it has no hull width.
    /// </summary>
    public static float Body(float footprint, float hullX) => hullX > 0 && float.IsFinite(hullX) ? MathF.Min(footprint, hullX / 2) : footprint;

    /// <summary>
    /// A race's footprint: as it is at or below <see cref="WideFrom"/>; wider, its body footprint scaled (sized) or the human's scaled one
    /// (flat), never below <see cref="WideFrom"/> nor above its own.
    /// </summary>
    static float Footprint(float footprint, float hullX, float human, BodyTuning tuning)
    {
        if (footprint <= WideFrom) return footprint;

        float scale = Math.Clamp(tuning.Scale, 0, 1);
        float target = tuning.BySize ? Body(footprint, hullX) * scale : human * scale;
        return Math.Clamp(target, WideFrom, footprint);
    }
}
