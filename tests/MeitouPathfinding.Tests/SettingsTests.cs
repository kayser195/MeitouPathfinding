using System.Reflection;
using Meitou.Modding;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>
/// Settings: 1.0.0 files carried over (by the data pass's reader and through the game's own settings group), the page, and the profiles.
/// </summary>
static class SettingsTests
{
    const string ModId = "MeitouPathfinding";

    /// <summary>The 1.0.0 profiles as the game saved them (a default is not kept); Aggressive is the player's real file.</summary>
    static readonly Dictionary<string, string> Aggressive100 = new()
    {
        ["HumanFootprint"] = "2.5", ["Acceleration"] = "30", ["HazardAvoidance"] = "30", ["PlayerRoads"] = "true", ["RoadPreference"] = "0.36",
        ["Profile"] = "Aggressive",
    };

    static readonly Dictionary<string, string> VanillaSafe100 = new()
    {
        ["Profile"] = "VanillaSafe", ["TuneBodies"] = "false", ["HumanFootprint"] = "4", ["Acceleration"] = "20", ["AvoidHazards"] = "false",
        ["HazardAvoidance"] = "6",
    };

    static readonly Dictionary<string, string> Balanced100 = new();

    static readonly Dictionary<string, string> Custom100 = new()
    {
        ["Profile"] = "Custom", ["HumanFootprint"] = "3", ["HazardAvoidance"] = "12", ["ScaleBySize"] = "false",
    };

