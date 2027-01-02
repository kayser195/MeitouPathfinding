using System.Reflection;
using Meitou.Modding;
using Meitou.Simulation;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The path fixes' chain in one process: a settings file's values loaded into the game's own settings group, the mod's upgrade of an older layout,
/// the profiles, the host side's frame step with the real link, the command written and read back by its codec as the network does, queued on a
/// real world whose path-fix system is told ready (a load or a new game) and runs a tick, and the fixes then in force in that world.
/// </summary>
static class ChainTests
{
    const string ModId = "MeitouPathfinding";

    /// <summary>The settings files of the starts: a 1.2.2 file of each profile (layout 2), a fresh install, a 1.3.x file (layout 3).</summary>
    static readonly (string Name, Dictionary<string, string> Saved, bool On)[] Starts =
    [
        ("1.2.2 Aggressive file", new() { ["SettingsLayout"] = "2", ["Profile"] = "Aggressive", ["Acceleration"] = "30", ["HazardAvoidance"] = "30",
            ["PlayerRoads"] = "true", ["RoadPreference"] = "0.36", ["WideFootprintScale"] = "0.625", ["HazardLiftBelow"] = "30" }, true),
        ("1.2.2 Balanced file", new() { ["SettingsLayout"] = "2" }, true),
        ("1.2.2 VanillaSafe file", new() { ["SettingsLayout"] = "2", ["Profile"] = "VanillaSafe", ["TuneBodies"] = "false", ["AvoidHazards"] = "false",
            ["Acceleration"] = "20", ["HazardAvoidance"] = "6", ["WideFootprintScale"] = "1", ["HazardLiftBelow"] = "6" }, false),
        ("1.2.2 Custom file", new() { ["SettingsLayout"] = "2", ["Profile"] = "Custom", ["Acceleration"] = "26", ["HazardAvoidance"] = "12" }, true),
        ("fresh install", new(), true),
        ("1.3.0 Aggressive file", new() { ["SettingsLayout"] = "3", ["Profile"] = "Aggressive", ["Acceleration"] = "30", ["HazardAvoidance"] = "30",
            ["PlayerRoads"] = "true", ["RoadPreference"] = "0.36", ["WideFootprintScale"] = "0.625", ["HazardLiftBelow"] = "30" }, true),
        ("1.3.0 file, its back-off switched off by the player", new() { ["SettingsLayout"] = "3", ["Profile"] = "Custom", ["BackOffUnreachable"] = "false" },
            true),
    ];

    /// <summary>The mod's side as Initialize builds it, on a settings group loaded from <paramref name="saved"/>.</summary>
    sealed class Mod
    {
        public readonly PathfindingSettings Settings = new();
        public readonly ModSettingsGroup Group;
        public readonly ProfileSync Profiles;
        public readonly PathFixLink Fixes;
        public readonly HazardLink Hazards;
        public readonly HostSide Host;
        public readonly WorldCounter Worlds = new();
        public readonly List<SimCommand> Sent = [];
        public long Tick;

