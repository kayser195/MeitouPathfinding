using MeitouPathfinding.Bodies;

namespace MeitouPathfinding.Tests;

/// <summary>
/// <see cref="RaceRule"/>: the body footprint (half hull, 2.0.0), the 4.5 floor, races at or below it, flat mode, water-loving races and the
/// placeholder fix.
/// </summary>
static class RuleTests
{
    /// <summary>The profiles' tunings (placeholder fix on), and flat mode at Aggressive.</summary>
    static readonly BodyTuning VanillaSafe = new(false, 1f, true, 20, true),
        Balanced = new(true, 1f, true, 24, true),
        Aggressive = new(true, 0.9f, true, 30, true),
        Flat = new(true, 0.9f, false, 30, true);

    const float Human = 4;

    static RaceBody Race(float footprint, float acceleration = 20, float water = 6, float hull = 10, bool vanilla = true) =>
        new(footprint, acceleration, water, hull, hull, hull, vanilla);

    static RaceBody Placeholder(bool vanilla = false) => new(3, 3, 3, 3, 3, 3, vanilla);

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("wide races get their body footprint (half hull), times the scale, never below 4.5", c =>
        {
            // The base data's values (results/presets-200-measure-report.md, section 5).
            c.Equal(5f, RaceRule.Tune(Race(10, 20, 10, hull: 10), Human, Balanced).Footprint, "Bonedog 10, hull 10, at Balanced: 5");
            c.Equal(4.5f, RaceRule.Tune(Race(10, 20, 10, hull: 10), Human, Aggressive).Footprint, "Bonedog at Aggressive: 4.5 floored");
            c.Equal(7f, RaceRule.Tune(Race(7, 4, 6, hull: 15), Human, Balanced).Footprint, "Garru 7, hull 15 (half 7.5): keeps 7");
            c.Equal(6.3f, RaceRule.Tune(Race(7, 4, 6, hull: 15), Human, Aggressive).Footprint, "Garru at Aggressive: 7 x 0.9");
            c.Equal(9f, RaceRule.Tune(Race(16, 5, 0, hull: 18), Human, Balanced).Footprint, "Beak Thing 16, hull 18, at Balanced: 9");
            c.Equal(8.1f, RaceRule.Tune(Race(16, 5, 0, hull: 18), Human, Aggressive).Footprint, "Beak Thing at Aggressive: 8.1");
            c.Equal(37.5f, RaceRule.Tune(Race(40, 3, -4, hull: 75), Human, Balanced).Footprint, "Leviathan 40, hull 75, at Balanced: 37.5");
            c.Equal(33.75f, RaceRule.Tune(Race(40, 3, -4, hull: 75), Human, Aggressive).Footprint, "Leviathan at Aggressive: 33.75");
            c.Equal(17.5f, RaceRule.Tune(Race(24, 5, 0, hull: 35), Human, Balanced).Footprint, "Cage Beast 24, hull 35: 17.5");
            c.Equal(25f, RaceRule.Tune(Race(25, 5, -10, hull: 50), Human, Balanced).Footprint, "Swamp Turtle 25, hull 50: keeps 25");
            c.Equal(10f, RaceRule.Tune(Race(10, 20, -1, hull: 25), Human, Balanced).Footprint, "Crab 10, hull 25: keeps 10");
            c.Equal(9f, RaceRule.Tune(Race(10, 20, -1, hull: 25), Human, Aggressive).Footprint, "Crab at Aggressive: 9");
            c.Equal(4.5f, RaceRule.Tune(Race(6, 20, 10, hull: 6), Human, Aggressive).Footprint, "a 6-wide race with hull 6 at Aggressive: 2.7 floored to 4.5");
            c.Equal(12f, RaceRule.Tune(Race(12, 20, 10, hull: float.NaN), Human, Balanced).Footprint, "no hull width: its own footprint");
            c.Equal(10.8f, RaceRule.Tune(Race(12, 20, 10, hull: float.NaN), Human, Aggressive).Footprint, "no hull width at Aggressive: own x 0.9");
            c.Equal(12f, RaceRule.Tune(Race(12, 20, 10, hull: 0), Human, Balanced).Footprint, "hull 0: its own footprint");
            c.Equal(5f, RaceRule.Body(10, 10), "the body footprint: the smaller of footprint and half hull");
        }),
        ("no footprint over 4.5 ends under it, at any scale, sized or flat", c =>
        {
            int below = 0, wider = 0, cases = 0;
            foreach (bool bySize in new[] { true, false })
                for (float scale = 0.5f; scale <= 1.0001f; scale += 0.0625f)
                    for (float footprint = 4.51f; footprint < 60; footprint += 0.37f)
                        foreach (float water in new[] { -10f, -1f, 0f, 6f })
                        {
                            foreach (float hull in new[] { 1f, 9.5f, 30f, 200f, float.NaN })
                            {
                            var result = RaceRule.Tune(Race(footprint, 20, water, hull), Human, new BodyTuning(true, scale, bySize, 30, true));
                            cases++;
                            if (result.Footprint < RaceRule.WideFrom) below++;
                            if (result.Footprint > footprint) wider++;
                            }
                        }
            c.That(below == 0, $"no race ends under 4.5 ({cases} cases)", below.ToString());
            c.That(wider == 0, "no race is made wider", wider.ToString());
        }),
        ("races at 4.5 or below keep their footprint", c =>
        {
            foreach (var tuning in new[] { Balanced, Aggressive, Flat })
            {
                c.Equal(4.5f, RaceRule.Tune(Race(4.5f), Human, tuning).Footprint, $"exactly 4.5 ({tuning.Scale}, sized {tuning.BySize})");
                c.Equal(4f, RaceRule.Tune(Race(4), Human, tuning).Footprint, "a human, 4");
                c.Equal(2.6f, RaceRule.Tune(Race(2.6f), Human, tuning).Footprint, "----edad, 2.6");
                c.Equal(3f, RaceRule.Tune(Race(3, 20, -3), Human, tuning).Footprint, "a fishman, 3");
            }
        }),
        ("acceleration keeps the profile behaviour", c =>
        {
            c.Equal(24f, RaceRule.Tune(Race(4), Human, Balanced).Acceleration, "a human at Balanced");
            c.Equal(30f, RaceRule.Tune(Race(4), Human, Aggressive).Acceleration, "a human at Aggressive");
            c.Equal(24f / 1.75f, RaceRule.Tune(Race(7, 4), Human, Balanced).Acceleration, "Garru (size 1.75: its own footprint, not the body's) at Balanced");
            c.Equal(30f / 1.75f, RaceRule.Tune(Race(7, 4), Human, Aggressive).Acceleration, "Garru at Aggressive");
            c.Equal(20f, RaceRule.Tune(Race(10), Human, Balanced).Acceleration, "Bonedog keeps 20 (24 / 2.5 is less)");
            c.Equal(20f, RaceRule.Tune(Race(4), Human, VanillaSafe).Acceleration, "VanillaSafe leaves a human's 20");
            c.Equal(4f, RaceRule.Tune(Race(7, 4), Human, VanillaSafe).Acceleration, "VanillaSafe leaves Garru's 4");
            c.Equal(7f, RaceRule.Tune(Race(7, 4), Human, VanillaSafe).Footprint, "VanillaSafe leaves Garru's footprint");
        }),
        ("water-loving races (any negative water avoidance): sized like any race, untouched in flat mode", c =>
        {
            var leviathan = Race(40, 3, -4, hull: 75);
            var flat = RaceRule.Tune(leviathan, Human, Flat);
            c.Equal(40f, flat.Footprint, "flat: Leviathan keeps 40 (was 2.5 in 1.0.0)");
            c.Equal(3f, flat.Acceleration, "flat: Leviathan keeps acceleration 3 (was 30 in 1.0.0)");
            var raptor = RaceRule.Tune(Race(6, 20, -10), Human, Flat);
            c.Equal(6f, raptor.Footprint, "flat: River Raptor keeps 6");
            c.Equal(20f, raptor.Acceleration, "flat: River Raptor keeps 20");
            var fishman = RaceRule.Tune(Race(3, 20, -3), Human, Flat);
            c.Equal(20f, fishman.Acceleration, "flat: a fishman keeps 20 (amphibious, left alone)");

            var sized = RaceRule.Tune(leviathan, Human, Aggressive);
            c.Equal(33.75f, sized.Footprint, "sized: Leviathan 37.5 x 0.9");
            c.Equal(3f, sized.Acceleration, "sized: Leviathan keeps acceleration 3 (30 / 10 is 3)");
            c.Equal(4.5f, RaceRule.Tune(Race(6, 20, -10, hull: 10), Human, Aggressive).Footprint, "sized: River Raptor 6 (hull 10) to 4.5");
            c.That(RaceRule.IsWaterLoving(-1) && RaceRule.IsWaterLoving(-0.5f) && !RaceRule.IsWaterLoving(0) && !RaceRule.IsWaterLoving(6),
                "water-loving: any negative value; 0 and above are land races");
            var crab = RaceRule.Tune(Race(10, 20, -1, hull: 25), Human, Flat);
            c.Equal(10f, crab.Footprint, "flat: the Crab (-1) is water-loving now and keeps 10 (1.x gave 4.5)");
            c.Equal(20f, crab.Acceleration, "flat: the Crab keeps 20");
        }),
        ("flat mode gives wide races 4.5 and every land race the full acceleration", c =>
        {
            var bonedog = RaceRule.Tune(Race(10), Human, Flat);
            c.Equal(4.5f, bonedog.Footprint, "Bonedog 10 to 4.5 (human 4 x 0.9 = 3.6, floored)");
            c.Equal(30f, bonedog.Acceleration, "Bonedog acceleration 30");
            var beak = RaceRule.Tune(Race(16, 5, 0), Human, Flat);
            c.Equal(4.5f, beak.Footprint, "Beak Thing 16 to 4.5");
            c.Equal(30f, beak.Acceleration, "Beak Thing 5 to 30");
            c.Equal(4f, RaceRule.Tune(Race(4), Human, Flat).Footprint, "a human keeps 4 (1.0.0 gave 2.5)");
            c.Equal(30f, RaceRule.Tune(Race(4), Human, Flat).Acceleration, "a human's acceleration 30");
            c.Equal(4.5f, RaceRule.Tune(Race(10), Human, new BodyTuning(true, 1, false, 24, true)).Footprint, "flat at scale 1 still 4.5 (human 4 under the floor)");
            c.Equal(4.5f, RaceRule.Tune(Race(16, 5, 0, hull: 200), Human, Flat).Footprint, "flat ignores the hull: a Beak Thing with a huge hull 4.5");
        }),
        ("placeholder races: pattern match", c =>
        {
            c.That(RaceRule.IsPlaceholder(Placeholder()), "3/3/3/3/3/3, modded: a placeholder");
            c.That(!RaceRule.IsPlaceholder(Placeholder(vanilla: true)), "the same values in a base-game race: not one");
            c.That(!RaceRule.IsPlaceholder(new RaceBody(3, 3, 3, 3, 4, 3, false)), "hull Y 4: not one");
            c.That(!RaceRule.IsPlaceholder(new RaceBody(3, 3, 2, 3, 3, 3, false)), "water 2: not one");
            c.That(!RaceRule.IsPlaceholder(new RaceBody(4, 3, 3, 3, 3, 3, false)), "footprint 4: not one");
            c.That(!RaceRule.IsPlaceholder(new RaceBody(3, 3, 3, float.NaN, float.NaN, float.NaN, false)), "no hull: not one");
            c.That(!RaceRule.IsPlaceholder(new RaceBody(40, 3, -4, 40, 40, 40, false)), "a Leviathan-like modded giant (acceleration 3): not one");
        }),
        ("placeholder races: acceleration 20 and nothing else, in every profile", c =>
        {
            foreach (var (name, tuning) in new[] { ("VanillaSafe", VanillaSafe), ("Balanced", Balanced), ("Aggressive", Aggressive), ("flat", Flat) })
            {
                var result = RaceRule.Tune(Placeholder(), Human, tuning);
                c.That(result.PlaceholderFixed, $"{name}: fixed");
                c.Equal(3f, result.Footprint, $"{name}: footprint stays 3");
                c.Equal(MathF.Max(20, tuning.On ? tuning.Acceleration : 0), result.Acceleration, $"{name}: acceleration");
            }

            c.Equal(20f, RaceRule.Tune(Placeholder(), Human, VanillaSafe).Acceleration, "VanillaSafe: exactly the human's 20");
            var vanilla = RaceRule.Tune(Placeholder(vanilla: true), Human, VanillaSafe);
            c.That(!vanilla.PlaceholderFixed, "a base-game race with the pattern is not fixed");
            c.Equal(3f, vanilla.Acceleration, "a base-game race keeps 3");
            c.Equal(3f, RaceRule.Tune(Race(40, 3, -4), Human, VanillaSafe).Acceleration, "Leviathan keeps 3 under VanillaSafe");
            c.Equal(3f, RaceRule.Tune(Race(40, 3, -4), Human, Balanced).Acceleration, "Leviathan keeps 3 under Balanced");
        }),
        ("placeholder fix off", c =>
        {
            var off = VanillaSafe with { FixPlaceholders = false };
            var result = RaceRule.Tune(Placeholder(), Human, off);
            c.That(!result.PlaceholderFixed, "not fixed");
            c.Equal(3f, result.Acceleration, "VanillaSafe with the fix off: acceleration 3");
            c.Equal(24f, RaceRule.Tune(Placeholder(), Human, Balanced with { FixPlaceholders = false }).Acceleration,
                "Balanced with the fix off: the profile's 24 still applies");
            c.That(!RaceRule.Tune(Placeholder(), Human, Balanced with { FixPlaceholders = false }).PlaceholderFixed, "and is not counted as a fix");
        }),
        ("the tuning's description", c =>
        {
            c.That(VanillaSafe.Describe() == "base game values, placeholder races fixed", "VanillaSafe", VanillaSafe.Describe());
            c.That(Balanced.Describe().StartsWith("races wider than 4.5 at the smaller of footprint and half hull (at least 4.5), acceleration at least 24"),
                "Balanced", Balanced.Describe());
            c.That(Aggressive.Describe().StartsWith("races wider than 4.5 at the smaller of footprint and half hull x0.9 (at least 4.5), acceleration at least 30"),
                "Aggressive", Aggressive.Describe());
            c.That(Flat.Describe().Contains("water-loving left alone"), "flat", Flat.Describe());
        }),
    ];
}
