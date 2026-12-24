using System.Reflection;
using Meitou.Modding;
using Meitou.Simulation;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The walker fixes' chain in one process (1.3.1): a settings file's values loaded into the game's own settings group, the mod's upgrade of an
/// older layout, the profiles, the host side's frame step with the real walker link, the command written and read back by its codec as the network
/// does, queued on a real world whose walkers system is told ready (a load or a new game) and runs a tick, and the tuning the fixes then read for
/// that world. The game's own frame loop and loading are run end to end by PathfindingLab/e2e (the real MeitouClient, headless).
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
        ("1.3.0 file, back-off switched off by the player", new() { ["SettingsLayout"] = "3", ["Profile"] = "Custom", ["BackOffUnreachable"] = "false" },
            true),
    ];

    /// <summary>The mod's side as Initialize builds it, on a settings group loaded from <paramref name="saved"/>.</summary>
    sealed class Mod
    {
        public readonly PathfindingSettings Settings = new();
        public readonly ModSettingsGroup Group;
        public readonly ProfileSync Profiles;
        public readonly WalkerLink Walkers;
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
            Walkers = new WalkerLink(Settings, Worlds, Sent.Add, () => Tick);
            Hazards = new HazardLink(Settings, Worlds, Sent.Add, () => Tick);
            Host = new HostSide(Settings, Profiles, routes, Walkers, Hazards, new OverlappingMods([], _ => { }), null, migration, _ => { });
            Host.Refresh();
            Group.Changed += Host.Changed;   // as Initialize wires it: a changed profile applies its preset
        }
    }

    /// <summary>A world with the walkers system only (open ground), told ready as a load or a new game tells it.</summary>
    static World NewWorld(Mod mod, bool fromSave)
    {
        var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, new OpenGroundWalkability((_, _) => 0f), [new WalkerSystem()]);
        world.TellReady(fromSave);
        mod.Worlds.Next();   // the routes system's Ready does this in the game
        return world;
    }

    /// <summary>The host's frame step, then the commands it queued sent over the codec onto the world, then one tick.</summary>
    static void Frame(Mod mod, World world)
    {
        mod.Tick = world.Tick;
        mod.Host.Step(titleOpen: false);
        var codec = new WalkerTuningCodec();
        foreach (var command in mod.Sent.OfType<WalkerTuningCommand>())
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

    static WalkerTuning AllFixes(bool on) => new(on, on, on, on);

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("chain: every start's settings reach the world's fixes", c =>
        {
            foreach (var (name, saved, on) in Starts)
            {
                var mod = new Mod(saved);
                var expected = name.Contains("switched off") ? new WalkerTuning(false, true, true, true) : AllFixes(on);
                foreach (bool fromSave in new[] { true, false })
                {
                    using var world = NewWorld(mod, fromSave);
                    c.That(Engine.Walkers.TuningOf(world) == default, $"{name}: a world starts without the fixes");
                    Frame(mod, world);
                    Frame(mod, world);
                    var got = Engine.Walkers.TuningOf(world);
                    c.That(got == expected, $"{name} ({(fromSave ? "load" : "new game")}): the world's fixes {expected.Describe()}", got.Describe());
                    var status = Engine.Walkers.Status;
                    c.That(status.Applied == expected && status.LastTick == world.Tick - 1, $"{name}: the status says the system runs and applied them",
                        status.ToString());
                    mod.Host.Refresh();
                    c.That(mod.Settings.Shown.Walkers.StartsWith("system running", StringComparison.Ordinal)
                        && mod.Settings.Shown.Walkers.Contains($"world uses {(on ? (name.Contains("switched off") ? 3 : 4) : 0)} of 4"),
                        $"{name}: the row says so", mod.Settings.Shown.Walkers);
                    c.That(mod.Settings.Shown.BackOff.StartsWith(expected.BackOff ? "on:" : "off:", StringComparison.Ordinal),
                        $"{name}: the back-off row", mod.Settings.Shown.BackOff);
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
                c.That(Engine.Walkers.TuningOf(first) == AllFixes(true), "the first world has them");
            }
            using var second = NewWorld(mod, fromSave: true);
            c.That(Engine.Walkers.TuningOf(second) == default, "a loaded world starts without them");
            Frame(mod, second);
            c.That(Engine.Walkers.TuningOf(second) == AllFixes(true), "and gets them at the next frame", Engine.Walkers.TuningOf(second).Describe());
        }),
        ("chain: switching profiles reaches the world", c =>
        {
            var mod = new Mod(new() { ["SettingsLayout"] = "3", ["Profile"] = "Aggressive" });
            using var world = NewWorld(mod, fromSave: true);
            Frame(mod, world);
            c.That(Engine.Walkers.TuningOf(world) == AllFixes(true), "Aggressive: on");
            while (mod.Settings.Profile != PathProfile.VanillaSafe) mod.Profiles.Next();   // Ctrl+Shift+N until VanillaSafe
            Frame(mod, world);
            c.That(mod.Settings.Profile == PathProfile.VanillaSafe && Engine.Walkers.TuningOf(world) == AllFixes(false), "VanillaSafe: off",
                $"{mod.Settings.Profile} {Engine.Walkers.TuningOf(world).Describe()}");
            while (mod.Settings.Profile != PathProfile.Balanced) mod.Profiles.Next();
            Frame(mod, world);
            c.That(mod.Settings.Profile == PathProfile.Balanced && Engine.Walkers.TuningOf(world) == AllFixes(true), "Balanced: on again");
            var backOff = mod.Group.Settings.First(s => s.Key == nameof(PathfindingSettings.BackOffUnreachable));
            backOff.Set(false);
            Frame(mod, world);
            c.That(!Engine.Walkers.TuningOf(world).BackOff && Engine.Walkers.TuningOf(world).Recover, "one switch off: that fix off, the others on");
        }),
        ("chain: the walker rows sit beside the guards' rows, always shown", c =>
        {
            var mod = new Mod(new());
            string[] rows = ["WalkersInForce", "WalkerBackOffRow", "WalkerFollowersRow", "WalkerRecoverRow", "WalkerLongStepsRow", "WalkerFloorBandRow"];
            var guards = mod.Group.Settings.First(s => s.Key == nameof(PathfindingSettings.EngineState));
            foreach (string key in rows)
            {
                var row = mod.Group.Settings.First(s => s.Key == key);
                c.That(row.SubGroup == guards.SubGroup && row.Visible && !row.Header, $"{key}: in '{guards.SubGroup}', visible, not a header");
                c.That(row.Text.Length is > 0 and <= 70, $"{key}: a short text that fits its box", row.Text);
            }
            c.That(!mod.Group.Settings.Any(s => s.SubGroup == guards.SubGroup && s.Header), "the group has no switch it folds under");
            var keys = mod.Group.Settings.Select(s => s.Key).ToList();
            c.That(keys.IndexOf("WalkersInForce") == keys.IndexOf(nameof(PathfindingSettings.EngineState)) + 1, "right after the Guards row");
            var snapshot = Engine.Walkers.Snapshot();
            foreach (string name in new[] { "installed.backoff", "world.backoff", "system.worldsReady", "system.commandsApplied", "system.lastTick",
                "backoff.acted", "backoff.provisional", "backoff.asksHeld", "backoff.faults", "recover.acted", "recover.faults", "longsteps.acted",
                "longsteps.faults", "floorband.acted", "floorband.faults", "faults", "backoff.followerWaits", "backoff.followerAsksHeld",
                "backoff.followerRunsEnded", "recover.beside", "floorband.seamDropped" })
                c.That(snapshot.ContainsKey(name), $"reflection snapshot has '{name}'");
            var method = Type.GetType("MeitouPathfinding.Engine.Walkers, MeitouPathfinding.Engine")?.GetMethod("Snapshot", BindingFlags.Public | BindingFlags.Static);
            c.That(method?.Invoke(null, null) is IReadOnlyDictionary<string, long>, "Walkers.Snapshot() found by name, as telemetry would");
        }),
    ];
}
