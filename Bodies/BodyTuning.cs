using System.Globalization;

namespace MeitouPathfinding.Bodies;

/// <summary>
/// What the data pass does to the races: the settings it reads, as one value to compare the next start's with.
/// </summary>
readonly record struct BodyTuning(bool On, float HumanFootprint, bool BySize, float Acceleration)
{
    /// <summary>
    /// The body settings of <paramref name="s"/>.
    /// </summary>
    public static BodyTuning From(PathfindingSettings s) => new(s.TuneBodies, s.HumanFootprint, s.ScaleBySize, s.Acceleration);

    /// <summary>
    /// The tuning in words, for the "In force" row and the log.
    /// </summary>
    public string Describe()
    {
        if (!On) return "base game values";

        string footprint = "human footprint " + Num(HumanFootprint) + (BySize ? " (others by size)" : " (flat)");
        string acceleration = "acceleration at least " + Num(Acceleration) + (BySize ? " (less for large races)" : "");
        return footprint + ", " + acceleration;
    }

    /// <summary>
    /// A number as the page shows it: invariant, at most two decimals.
    /// </summary>
    public static string Num(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>
/// The per-race rule (Dimencia's Pathfinding Fix generalised): a RACE's <c>pathfind footprint radius</c> and <c>pathfind acceleration</c> from its
/// own values and the human's. Dimencia's mod gives 44 listed races footprint 2.5 and acceleration 30 whatever their size (a Beak Thing 16 -> 2.5, a
/// bull's acceleration 4 -> 30); here a race's size is its footprint over the human's, and with scaling on a larger race keeps that size and gets
/// the acceleration target divided by it. Neither number is ever made worse than the data's: a footprint never grows, an acceleration never drops.
/// </summary>
static class RaceRule
{
    /// <summary>
    /// The RACE defaults the game reads when a field is missing (<c>RaceData</c>: footprint 4, acceleration 20).
    /// </summary>
    public const float DefaultFootprint = 4, DefaultAcceleration = 20;

    /// <summary>
    /// The least footprint scaling gives a race (a smaller race keeps its own); below it paths hug walls a body cannot pass.
    /// </summary>
    public const float MinFootprint = 2;

    /// <summary>
    /// The tuned footprint and acceleration of a race with <paramref name="footprint"/> and <paramref name="acceleration"/>, the human race's
    /// footprint being <paramref name="human"/>; the race's own values when <paramref name="tuning"/> is off or the footprint is not positive.
    /// </summary>
    public static (float Footprint, float Acceleration) Tune(float footprint, float acceleration, float human, BodyTuning tuning)
    {
        if (!tuning.On || footprint <= 0 || human <= 0) return (footprint, acceleration);

        float size = tuning.BySize ? MathF.Max(1, footprint / human) : 1;
        float tunedFootprint = tuning.BySize ? Scaled(footprint, human, tuning.HumanFootprint) : MathF.Min(footprint, tuning.HumanFootprint);
        return (tunedFootprint, MathF.Max(acceleration, tuning.Acceleration / size));
    }

    /// <summary>
    /// <paramref name="footprint"/> times the human's change, held between the floor (or the race's own when smaller) and the race's own.
    /// </summary>
    static float Scaled(float footprint, float human, float humanTuned) =>
        Math.Clamp(footprint * humanTuned / human, MathF.Min(footprint, MinFootprint), footprint);
}
