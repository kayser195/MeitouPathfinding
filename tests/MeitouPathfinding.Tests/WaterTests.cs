using System.Text;
using Meitou.Data.Gameplay.Bodies;
using MeitouPathfinding.Routes;

namespace MeitouPathfinding.Tests;

/// <summary>
/// <see cref="HazardRule"/>: Balanced lifts only races under 6, Aggressive every land race under 30, amphibious races never; and the route command.
/// </summary>
static class WaterTests
{
    static readonly RouteTuning Balanced = new(true, 9, 6, false, 0.3f), Aggressive = new(true, 30, 30, true, 0.36f), Off = new(false, 9, 6, false, 0.3f);

    static float Factor(float raw, RouteTuning tuning, bool player = false) =>
        HazardRule.Factor(new RaceData { WaterAvoidanceRaw = raw }, player, tuning);

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Balanced lifts only water avoidance under 6, to 9", c =>
        {
            c.Equal(10f, Factor(5, Balanced), "hivers 5 -> 9 (factor 10)");
            c.Equal(10f, Factor(4, Balanced), "Scorchlander 4 -> 9");
            c.Equal(10f, Factor(0, Balanced), "Beak Thing 0 -> 9");
            c.Equal(10f, Factor(-1, Balanced), "Crab -1 (a land race) -> 9");
            c.Equal(7f, Factor(6, Balanced), "Greenlander 6 keeps its own (factor 7)");
            c.Equal(9f, Factor(8, Balanced), "8 keeps its own");
            c.Equal(11f, Factor(10, Balanced), "Shek 10 keeps its own");
            c.Equal(5f, Factor(5, Balanced, player: true), "the player's own count half");
        }),
        ("Aggressive lifts every land race under 30", c =>
        {
            c.Equal(31f, Factor(6, Aggressive), "Greenlander 6 -> 30");
            c.Equal(31f, Factor(10, Aggressive), "Shek 10 -> 30");
            c.Equal(31f, Factor(-1, Aggressive), "Crab -1 -> 30");
            c.Equal(41f, Factor(40, Aggressive), "a race already at 40 keeps it");
        }),
        ("amphibious races keep their own", c =>
        {
            foreach (float raw in new[] { -2f, -3f, -4f, -10f })
            {
                c.Equal(1 / (1 - raw), Factor(raw, Balanced), $"{raw} at Balanced");
                c.Equal(1 / (1 - raw), Factor(raw, Aggressive), $"{raw} at Aggressive");
            }
        }),
        ("off: the game's values", c =>
        {
            c.Equal(6f, Factor(5, Off), "hivers 5 keep factor 6");
            c.Equal(3.5f, Factor(6, Off, player: true), "a player's Greenlander 3.5, as in the base game");
        }),
        ("the route command keeps every field", c =>
        {
            var codec = new RouteTuningCodec();
            foreach (var tuning in new[] { Balanced, Aggressive, Off, new RouteTuning(true, 12.5f, 40, true, 0.1f) })
            {
                using var stream = new MemoryStream();
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true)) codec.Write(writer, new RouteTuningCommand(tuning) { Tick = 42 });
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                var back = codec.Read(reader, 42);
                c.That(back.Tuning == tuning && back.Tick == 42, "round trip " + tuning, back.Tuning.ToString());
            }
        }),
        ("the words say water avoidance, never acid", c =>
        {
            c.That(!Balanced.Describe().Contains("acid"), "Balanced", Balanced.Describe());
            c.That(Balanced.Describe().StartsWith("water avoidance 9 for land races under 6"), "Balanced", Balanced.Describe());
            c.That(Off.Describe().StartsWith("water avoidance as the races' data"), "off", Off.Describe());
            foreach (var property in typeof(PathfindingSettings).GetProperties())
                if (property.GetCustomAttributes(typeof(Meitou.Modding.SettingAttribute), false) is [Meitou.Modding.SettingAttribute about])
                {
                    c.That(!(about.Label + about.Hint).Contains("acid", StringComparison.OrdinalIgnoreCase), $"setting {property.Name} says no acid");
                    c.That(!(about.Label + about.Hint).Contains("squads together", StringComparison.OrdinalIgnoreCase),
                        $"setting {property.Name} claims no squad keeping");
                }
        }),
    ];
}
