using System.Globalization;

namespace MeitouPathfinding.Bodies;

/// <summary>
/// The race tuning of one start: whether the profile's footprint and acceleration apply (<see cref="On"/>), the wide-race footprint scale,
/// whether races are sized, the acceleration target, and the placeholder fix, which applies on its own.
/// </summary>
readonly record struct BodyTuning(bool On, float Scale, bool BySize, float Acceleration, bool FixPlaceholders)
{
    /// <summary>
    /// The tuning <paramref name="s"/> asks for.
    /// </summary>
    public static BodyTuning From(PathfindingSettings s) =>
        new(s.TuneBodies, s.WideFootprintScale, s.ScaleBySize, s.Acceleration, s.FixPlaceholderRaces);

    /// <summary>
    /// The tuning in words, for the log and the "In force" rows.
    /// </summary>
    public string Describe()
    {
        string placeholders = FixPlaceholders ? "placeholder races fixed" : "placeholder races as in the data";
        if (!On) return "base game values, " + placeholders;

        string footprint = BySize
            ? "races wider than 4.5 x" + Num(Scale) + " (at least 4.5)"
            : "races wider than 4.5 set to 4.5 (flat, amphibious left alone)";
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
/// it; acceleration only rises; the placeholder fix raises acceleration alone.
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
    /// The <c>water avoidance</c> at and below which a race is amphibious (fishmen −3, leviathans −4, raptors and turtles −10).
    /// </summary>
    public const float AmphibiousAt = -2;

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

        var (footprint, tuned) = Profile(race.Footprint, acceleration, race.Water, human, tuning);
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
    /// The profile's footprint and acceleration for a race: unchanged when the tuning is off, the footprint unknown, or (flat mode) the race
    /// amphibious.
    /// </summary>
    public static (float Footprint, float Acceleration) Profile(float footprint, float acceleration, float water, float human, BodyTuning tuning)
    {
        if (!tuning.On || footprint <= 0 || human <= 0) return (footprint, acceleration);
        if (!tuning.BySize && water <= AmphibiousAt) return (footprint, acceleration);

        float size = tuning.BySize ? MathF.Max(1, footprint / human) : 1;
        return (Footprint(footprint, human, tuning), MathF.Max(acceleration, tuning.Acceleration / size));
    }

    /// <summary>
    /// A race's footprint: as it is at or below <see cref="WideFrom"/>; wider, scaled (sized) or the human's scaled one (flat), never below
    /// <see cref="WideFrom"/> nor above its own.
    /// </summary>
    static float Footprint(float footprint, float human, BodyTuning tuning)
    {
        if (footprint <= WideFrom) return footprint;

        float scale = Math.Clamp(tuning.Scale, 0, 1);
        float target = tuning.BySize ? footprint * scale : human * scale;
        return Math.Clamp(target, WideFrom, footprint);
    }
}
