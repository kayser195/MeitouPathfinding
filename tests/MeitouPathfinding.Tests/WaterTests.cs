using System.Text;
using Meitou.Data.Gameplay.Bodies;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Tests;

/// <summary>
/// <see cref="HazardRule"/>: Balanced lifts only races under 6 to 6, Aggressive every land race under 10 to 10, water-loving races (any negative
/// value) never; and the route command.
/// </summary>
static class WaterTests
{
    static readonly RouteTuning Balanced = new(true, 6, 6, false, 0.3f), Aggressive = new(true, 10, 10, false, 0.3f), Off = new(false, 6, 6, false, 0.3f),
        Aggressive1x = new(true, 30, 30, true, 0.36f);

    static float Factor(float raw, RouteTuning tuning, bool player = false) =>
        HazardRule.Factor(new RaceData { WaterAvoidanceRaw = raw }, player, tuning);

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Balanced lifts only water avoidance under 6, to 6", c =>
        {
            c.Equal(7f, Factor(5, Balanced), "hivers 5 -> 6 (factor 7)");
            c.Equal(7f, Factor(4, Balanced), "Scorchlander 4 -> 6");
            c.Equal(7f, Factor(0, Balanced), "Beak Thing, Cage Beast, robot spiders 0 -> 6 (animals and robots are land races)");
            c.Equal(7f, Factor(2, Balanced), "Skimmer, Cannibal 2 -> 6");
            c.Equal(0.5f, Factor(-1, Balanced), "Crab -1 is water-loving: keeps its own (factor 0.5)");
            c.Equal(7f, Factor(6, Balanced), "Greenlander 6 keeps its own (factor 7)");
            c.Equal(9f, Factor(8, Balanced), "skeletons 8 keep their own");
            c.Equal(11f, Factor(10, Balanced), "Shek 10 keeps its own");
            c.Equal(3.5f, Factor(5, Balanced, player: true), "the player's own count half");
        }),
        ("Aggressive lifts every land race under 10, to 10", c =>
        {
            c.Equal(11f, Factor(6, Aggressive), "Greenlander 6 -> 10");
            c.Equal(11f, Factor(8, Aggressive), "skeletons and Hive Princes 8 -> 10 (acid-immune races too)");
            c.Equal(11f, Factor(0, Aggressive), "Beak Thing 0 -> 10");
            c.Equal(11f, Factor(10, Aggressive), "Shek 10 keeps 10");
            c.Equal(0.5f, Factor(-1, Aggressive), "Crab -1 keeps its own");
            c.Equal(41f, Factor(40, Aggressive), "a race already at 40 keeps it");
            c.Equal(0.5f, Factor(-1, Aggressive1x), "even at 1.x's 30 under 30 the Crab keeps its own (1.x lifted it to 30)");
        }),
        ("water-loving races keep their own", c =>
        {
            foreach (float raw in new[] { -0.5f, -1f, -2f, -3f, -4f, -10f })
            {
                c.Equal(1 / (1 - raw), Factor(raw, Balanced), $"{raw} at Balanced");
                c.Equal(1 / (1 - raw), Factor(raw, Aggressive), $"{raw} at Aggressive");
            }
        }),
        ("off: the game's values", c =>
        {
            c.Equal(6f, Factor(5, Off), "hivers 5 keep factor 6");
            c.Equal(0.5f, Factor(-1, Off), "the Crab 0.5");
            c.Equal(3.5f, Factor(6, Off, player: true), "a player's Greenlander 3.5, as in the base game");
        }),
        ("the route command keeps every field", c =>
        {
            var codec = new RouteTuningCodec();
            foreach (var tuning in new[] { Balanced, Aggressive, Off, Aggressive1x, new RouteTuning(true, 12.5f, 40, true, 0.1f) })
            {
                using var stream = new MemoryStream();
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true)) codec.Write(writer, new RouteTuningCommand(tuning) { Tick = 42 });
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                var back = codec.Read(reader, 42);
                c.That(back.Tuning == tuning && back.Tick == 42, "round trip " + tuning, back.Tuning.ToString());
            }
        }),
        ("the water settings' words say water avoidance, never acid (acid is the hazard layer's, 2.1.0)", c =>
        {
            c.That(!Balanced.Describe().Contains("acid"), "Balanced", Balanced.Describe());
            c.That(Balanced.Describe().StartsWith("water avoidance 6 for land races under 6"), "Balanced", Balanced.Describe());
            c.That(Aggressive.Describe() == "water avoidance 10 for land races under 10; road preference as the factions'", "Aggressive", Aggressive.Describe());
            c.That(Off.Describe().StartsWith("water avoidance as the races' data"), "off", Off.Describe());
            foreach (var property in typeof(PathfindingSettings).GetProperties())
                if (property.GetCustomAttributes(typeof(Meitou.Modding.SettingAttribute), false) is [Meitou.Modding.SettingAttribute about])
                {
                    bool hazard = SavedSettings.HazardKeys.Contains(property.Name) || property.Name == nameof(PathfindingSettings.HazardRow);
                    c.That(hazard || !(about.Label + about.Hint).Contains("acid", StringComparison.OrdinalIgnoreCase), $"setting {property.Name} says no acid");
                    c.That(!(about.Label + about.Hint).Contains("squads together", StringComparison.OrdinalIgnoreCase),
                        $"setting {property.Name} claims no squad keeping");
                }
        }),
    ];
}
