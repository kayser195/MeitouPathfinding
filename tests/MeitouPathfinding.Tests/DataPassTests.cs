using System.Reflection;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using MeitouPathfinding.Bodies;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The data pass on made-up game data loaded by the game's own loader: which races get which changes, which files count as the base game.
/// </summary>
static class DataPassTests
{
    const string Greenlander = "17-gamedata.quack", Leviathan = "500-gamedata.base", Bonedog = "501-gamedata.base", Garru = "502-gamedata.base",
        VanillaLookalike = "503-Newwworld.mod", Fishman = "504-rebirth.mod", RealHuman = "10-Skinsuits.mod", NearMiss = "11-Skinsuits.mod",
        ModdedGiant = "12-Skinsuits.mod", ModdedDog = "13-Skinsuits.mod";

    static FcsRecord Race(string id, string name, float footprint, float acceleration, float water, float hull, bool whole = true) =>
        new()
        {
            StringId = id, Name = name, Type = (int)FcsRecordType.Race, Flags = whole ? 0u : 1u,
            Floats =
            {
                ["pathfind footprint radius"] = footprint, ["pathfind acceleration"] = acceleration, ["water avoidance"] = water,
                ["hull size X"] = hull, ["hull size Y"] = hull, ["hull size Z"] = hull,
            },
        };

    static void Write(string path, params FcsRecord[] records)
    {
        var file = new FcsFile { FileType = FcsFileType.V17 };
        file.Records.AddRange(records);
        FcsWriter.WriteFile(file, path);
    }

    /// <summary>The made-up data: a base game of four files and one mod, loaded by the game's loader.</summary>
    static GameDatabase Load(string folder)
    {
        Write(Path.Combine(folder, "gamedata.base"), Race(Greenlander, "Greenlander", 4, 20, 6, 8), Race(Leviathan, "Leviathan", 40, 3, -4, 40),
            Race(Bonedog, "Bonedog", 10, 20, 10, 10), Race(Garru, "Garru", 7, 4, 6, 15));
        Write(Path.Combine(folder, "Newwworld.mod"), Race(VanillaLookalike, "Base-game placeholder lookalike", 3, 3, 3, 3));
        Write(Path.Combine(folder, "rebirth.mod"), Race(Fishman, "Fishman", 3, 20, -3, 6));
        Write(Path.Combine(folder, "Skinsuits.mod"), Race(RealHuman, "'Real Human'", 3, 3, 3, 3), Race(NearMiss, "Near miss", 3, 3, 3, 4),
            Race(ModdedGiant, "Modded giant", 40, 3, -4, 40), Race(ModdedDog, "Modded dog", 10, 20, 10, 10));
        var order = new LoadOrder();
        foreach (string name in new[] { "gamedata.base", "Newwworld.mod", "rebirth.mod", "Skinsuits.mod" })
            order.Entries.Add(new LoadOrderEntry(name, Path.Combine(folder, name)));
        return GameDatabase.Load(order);
    }

