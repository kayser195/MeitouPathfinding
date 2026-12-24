using System.Reflection;
using Meitou.Modding;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>
/// Settings: the 2.0.0 presets, every earlier layout carried over to layout 4 (by the data pass's reader and through the game's own settings
/// group), the one-time notice, the page, and the profiles.
/// </summary>
static class SettingsTests
{
    const string ModId = "MeitouPathfinding";

    /// <summary>1.0.0's Balanced and Custom files as the game saved them (a default is not kept).</summary>
    static readonly Dictionary<string, string> Balanced100 = new();

    static readonly Dictionary<string, string> Custom100 = new()
    {
        ["Profile"] = "Custom", ["HumanFootprint"] = "3", ["HazardAvoidance"] = "12", ["ScaleBySize"] = "false",
    };

    internal static string Json(Dictionary<string, string> saved) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["frameLimit"] = 150, ["modSettings"] = new Dictionary<string, object> { [ModId] = saved, ["OtherMod"] = new { HumanFootprint = "9" } },
        });

    /// <summary>A settings group as the game makes one (internal constructor), with <paramref name="saved"/> loaded as the game loads them.</summary>
    internal static (ModSettingsGroup Group, PathfindingSettings Settings, List<string> Refused) Game(Dictionary<string, string> saved)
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

    /// <summary>1.x files as the game saved them (only what differs from 1.x's defaults), by layout and profile.</summary>
    static Dictionary<string, string> File1x(int layout, PathProfile profile)
    {
        var d = new Dictionary<string, string>();
        if (layout > 0) d["SettingsLayout"] = layout.ToString();
        switch (profile)
        {
            case PathProfile.Aggressive:
                d["Profile"] = "Aggressive";
                d[layout == 0 ? "HumanFootprint" : "WideFootprintScale"] = layout == 0 ? "2.5" : "0.625";
                d["Acceleration"] = "30"; d["HazardAvoidance"] = "30"; d["PlayerRoads"] = "true"; d["RoadPreference"] = "0.36";
                if (layout > 0) d["HazardLiftBelow"] = "30";
                break;
            case PathProfile.VanillaSafe:
                d["Profile"] = "VanillaSafe"; d["TuneBodies"] = "false"; d[layout == 0 ? "HumanFootprint" : "WideFootprintScale"] = layout == 0 ? "4" : "1";
                d["Acceleration"] = "20"; d["AvoidHazards"] = "false"; d["HazardAvoidance"] = "6";
                if (layout >= 3)
                    foreach (string k in new[] { "BackOffUnreachable", "RecoverOffMesh", "LongStepsInPieces", "WallFloorBand" }) d[k] = "false";
                break;
        }
        return d;
    }

    static readonly int[] Layouts = [0, 2, 3];

    static void Expect(Checks c, PathfindingSettings s, string what, float hull, float water, float lift, float acceleration)
    {
        c.Equal(hull, s.HullFootprintScale, what + ": footprint scale");
        c.Equal(water, s.WaterAvoidance, what + ": water avoidance");
        c.Equal(lift, s.HazardLiftBelow, what + ": lift below");
        c.Equal(acceleration, s.Acceleration, what + ": acceleration");
        c.Equal(0.8125f, s.WideFootprintScale, what + ": the retired 1.x scale back at its default");
        c.Equal(9f, s.HazardAvoidance, what + ": the retired 1.x water value back at its default");
        c.That(s.SettingsLayout == PathfindingSettings.CurrentLayout, what + ": layout 4", s.SettingsLayout.ToString());
    }

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("the 2.0.0 presets", c =>
        {
            void Row(string key, object vs, object b, object a)
            {
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.VanillaSafe), vs), $"{key} VanillaSafe {vs}");
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.Balanced), b), $"{key} Balanced {b}");
                c.That(Equals(ProfileSync.PresetValue(key, PathProfile.Aggressive), a), $"{key} Aggressive {a}");
            }
            Row(nameof(PathfindingSettings.TuneBodies), false, true, true);
            Row(nameof(PathfindingSettings.HullFootprintScale), 1f, 1f, 0.9f);
            Row(nameof(PathfindingSettings.Acceleration), 20f, 24f, 30f);
            Row(nameof(PathfindingSettings.AvoidHazards), false, true, true);
            Row(nameof(PathfindingSettings.WaterAvoidance), 6f, 6f, 10f);
            Row(nameof(PathfindingSettings.HazardLiftBelow), 6f, 6f, 10f);
            Row(nameof(PathfindingSettings.PlayerRoads), false, false, false);
            Row(nameof(PathfindingSettings.RoadPreference), 0.3f, 0.3f, 0.3f);
            c.That(!ProfileSync.Governed.Contains(nameof(PathfindingSettings.WideFootprintScale))
                && !ProfileSync.Governed.Contains(nameof(PathfindingSettings.HazardAvoidance)), "the retired keys are not governed");
            MatchesPreset(c, new PathfindingSettings(), PathProfile.Balanced, "the defaults are Balanced's");
            foreach (var property in typeof(PathfindingSettings).GetProperties())
                if (property.GetCustomAttribute<SettingAttribute>() is { } about)
                    c.That(!(about.Label + about.Hint).Contains("0.36") && !(about.Label + about.Hint).Contains("0.625")
                        && !(about.Label + about.Hint).Contains("0.8125"), $"setting {property.Name} names no 1.x preset value");
        }),
        ("migration: every earlier layout's preset file takes the 2.0.0 preset (data pass's reader)", c =>
        {
            foreach (int layout in Layouts)
                foreach (var profile in new[] { PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive })
                {
                    string what = $"layout {layout} {profile}";
                    var saved = File1x(layout, profile);
                    var raw = new PathfindingSettings();
                    var loaded = SavedSettings.FromJson(Json(saved), ModId);
                    c.That(loaded.Profile == profile, what + ": profile kept", loaded.Profile.ToString());
                    MatchesPreset(c, loaded, profile, what);
                    c.That(loaded.SettingsLayout == PathfindingSettings.CurrentLayout, what + ": layout 4");
                    c.Equal(0.8125f, loaded.WideFootprintScale, what + ": retired scale at its default");
                    c.Equal(9f, loaded.HazardAvoidance, what + ": retired water at its default");
                    c.Equal(3.25f, loaded.HumanFootprint, what + ": retired human footprint at its default");
                }
        }),
        ("migration: the plan says which profile was updated and whether to tell the player", c =>
        {
            foreach (int layout in Layouts)
                foreach (var profile in new[] { PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive })
                {
                    var (_, settings, refused) = Game(File1x(layout, profile));
                    string what = $"layout {layout} {profile}";
                    c.That(refused.Count == 0, what + ": every saved key is a setting", string.Join(",", refused));
                    var plan = SavedSettings.Plan(settings);
                    bool empty = layout == 0 && profile == PathProfile.Balanced;
                    c.That(plan.Updated == profile, what + ": updated", plan.Updated?.ToString() ?? "null");
                    c.That(plan.Notice == (!empty && profile != PathProfile.VanillaSafe),
                        what + (empty ? ": a file holding nothing is a fresh install, no notice" : profile == PathProfile.VanillaSafe
                            ? ": VanillaSafe's values are the same, no notice" : ": the one-time notice"), plan.Notice.ToString());
                }
            var fresh = SavedSettings.Plan(new PathfindingSettings());
            c.That(fresh.Updated == PathProfile.Balanced && !fresh.Notice, "a fresh install: Balanced, no notice");
            c.That(fresh.Changes.Count == 1 && fresh.Changes[0].Key == nameof(PathfindingSettings.SettingsLayout), "a fresh install: only the layout to keep",
                string.Join(",", fresh.Changes.Select(x => x.Key)));
            var current = new PathfindingSettings { SettingsLayout = PathfindingSettings.CurrentLayout, Profile = PathProfile.Aggressive };
            c.That(SavedSettings.Plan(current) == SavedSettings.Migration.None, "a layout 4 file: nothing to do");
            c.That(SavedSettings.UpdatedNotice.Contains("profile values updated for 2.0.0"), "the notice's words", SavedSettings.UpdatedNotice);
        }),
        ("migration: Custom keeps its values, the 1.x defaults included", c =>
        {
            // 1.0.0 Custom: the human footprint 3 is a scale of 0.75; water 12; every land race under 40 (1.0.0's rule); flat mode.
            var custom100 = SavedSettings.FromJson(Json(Custom100), ModId);
            c.That(custom100.Profile == PathProfile.Custom && !custom100.ScaleBySize, "1.0.0 Custom: Custom, flat mode kept");
            Expect(c, custom100, "1.0.0 Custom", 0.75f, 12f, 40f, 24f);

            // A 1.3.x Custom file that holds only a changed acceleration: the footprint scale and water it did not hold were 1.x's defaults,
            // 0.8125 and 9, and stay so (2.0.0's defaults are 1 and 6).
            var thin = SavedSettings.FromJson(Json(new() { ["SettingsLayout"] = "3", ["Profile"] = "Custom", ["Acceleration"] = "26" }), ModId);
            Expect(c, thin, "1.3.x Custom (only acceleration saved)", 0.8125f, 9f, 6f, 26f);

            var layout2 = SavedSettings.FromJson(Json(new() { ["SettingsLayout"] = "2", ["Profile"] = "Custom", ["WideFootprintScale"] = "0.75",
                ["HazardAvoidance"] = "12", ["HazardLiftBelow"] = "8" }), ModId);
            Expect(c, layout2, "1.2.2 Custom", 0.75f, 12f, 8f, 24f);
            c.That(layout2.BackOffUnreachable && layout2.WallFloorBand, "1.2.2 Custom: walker fixes on (Balanced's)");

            // A profile whose values were changed in the file keeps them (and turns Custom when reconciled).
            var edited = new Dictionary<string, string>(File1x(3, PathProfile.Aggressive)) { ["Acceleration"] = "33" };
            var (group, settings, _) = Game(edited);
            var profiles = new ProfileSync(group, settings);
            var plan = SavedSettings.Plan(settings);
            c.That(plan.Updated is null && !plan.Notice, "an edited Aggressive file is not updated");
            profiles.Upgrade(plan.Changes);
            profiles.Reconcile();
            c.That(settings.Profile == PathProfile.Custom, "it turns Custom", settings.Profile.ToString());
            Expect(c, settings, "edited 1.3.x Aggressive", 0.625f, 30f, 30f, 33f);
            c.That(settings.PlayerRoads && settings.RoadPreference == 0.36f, "its road values kept");
        }),
        ("migration through the game's own settings group, every layout and profile", c =>
        {
            foreach (int layout in Layouts)
                foreach (var profile in new[] { PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive, PathProfile.Custom })
                {
                    string what = $"layout {layout} {profile}";
                    var saved = profile == PathProfile.Custom
                        ? new Dictionary<string, string>(File1x(layout, PathProfile.Aggressive)) { ["Profile"] = "Custom" }
                        : File1x(layout, profile);
                    var (group, settings, _) = Game(saved);
                    var profiles = new ProfileSync(group, settings);
                    var plan = SavedSettings.Plan(settings);
                    profiles.Upgrade(plan.Changes);
                    profiles.Reconcile();
                    c.That(settings.Profile == profile, $"{what}: still {profile}", settings.Profile.ToString());
                    if (profile != PathProfile.Custom) MatchesPreset(c, settings, profile, what);
                    else
                    {
                        Expect(c, settings, what, 0.625f, 30f, layout == 0 ? 40f : 30f, 30f);
                        c.That(settings.PlayerRoads && settings.RoadPreference == 0.36f, what + ": Custom's road values kept");
                    }
                    foreach (string retired in new[] { nameof(PathfindingSettings.HumanFootprint), nameof(PathfindingSettings.WideFootprintScale),
                                 nameof(PathfindingSettings.HazardAvoidance) })
                        c.That(group.Settings.First(s => s.Key == retired).IsDefault, $"{what}: {retired} back at its default, so the game drops it");
                    c.That(!group.Settings.First(s => s.Key == nameof(PathfindingSettings.SettingsLayout)).IsDefault, $"{what}: the layout is kept");
                    c.That(SavedSettings.Plan(settings) == SavedSettings.Migration.None, $"{what}: once carried over, nothing more to do");

                    // As the game would save it now, read again: the same values.
                    var resaved = group.Settings.Where(s => !s.IsDefault && s.Kind != ModSettingKind.Action && s.Kind != ModSettingKind.Text)
                        .ToDictionary(s => s.Key, s => s.Text);
                    var again = SavedSettings.FromJson(Json(resaved), ModId);
                    foreach (string key in ProfileSync.Governed.Append(nameof(PathfindingSettings.Profile)))
                        c.That(Equals(typeof(PathfindingSettings).GetProperty(key)!.GetValue(again), typeof(PathfindingSettings).GetProperty(key)!.GetValue(settings)),
                            $"{what}: {key} saved and read back the same");
                }
        }),
        ("a current file is read as it is; bad values; no JSON object", c =>
        {
            var saved = new Dictionary<string, string>
            {
                ["Profile"] = "Custom", ["SettingsLayout"] = "4", ["HullFootprintScale"] = "0.75", ["HazardLiftBelow"] = "8", ["WaterAvoidance"] = "7",
                ["FixPlaceholderRaces"] = "false", ["HumanFootprint"] = "2", ["WideFootprintScale"] = "0.5",
            };
            var s = SavedSettings.FromJson(Json(saved), ModId);
            c.Equal(0.75f, s.HullFootprintScale, "scale kept");
            c.Equal(8f, s.HazardLiftBelow, "lift kept");
            c.Equal(7f, s.WaterAvoidance, "water kept");
            c.That(!s.FixPlaceholderRaces, "placeholder fix off kept");
            c.Equal(2f, s.HumanFootprint, "a stray retired value is not taken for the scale");
            c.Equal(0.5f, s.WideFootprintScale, "nor a stray 1.x scale");
            c.That(SavedSettings.Upgrades(s).Count == 0, "nothing to carry over");

            var none = SavedSettings.FromJson("{\"frameLimit\": 60}", ModId);
            c.Equal(1f, none.HullFootprintScale, "defaults: scale 1");
            c.Equal(6f, none.WaterAvoidance, "defaults: water 6");
            c.That(none.FixPlaceholderRaces && none.Profile == PathProfile.Balanced, "placeholder fix on, Balanced");
            var bad = SavedSettings.FromJson(Json(new() { ["Acceleration"] = "fast", ["Profile"] = "Turbo", ["HumanFootprint"] = "99", ["SettingsLayout"] = "4",
                ["HullFootprintScale"] = "7" }), ModId);
            c.Equal(24f, bad.Acceleration, "unparsable number passed over");
            c.That(bad.Profile == PathProfile.Balanced, "unknown profile passed over");
            c.Equal(1f, bad.HullFootprintScale, "out-of-range scale clamped to 1");
            var array = SavedSettings.FromJson("[]", ModId);
            c.That(array.SettingsLayout == PathfindingSettings.CurrentLayout, "a JSON array: defaults");
        }),
        ("the notice: once, on the first frame in a world, only when the values changed", c =>
        {
            foreach (var (name, saved, notice) in new[]
                     {
                         ("1.3.x Aggressive", File1x(3, PathProfile.Aggressive), true), ("1.3.x Balanced", File1x(3, PathProfile.Balanced), true),
                         ("1.3.x VanillaSafe", File1x(3, PathProfile.VanillaSafe), false), ("fresh", new Dictionary<string, string>(), false),
                         ("2.0.0 file", new Dictionary<string, string> { ["SettingsLayout"] = "4" }, false),
                     })
            {
                var (group, settings, _) = Game(saved);
                var profiles = new ProfileSync(group, settings);
                var plan = SavedSettings.Plan(settings);
                var log = new List<string>();
                var worlds = new Routes.WorldCounter();
                var host = new HostSide(settings, profiles, new Routes.RouteLink(settings, worlds, _ => { }, () => 0),
                    new Routes.WalkerLink(settings, worlds, _ => { }, () => 0), new Routes.HazardLink(settings, worlds, _ => { }, () => 0),
                    new OverlappingMods([], _ => { }), null, plan, log.Add);
                c.That((host.PendingNotice == SavedSettings.UpdatedNotice) == notice, $"{name}: notice {(notice ? "pending" : "none")}", host.PendingNotice ?? "null");
                host.Step(titleOpen: true);
                c.That(log.Any(l => l.Contains("now are 2.0.0's")) == (plan.Updated is not null), $"{name}: the log line", string.Join(" | ", log));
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
            c.That(Visible(nameof(PathfindingSettings.HullFootprintScale)), "wide race scale shown");
            c.That(!Visible(nameof(PathfindingSettings.WideFootprintScale)), "the 1.x scale hidden");
            c.That(Visible(nameof(PathfindingSettings.WaterAvoidance)), "water avoidance shown");
            c.That(!Visible(nameof(PathfindingSettings.HazardAvoidance)), "the 1.x water value hidden");
            c.That(Visible(nameof(PathfindingSettings.FixPlaceholderRaces)), "placeholder fix shown");
            c.That(Visible(nameof(PathfindingSettings.HazardLiftBelow)), "water threshold shown");
            foreach (string key in new[] { "Profile", "TuneBodies", "ScaleBySize", "Acceleration", "AvoidHazards", "HazardAvoidance", "PlayerRoads",
                         "RoadPreference", "RacesInForce", "RoutesInForce", "ShowInForce", "HumanFootprint", "WideFootprintScale", "HullFootprintScale",
                         "WaterAvoidance" })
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
            c.Equal(1f, settings.HullFootprintScale, "VanillaSafe scale 1");
            profiles.Next();
            group.Settings.First(s => s.Key == nameof(PathfindingSettings.HazardLiftBelow)).Set(12f);
            c.That(settings.Profile == PathProfile.Custom, "a governed value by hand -> Custom", settings.Profile.ToString());
        }),
    ];
}