        public Mod(Dictionary<string, string> saved)
        {
            Group = (ModSettingsGroup)typeof(ModSettingsGroup)
                .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(string), typeof(object)])!
                .Invoke([ModId, ModId, Settings]);
            typeof(ModSettingsGroup).GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(Group, [saved]);
            Profiles = new ProfileSync(Group, Settings);
            var migration = SavedSettings.Plan(Settings);
            if (migration.Changes.Count == 0) Profiles.Reconcile();
            var routes = new RouteLink(Settings, Worlds, Sent.Add, () => Tick);
            Fixes = new PathFixLink(Settings, Worlds, Sent.Add, () => Tick);
            Hazards = new HazardLink(Settings, Worlds, Sent.Add, () => Tick);
            Host = new HostSide(Settings, Profiles, routes, Fixes, Hazards, new OverlappingMods([], _ => { }), null, migration, _ => { });
            Host.Refresh();
            Group.Changed += Host.Changed;   // as Initialize wires it: a changed profile applies its preset
        }
    }

    /// <summary>A world with the path-fix system only (open ground), told ready as a load or a new game tells it.</summary>
    static World NewWorld(Mod mod, bool fromSave)
    {
        var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, new OpenGroundWalkability((_, _) => 0f), [new PathFixSystem()]);
        world.TellReady(fromSave);
        mod.Worlds.Next();   // the routes system's Ready does this in the game
        return world;
    }

    /// <summary>The host's frame step, then the commands it queued sent over the codec onto the world, then one tick.</summary>
    static void Frame(Mod mod, World world)
    {
        mod.Tick = world.Tick;
        mod.Host.Step(titleOpen: false);
        var codec = new PathFixCodec();
        foreach (var command in mod.Sent.OfType<PathFixCommand>())
        {
            using var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) codec.Write(w, command);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            world.Commands.Enqueue(codec.Read(r, command.Tick));
        }
        mod.Sent.Clear();
        world.RunTick();
    }

    static PathFix AllFixes(bool on) => on ? PathFix.All : PathFix.None;

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("chain: every start's settings reach the world's fixes", c =>
        {
            foreach (var (name, saved, on) in Starts)
            {
                var mod = new Mod(saved);
                var expected = AllFixes(on);
                foreach (bool fromSave in new[] { true, false })
                {
                    using var world = NewWorld(mod, fromSave);
                    c.That(PathFixes.TuningOf(world) == PathFix.None, $"{name}: a world starts without the fixes");
                    Frame(mod, world);
                    Frame(mod, world);
                    var got = PathFixes.TuningOf(world);
                    c.That(got == expected, $"{name} ({(fromSave ? "load" : "new game")}): the world's fixes {expected}", got.ToString());
                    mod.Host.Refresh();
                    c.That(PathFixes.Applied == expected && mod.Settings.Shown.PathFixes.Contains("wait for followers off") == !on, $"{name}: the row says so",
                        mod.Settings.Shown.PathFixes);
                }
                c.That(mod.Settings.SettingsLayout == PathfindingSettings.CurrentLayout, $"{name}: the file is carried to layout {PathfindingSettings.CurrentLayout}");
            }
        }),
        ("chain: a second world (load from a running world) gets the switches again", c =>
        {
            var mod = new Mod(new() { ["SettingsLayout"] = "3", ["Profile"] = "Balanced" });
            using (var first = NewWorld(mod, fromSave: true))
            {
                Frame(mod, first);
                c.That(PathFixes.TuningOf(first) == AllFixes(true), "the first world has them");
            }
            using var second = NewWorld(mod, fromSave: true);
            c.That(PathFixes.TuningOf(second) == PathFix.None, "a loaded world starts without them");
            Frame(mod, second);
            c.That(PathFixes.TuningOf(second) == AllFixes(true), "and gets them at the next frame", PathFixes.TuningOf(second).ToString());
        }),
        ("chain: switching profiles reaches the world", c =>
        {
            var mod = new Mod(new() { ["SettingsLayout"] = "3", ["Profile"] = "Aggressive" });
            using var world = NewWorld(mod, fromSave: true);
            Frame(mod, world);
            c.That(PathFixes.TuningOf(world) == AllFixes(true), "Aggressive: on");
            while (mod.Settings.Profile != PathProfile.VanillaSafe) mod.Profiles.Next();   // Ctrl+Shift+N until VanillaSafe
            Frame(mod, world);
            c.That(mod.Settings.Profile == PathProfile.VanillaSafe && PathFixes.TuningOf(world) == AllFixes(false), "VanillaSafe: off",
                $"{mod.Settings.Profile} {PathFixes.TuningOf(world)}");
            while (mod.Settings.Profile != PathProfile.Balanced) mod.Profiles.Next();
            Frame(mod, world);
            c.That(mod.Settings.Profile == PathProfile.Balanced && PathFixes.TuningOf(world) == AllFixes(true), "Balanced: on again");
            mod.Group.Settings.First(s => s.Key == nameof(PathfindingSettings.WaitForFollowers)).Set(false);
            Frame(mod, world);
            c.That(PathFixes.TuningOf(world) == (PathFix.All & ~PathFix.Wait), "one switch off: that fix off, the others on");
        }),
        ("chain: the rows, and nothing left of the walker fixes", c =>
        {
            var mod = new Mod(new());
            foreach (string key in new[] { "PathFixesRow", "HazardRow" }) c.That(mod.Group.Settings.First(s => s.Key == key).Visible, key + " shown");
            c.That(mod.Group.Settings.Where(s => s.Visible).All(s => !s.Key.StartsWith("Walker") && s.Key is not ("BackOffUnreachable" or "LongStepsInPieces")),
                "no switch and no row of the walker fixes");
            var method = Type.GetType("MeitouPathfinding.Engine.PathFixes, MeitouPathfinding.Engine")?.GetMethod("Snapshot", BindingFlags.Public | BindingFlags.Static);
            c.That(method?.Invoke(null, null) is IReadOnlyDictionary<string, long>, "PathFixes.Snapshot() found by name, as telemetry would");
        }),
    ];
}