    /// <summary>Runs the data pass through a real <see cref="ModDataContext"/>; the changes it queued by record id.</summary>
    static (BodyOutcome Outcome, Dictionary<string, FcsRecord> Changes) Pass(GameDatabase data, BodyTuning tuning)
    {
        var manifest = new CodeModManifest("MeitouPathfinding", 9, ["MeitouPathfinding.dll"], "MeitouPathfinding.PathfindingMod");
        var ctor = typeof(ModDataContext).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single();
        var context = (ModDataContext)ctor.Invoke([null, manifest, data]);
        var outcome = RaceEdits.Apply(context, tuning, detail: false);
        var changes = (IReadOnlyList<FcsRecord>)typeof(ModDataContext).GetProperty("Changes", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(context)!;
        return (outcome, changes.ToDictionary(r => r.StringId));
    }

    static void Run(Checks c, Action<Checks, GameDatabase> test)
    {
        string folder = Path.Combine(Path.GetTempPath(), "meitoupathfinding-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            test(c, Load(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    static float? Float(Dictionary<string, FcsRecord> changes, string id, string field) =>
        changes.TryGetValue(id, out var r) && r.Floats.TryGetValue(field, out float v) ? v : null;

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("base-game files are the four core files", c => Run(c, (c, data) =>
        {
            c.That(RaceEdits.IsVanilla(data.Find(Greenlander)!), "Greenlander (17-gamedata.quack in gamedata.base) is vanilla");
            c.That(RaceEdits.IsVanilla(data.Find(VanillaLookalike)!), "a Newwworld.mod race is vanilla");
            c.That(RaceEdits.IsVanilla(data.Find(Fishman)!), "a rebirth.mod race is vanilla");
            c.That(!RaceEdits.IsVanilla(data.Find(RealHuman)!), "a Skinsuits.mod race is not");
            c.Equal(4f, RaceEdits.HumanFootprint(data), "the human footprint from the data");
        })),
        ("VanillaSafe: only the placeholder races change, and only their acceleration", c => Run(c, (c, data) =>
        {
            var (outcome, changes) = Pass(data, new BodyTuning(false, 1, true, 20, true));
            c.That(changes.Keys.SequenceEqual([RealHuman]), "only 'Real Human' changed", string.Join(",", changes.Keys));
            c.Equal(20f, Float(changes, RealHuman, "pathfind acceleration") ?? -1, "'Real Human' acceleration 3 -> 20");
            c.That(changes[RealHuman].Floats.Count == 1, "no other field written");
            c.That(outcome.Placeholders == 1 && outcome.Accelerations == 1 && outcome.Footprints == 0, "outcome counts",
                $"{outcome.Placeholders}/{outcome.Accelerations}/{outcome.Footprints}");
        })),
        ("VanillaSafe with the fix off: nothing", c => Run(c, (c, data) =>
        {
            var (outcome, changes) = Pass(data, new BodyTuning(false, 1, true, 20, false));
            c.That(changes.Count == 0 && outcome.Placeholders == 0, "no change", changes.Count.ToString());
        })),
        ("Balanced: wide races to their body (half hull), humans and the small left alone", c => Run(c, (c, data) =>
        {
            var (outcome, changes) = Pass(data, new BodyTuning(true, 1f, true, 24, true));
            c.That(Float(changes, Greenlander, "pathfind footprint radius") is null, "Greenlander footprint untouched");
            c.Equal(24f, Float(changes, Greenlander, "pathfind acceleration") ?? -1, "Greenlander acceleration 24");
            c.Equal(5f, Float(changes, Bonedog, "pathfind footprint radius") ?? -1, "Bonedog 10, hull 10: 5");
            c.That(Float(changes, Garru, "pathfind footprint radius") is null, "Garru 7, hull 15: keeps 7");
            c.Equal(24f / 1.75f, Float(changes, Garru, "pathfind acceleration") ?? -1, "Garru acceleration 24 / 1.75");
            c.Equal(20f, Float(changes, Leviathan, "pathfind footprint radius") ?? -1, "Leviathan 40, hull 40 here: 20");
            c.Equal(5f, Float(changes, ModdedDog, "pathfind footprint radius") ?? -1, "a modded dog the same as the Bonedog");
            c.That(outcome.Footprints == 4, "four footprints: Bonedog, Leviathan, the modded giant and dog", outcome.Footprints.ToString());
        })),
        ("Aggressive: the body footprint x0.9, floored at 4.5, humans and the small left alone", c => Run(c, (c, data) =>
        {
            var (outcome, changes) = Pass(data, new BodyTuning(true, 0.9f, true, 30, true));
            c.That(Float(changes, Greenlander, "pathfind footprint radius") is null, "Greenlander footprint untouched");
            c.Equal(30f, Float(changes, Greenlander, "pathfind acceleration") ?? -1, "Greenlander acceleration 30");
            c.Equal(4.5f, Float(changes, Bonedog, "pathfind footprint radius") ?? -1, "Bonedog 5 x 0.9 floored to 4.5");
            c.Equal(6.3f, Float(changes, Garru, "pathfind footprint radius") ?? -1, "Garru 7 x 0.9");
            c.Equal(18f, Float(changes, Leviathan, "pathfind footprint radius") ?? -1, "Leviathan 20 x 0.9 (sized)");
            c.That(Float(changes, Leviathan, "pathfind acceleration") is null, "Leviathan acceleration 3 kept");
            c.That(Float(changes, Fishman, "pathfind footprint radius") is null, "fishman footprint untouched");
            c.That(Float(changes, VanillaLookalike, "pathfind footprint radius") is null, "vanilla lookalike footprint untouched");
            c.Equal(30f, Float(changes, VanillaLookalike, "pathfind acceleration") ?? -1, "vanilla lookalike gets the profile's 30, not the fix");
            c.Equal(30f, Float(changes, RealHuman, "pathfind acceleration") ?? -1, "'Real Human' 30");
            c.Equal(30f, Float(changes, NearMiss, "pathfind acceleration") ?? -1, "near miss: the profile's 30");
            c.That(outcome.Placeholders == 1, "one placeholder race fixed", outcome.Placeholders.ToString());
            foreach (var change in changes.Values)
                if (change.Floats.TryGetValue("pathfind footprint radius", out float f))
                    c.That(f >= RaceRule.WideFrom, $"{change.Name}: footprint {f} not under 4.5");
            c.That(changes.Values.All(r => !r.Floats.ContainsKey("water avoidance") && !r.Floats.ContainsKey("hull size X")),
                "no water or hull written");
        })),
        ("flat mode: water-loving races untouched, wide land races 4.5", c => Run(c, (c, data) =>
        {
            var (_, changes) = Pass(data, new BodyTuning(true, 0.9f, false, 30, true));
            c.That(!changes.ContainsKey(Leviathan), "Leviathan untouched");
            c.That(!changes.ContainsKey(ModdedGiant), "a modded amphibious giant untouched");
            c.That(!changes.ContainsKey(Fishman), "fishman untouched");
            c.Equal(4.5f, Float(changes, Bonedog, "pathfind footprint radius") ?? -1, "Bonedog 4.5");
            c.Equal(4.5f, Float(changes, ModdedDog, "pathfind footprint radius") ?? -1, "modded dog 4.5");
            c.Equal(30f, Float(changes, Garru, "pathfind acceleration") ?? -1, "Garru 30");
        })),
    ];
}