    static string Json(Dictionary<string, string> saved) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["frameLimit"] = 150, ["modSettings"] = new Dictionary<string, object> { [ModId] = saved, ["OtherMod"] = new { HumanFootprint = "9" } },
        });

    /// <summary>A settings group as the game makes one (internal constructor), with <paramref name="saved"/> loaded as the game loads them.</summary>
    static (ModSettingsGroup Group, PathfindingSettings Settings, List<string> Refused) Game(Dictionary<string, string> saved)
    {
        var settings = new PathfindingSettings();
        var group = (ModSettingsGroup)typeof(ModSettingsGroup)
            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(string), typeof(object)])!
            .Invoke([ModId, ModId, settings]);
        var refused = (List<string>)typeof(ModSettingsGroup).GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(group, [saved])!;
        return (group, settings, refused);
    }

    static void MatchesPreset(Checks c, PathfindingSettings s, PathProfile profile, string what)
    {
        foreach (string key in ProfileSync.Governed)
        {
            object value = typeof(PathfindingSettings).GetProperty(key)!.GetValue(s)!;
            c.That(Equals(value, ProfileSync.PresetValue(key, profile)), $"{what}: {key} is {profile}'s", value.ToString());
        }
    }

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("1.0.0 files carried over by the data pass's reader", c =>
        {
            var aggressive = SavedSettings.FromJson(Json(Aggressive100), ModId);
            c.That(aggressive.Profile == PathProfile.Aggressive, "Aggressive kept");
            c.Equal(0.625f, aggressive.WideFootprintScale, "human 2.5 -> scale 0.625");
            c.Equal(30f, aggressive.HazardLiftBelow, "Aggressive lifts under 30");
            c.Equal(3.25f, aggressive.HumanFootprint, "the retired human footprint back to its default");
            c.That(aggressive.SettingsLayout == PathfindingSettings.CurrentLayout, "layout current");
            MatchesPreset(c, aggressive, PathProfile.Aggressive, "Aggressive");

            var vanilla = SavedSettings.FromJson(Json(VanillaSafe100), ModId);
            c.Equal(1f, vanilla.WideFootprintScale, "human 4 -> scale 1");
            MatchesPreset(c, vanilla, PathProfile.VanillaSafe, "VanillaSafe");

            var balanced = SavedSettings.FromJson(Json(Balanced100), ModId);
            c.Equal(0.8125f, balanced.WideFootprintScale, "Balanced (nothing saved) -> 0.8125");
            MatchesPreset(c, balanced, PathProfile.Balanced, "Balanced");

            var custom = SavedSettings.FromJson(Json(Custom100), ModId);
            c.That(custom.Profile == PathProfile.Custom, "Custom kept");
            c.Equal(0.75f, custom.WideFootprintScale, "human 3 -> scale 0.75");
            c.Equal(40f, custom.HazardLiftBelow, "Custom keeps 1.0.0's water rule (every land race under the setting)");
            c.Equal(12f, custom.HazardAvoidance, "Custom's own water value kept");
            c.That(!custom.ScaleBySize, "Custom's flat mode kept");
        }),
        ("a current file is read as it is", c =>
        {
            var saved = new Dictionary<string, string>
            {
                ["Profile"] = "Custom", ["SettingsLayout"] = "2", ["WideFootprintScale"] = "0.75", ["HazardLiftBelow"] = "8",
                ["FixPlaceholderRaces"] = "false", ["HumanFootprint"] = "2",
            };
            var s = SavedSettings.FromJson(Json(saved), ModId);
            c.Equal(0.75f, s.WideFootprintScale, "scale kept");
            c.Equal(8f, s.HazardLiftBelow, "lift kept");
            c.That(!s.FixPlaceholderRaces, "placeholder fix off kept");
            c.Equal(2f, s.HumanFootprint, "a stray retired value is not taken for the scale");
            c.That(SavedSettings.Upgrades(s).Count == 0, "nothing to carry over");
        }),
        ("no file entry, bad values, no JSON object", c =>
        {
            var none = SavedSettings.FromJson("{\"frameLimit\": 60}", ModId);
            c.Equal(0.8125f, none.WideFootprintScale, "defaults");
            c.That(none.FixPlaceholderRaces && none.Profile == PathProfile.Balanced, "placeholder fix on, Balanced");
            var bad = SavedSettings.FromJson(Json(new() { ["Acceleration"] = "fast", ["Profile"] = "Turbo", ["HumanFootprint"] = "99" }), ModId);
            c.Equal(24f, bad.Acceleration, "unparsable number passed over");
            c.That(bad.Profile == PathProfile.Balanced, "unknown profile passed over");
            c.Equal(1f, bad.WideFootprintScale, "out-of-range human footprint clamped to 6, scale clamped to 1");
            var array = SavedSettings.FromJson("[]", ModId);
            c.That(array.SettingsLayout == PathfindingSettings.CurrentLayout, "a JSON array: defaults");
        }),
        ("1.0.0 files load into the game's own settings group", c =>
        {
            foreach (var (name, saved, profile) in new[]
                     {
                         ("Aggressive", Aggressive100, PathProfile.Aggressive), ("VanillaSafe", VanillaSafe100, PathProfile.VanillaSafe),
                         ("Balanced", Balanced100, PathProfile.Balanced),
                     })
            {
                var (group, settings, refused) = Game(saved);
                c.That(refused.Count == 0, $"{name}: every saved key is a setting", string.Join(",", refused));
                c.That(settings.Profile == profile, $"{name}: profile loaded");

                var profiles = new ProfileSync(group, settings);
                var upgrades = SavedSettings.Upgrades(settings);
                c.That(upgrades.Count == 8, $"{name}: eight values to carry over (four of 1.1.0, four walker fixes of 1.3.0)", upgrades.Count.ToString());
                profiles.Upgrade(upgrades);
                profiles.Reconcile();
                c.That(settings.Profile == profile, $"{name}: still {profile} after the carry-over, not Custom", settings.Profile.ToString());
                MatchesPreset(c, settings, profile, name);
                c.That(group.Settings.First(s => s.Key == nameof(PathfindingSettings.HumanFootprint)).IsDefault,
                    $"{name}: the retired value is the default again, so the game drops it from the file");
                c.That(!group.Settings.First(s => s.Key == nameof(PathfindingSettings.SettingsLayout)).IsDefault,
                    $"{name}: the layout is kept in the file");
            }
        }),
        ("1.2.2 files (layout 2) get the walker fixes as their profile has them", c =>
        {
            foreach (var (profile, on) in new[] { (PathProfile.VanillaSafe, false), (PathProfile.Balanced, true), (PathProfile.Aggressive, true),
                         (PathProfile.Custom, true) })
            {
                var saved = SavedSettings.FromJson(Json(new() { ["Profile"] = profile.ToString(), ["SettingsLayout"] = "2" }), ModId);
                c.That(saved.SettingsLayout == PathfindingSettings.CurrentLayout, $"{profile}: layout raised to 3");
                c.That(saved.BackOffUnreachable == on && saved.RecoverOffMesh == on && saved.LongStepsInPieces == on && saved.WallFloorBand == on,
                    $"{profile}: walker fixes {(on ? "on" : "off")}");
                var layout2 = new PathfindingSettings { Profile = profile, SettingsLayout = 2 };
                var upgrades = SavedSettings.Upgrades(layout2);
                c.That(upgrades.Count == 5, $"{profile}: four walker fixes and the layout to carry over", upgrades.Count.ToString());
            }
        }),
        ("the walker fixes: live settings, governed by the profile, off in VanillaSafe", c =>
        {
            string[] keys = [nameof(PathfindingSettings.BackOffUnreachable), nameof(PathfindingSettings.RecoverOffMesh),
                nameof(PathfindingSettings.LongStepsInPieces), nameof(PathfindingSettings.WallFloorBand)];
            foreach (string key in keys)
            {
                c.That(!PathfindingSettings.RestartOnly.Contains(key), $"{key} acts at once");
                c.That(ProfileSync.Governed.Contains(key), $"{key} governed by the profile");
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.VanillaSafe), false), $"{key} off in VanillaSafe");
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.Balanced), true), $"{key} on in Balanced");
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.Aggressive), true), $"{key} on in Aggressive");
                c.That(Equals(typeof(PathfindingSettings).GetProperty(key)!.GetValue(new PathfindingSettings()), true), $"{key} defaults to Balanced's");
            }
            var t = Routes.WalkerLink.From(new PathfindingSettings { WallFloorBand = false });
            c.That(t.BackOff && t.Recover && t.LongSteps && !t.FloorBand, "the tuning follows the settings");
            var codec = new Routes.WalkerTuningCodec();
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) codec.Write(w, new Routes.WalkerTuningCommand(t) { Tick = 7 });
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            c.That(codec.Read(r, 7).Tuning == t, "the command crosses the wire unchanged");
        }),
        ("the page: retired and internal settings hidden, the new ones shown", c =>
        {
            var (group, _, _) = Game(Balanced100);
            bool Visible(string key) => group.Settings.First(s => s.Key == key).Visible;
            c.That(!Visible(nameof(PathfindingSettings.HumanFootprint)), "human footprint hidden");
            c.That(!Visible(nameof(PathfindingSettings.SettingsLayout)), "layout hidden");
            c.That(Visible(nameof(PathfindingSettings.WideFootprintScale)), "wide race scale shown");
            c.That(Visible(nameof(PathfindingSettings.FixPlaceholderRaces)), "placeholder fix shown");
            c.That(Visible(nameof(PathfindingSettings.HazardLiftBelow)), "water threshold shown");
            foreach (string key in new[] { "Profile", "TuneBodies", "ScaleBySize", "Acceleration", "AvoidHazards", "HazardAvoidance", "PlayerRoads",
                         "RoadPreference", "RacesInForce", "RoutesInForce", "ShowInForce", "HumanFootprint" })
                c.That(group.Settings.Any(s => s.Key == key), $"key {key} still a setting");
            c.That(PathfindingSettings.RestartOnly.Contains(nameof(PathfindingSettings.FixPlaceholderRaces)), "the placeholder fix is a next-start setting");
            c.That(!PathfindingSettings.RestartOnly.Contains(nameof(PathfindingSettings.HumanFootprint)), "the retired setting is not");
        }),
        ("the placeholder fix is independent of the profile", c =>
        {
            var (group, settings, _) = Game(Balanced100);
            var profiles = new ProfileSync(group, settings);
            group.Settings.First(s => s.Key == nameof(PathfindingSettings.FixPlaceholderRaces)).Set(false);
            c.That(profiles.Changed(group.Settings.First(s => s.Key == nameof(PathfindingSettings.FixPlaceholderRaces))) is null,
                "turning it off is no profile change");
            c.That(settings.Profile == PathProfile.Balanced, "still Balanced");
            group.Settings.First(s => s.Key == nameof(PathfindingSettings.Profile)).Set(PathProfile.VanillaSafe);
            profiles.Changed(group.Settings.First(s => s.Key == nameof(PathfindingSettings.Profile)));
            c.That(!settings.FixPlaceholderRaces, "VanillaSafe leaves it as the player set it");
            c.That(!ProfileSync.Governed.Contains(nameof(PathfindingSettings.FixPlaceholderRaces)), "not governed");
        }),
        ("the profile cycle sets the new values", c =>
        {
            var (group, settings, _) = Game(Balanced100);
            var profiles = new ProfileSync(group, settings);
            group.Changed += setting => profiles.Changed(setting);
            profiles.Next();
            c.That(settings.Profile == PathProfile.Aggressive, "Balanced -> Aggressive");
            MatchesPreset(c, settings, PathProfile.Aggressive, "after the key");
            profiles.Next();
            c.That(settings.Profile == PathProfile.VanillaSafe, "-> VanillaSafe");
            c.Equal(1f, settings.WideFootprintScale, "VanillaSafe scale 1");
            profiles.Next();
            group.Settings.First(s => s.Key == nameof(PathfindingSettings.HazardLiftBelow)).Set(12f);
            c.That(settings.Profile == PathProfile.Custom, "a governed value by hand -> Custom", settings.Profile.ToString());
        }),
    ];
}
