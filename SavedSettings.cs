using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Meitou.Content;
using Meitou.Modding;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding;

/// <summary>
/// The player's saved values of <see cref="PathfindingSettings"/>, read straight from <c>meitou.user.json</c> for the data pass, which runs
/// before <c>AddSettings</c> is allowed (docs/modding.md "Data phase": no saved settings are offered there). The game keeps them under
/// <c>modSettings</c>, mod id, then the property's name, as invariant text (<c>true</c>, <c>2.5</c>); a default is not kept. The file is looked
/// for where the game keeps it: the working folder (the launcher starts the game in Meitou's data folder), Meitou's data folder itself, then the
/// game's own folder. An older file is carried over to this version's settings (<see cref="Plan"/>).
/// </summary>
static class SavedSettings
{
    /// <summary>
    /// The game's settings file name.
    /// </summary>
    const string FileName = "meitou.user.json";

    /// <summary>
    /// A settings object with the saved values of mod <paramref name="modId"/> laid over the defaults; the defaults alone when the file is missing
    /// or unreadable (logged through <paramref name="log"/>).
    /// </summary>
    public static PathfindingSettings Read(string modId, Action<string> log)
    {
        if (Find() is not { } file) return Upgraded(new PathfindingSettings());

        try
        {
            return FromJson(File.ReadAllText(file), modId);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log($"could not read {file} ({e.Message}); the data pass uses the default settings.");
            return Upgraded(new PathfindingSettings());
        }
    }

    /// <summary>
    /// The settings a <c>meitou.user.json</c> text holds for mod <paramref name="modId"/>, laid over the defaults and carried over to this
    /// version's layout; throws <see cref="JsonException"/> for text that is not JSON.
    /// </summary>
    public static PathfindingSettings FromJson(string text, string modId)
    {
        var settings = new PathfindingSettings();
        using var json = JsonDocument.Parse(text);
        if (Saved(json.RootElement, modId) is { } saved) Apply(settings, saved);
        return Upgraded(settings);
    }

    /// <summary>
    /// The governed settings of 1.x (layout 3, the 1.3.x keys) and their values in VanillaSafe, Balanced and Aggressive: the presets every 1.x
    /// file is compared with once carried to layout 3 (1.0.0's and 1.1.0's presets carry over to exactly these).
    /// </summary>
    static readonly (string Key, object VanillaSafe, object Balanced, object Aggressive)[] Presets1x =
    [
        (nameof(PathfindingSettings.TuneBodies), false, true, true),
        (nameof(PathfindingSettings.WideFootprintScale), 1f, 0.8125f, 0.625f),
        (nameof(PathfindingSettings.Acceleration), 20f, 24f, 30f),
        (nameof(PathfindingSettings.AvoidHazards), false, true, true),
        (nameof(PathfindingSettings.HazardAvoidance), 6f, 9f, 30f),
        (nameof(PathfindingSettings.HazardLiftBelow), 6f, 6f, 30f),
        (nameof(PathfindingSettings.PlayerRoads), false, false, true),
        (nameof(PathfindingSettings.RoadPreference), 0.3f, 0.3f, 0.36f),
        (nameof(PathfindingSettings.BackOffUnreachable), false, true, true),
        (nameof(PathfindingSettings.RecoverOffMesh), false, true, true),
        (nameof(PathfindingSettings.LongStepsInPieces), false, true, true),
        (nameof(PathfindingSettings.WallFloorBand), false, true, true),
    ];

    /// <summary>
    /// What carrying an older file over does: the values to set (by property name), and, when the file held a 1.x preset unchanged, the profile
    /// that took its 2.0.0 values (<see cref="Updated"/>) and whether the player should be told (<see cref="Notice"/>: Balanced or Aggressive,
    /// whose values changed, from a file that held anything; VanillaSafe's values are the same, and a fresh install has nothing to update).
    /// </summary>
    public sealed record Migration(IReadOnlyList<(string Key, object Value)> Changes, PathProfile? Updated, bool Notice)
    {
        /// <summary>Nothing to carry over.</summary>
        public static readonly Migration None = new([], null, false);
    }

    /// <summary>
    /// The one-time notice of a profile that took the 2.0.0 values.
    /// </summary>
    public const string UpdatedNotice = "Pathfinding: profile values updated for 2.0.0";

    /// <summary>
    /// The changes that carry settings of an older layout (<see cref="PathfindingSettings.SettingsLayout"/> under
    /// <see cref="PathfindingSettings.CurrentLayout"/>) over to this version, by property name; none when they are current.
    /// <see cref="Plan"/> says why.
    /// </summary>
    public static IReadOnlyList<(string Key, object Value)> Upgrades(PathfindingSettings settings) => Plan(settings).Changes;

    /// <summary>
    /// How an older file is carried over, step by step on a copy:
    /// <list type="bullet">
    /// <item>1.0.0 (no layout) kept the human footprint, whose value over the human's 4 was the scale every race got (4 → 1, 3.25 → 0.8125,
    /// 2.5 → 0.625: the three profiles'), and lifted every land race's water avoidance under the setting: a profile takes its threshold, Custom
    /// keeps that behaviour (40, the slider's top); the retired human footprint goes back to its default.</item>
    /// <item>Layout 2 (1.1.0 to 1.2.2) lacks the walker fixes (1.3.0): each takes its profile's value (Custom: Balanced's, on), so a VanillaSafe
    /// file stays VanillaSafe.</item>
    /// <item>Layout 3 (1.3.x) to 4 (2.0.0): a VanillaSafe, Balanced or Aggressive file whose governed values are exactly that 1.x preset takes the
    /// 2.0.0 preset. Custom, and a profile whose values were changed in the file (it turns Custom when reconciled), keeps its values: the 1.x
    /// footprint scale and water value move to their new keys. The two retired keys go back to their defaults, so the file no longer holds
    /// them. A 1.x file reads with 1.x's defaults for what it does not hold, since those keys kept their 1.x defaults.</item>
    /// <item>Layout 4 (2.0.0) to 5 (2.1.0): the hostile-town and acid-water settings (<see cref="HazardKeys"/>) take the saved profile's values
    /// (VanillaSafe: off; Balanced and Aggressive: theirs); Custom keeps every value it has and gets them at Balanced's, the defaults.</item>
    /// <item>Layout 5 (2.1.0) to 6 (3.0.0): the path fixes (<see cref="PathFixKeys"/>) likewise; the off-mesh recovery
    /// (1.3.0) keeps its value, and the three retired walker fixes go back to their defaults.</item>
    /// <item>Layout 6 (3.0.0) to 7 (3.1.0): <see cref="NewIn7"/> likewise.</item>
    /// </list>
    /// </summary>
    public static Migration Plan(PathfindingSettings settings)
    {
        if (settings.SettingsLayout >= PathfindingSettings.CurrentLayout) return Migration.None;

        var fresh = new PathfindingSettings();
        bool empty = Writable.All(p => Equals(p.GetValue(settings), p.GetValue(fresh)));
        var v = Copy(settings);

        // To layout 3.
        if (v.SettingsLayout < 2)
        {
            v.WideFootprintScale = Math.Clamp(v.HumanFootprint / RaceRule.DefaultFootprint, 0.5f, 1f);
            v.HazardLiftBelow = v.Profile switch
            {
                PathProfile.Aggressive => 30f,
                PathProfile.Custom => 40f,
                _ => 6f,
            };
            v.HumanFootprint = fresh.HumanFootprint;
        }
        if (v.SettingsLayout < 3)
        {
            bool walkers = v.Profile != PathProfile.VanillaSafe;   // for the comparison with the 1.x presets below
            v.BackOffUnreachable = v.RecoverOffMesh = v.LongStepsInPieces = v.WallFloorBand = walkers;
        }

        // To layout 4.
        PathProfile? updated = null;
        if (v.SettingsLayout < 4)
        {
            if (v.Profile != PathProfile.Custom && Presets1x.All(p => Equals(Get(v, p.Key), Preset1x(p, v.Profile))))
            {
                updated = v.Profile;
                foreach (string key in ProfileSync.Governed) Set(v, key, ProfileSync.PresetValue(key, v.Profile));
            }
            else
            {
                v.HullFootprintScale = v.WideFootprintScale;
                v.WaterAvoidance = v.HazardAvoidance;
            }
            v.WideFootprintScale = fresh.WideFootprintScale;
            v.HazardAvoidance = fresh.HazardAvoidance;
        }

        // To layout 5 (2.1.0): the hostile-town and acid-water settings, which no older file holds, take the profile's values (Custom: Balanced's,
        // the defaults), so a VanillaSafe file stays VanillaSafe with the layer off.
        if (settings.SettingsLayout < 5)
            foreach (string key in HazardKeys) Set(v, key, ProfileSync.PresetValue(key, v.Profile));

        // To layout 6 (3.0.0): the path fixes the same way; the off-mesh recovery is older and keeps its value;
        // the other walker fixes are gone, so their switches no longer stay in the file.
        if (settings.SettingsLayout < 6)
            foreach (string key in PathFixKeys.Where(k => k != nameof(PathfindingSettings.RecoverOffMesh))) Set(v, key, ProfileSync.PresetValue(key, v.Profile));

        // To layout 7 (3.1.0): its new switches the same way.
        foreach (string key in NewIn7) Set(v, key, ProfileSync.PresetValue(key, v.Profile));
        v.BackOffUnreachable = v.LongStepsInPieces = v.WallFloorBand = true;
        v.SettingsLayout = PathfindingSettings.CurrentLayout;

        var changes = Writable.Where(p => !Equals(p.GetValue(v), p.GetValue(settings))).Select(p => (p.Name, p.GetValue(v)!)).ToList();
        bool notice = !empty && updated is PathProfile.Balanced or PathProfile.Aggressive;
        return new Migration(changes, updated, notice);
    }

    /// <summary>
    /// The settings layout 5 (2.1.0) added: the hazard layer's, all governed by the profile.
    /// </summary>
    public static readonly string[] HazardKeys =
    [
        nameof(PathfindingSettings.AvoidHostileTowns), nameof(PathfindingSettings.HostileTownFactor), nameof(PathfindingSettings.AvoidAcidWater),
        nameof(PathfindingSettings.AcidWaterFactor), nameof(PathfindingSettings.HazardCostCap), nameof(PathfindingSettings.HazardMargin),
        nameof(PathfindingSettings.PlayerOutpostsHostile),
    ];

    /// <summary>
    /// The path fixes' switches layout 7 (3.1.0) added.
    /// </summary>
    public static readonly string[] NewIn7 = [nameof(PathfindingSettings.KeepFromEdges), nameof(PathfindingSettings.LeadersGetThrough),
        nameof(PathfindingSettings.FreeStuckWalkers),
        nameof(PathfindingSettings.ShortHerdSearches)];

    /// <summary>
    /// The path fixes' switches, all but the last added by layout 6 (3.0.0), all governed by the profile.
    /// </summary>
    public static readonly string[] PathFixKeys =
    [
        nameof(PathfindingSettings.PiersOnFarRoutes),
        nameof(PathfindingSettings.KeepToPathFloor),
        nameof(PathfindingSettings.CutRouteLoops),
        nameof(PathfindingSettings.FreeAtWalls),
        nameof(PathfindingSettings.DownSteepGround),
        nameof(PathfindingSettings.FollowersAskLess),
        nameof(PathfindingSettings.StraighterPaths),
        nameof(PathfindingSettings.WaitForFollowers),
        nameof(PathfindingSettings.RecoverOffMesh),
        nameof(PathfindingSettings.KeepFromEdges),
        nameof(PathfindingSettings.LeadersGetThrough),
        nameof(PathfindingSettings.FreeStuckWalkers),
        nameof(PathfindingSettings.ShortHerdSearches),
    ];

    /// <summary>
    /// The saved settings (marked [Setting], with a setter: no row, no button), in the page's order.
    /// </summary>
    static IEnumerable<PropertyInfo> Writable => typeof(PathfindingSettings).GetProperties()
        .Where(p => p.CanWrite && p.GetCustomAttribute<SettingAttribute>() is not null && p.PropertyType != typeof(string));

    static PathfindingSettings Copy(PathfindingSettings settings)
    {
        var copy = new PathfindingSettings();
        foreach (var p in Writable) p.SetValue(copy, p.GetValue(settings));
        return copy;
    }

    static object? Get(PathfindingSettings s, string key) => typeof(PathfindingSettings).GetProperty(key)!.GetValue(s);

    static void Set(PathfindingSettings s, string key, object value) => typeof(PathfindingSettings).GetProperty(key)!.SetValue(s, value);

    static object Preset1x((string Key, object VanillaSafe, object Balanced, object Aggressive) row, PathProfile profile) => profile switch
    {
        PathProfile.VanillaSafe => row.VanillaSafe,
        PathProfile.Aggressive => row.Aggressive,
        _ => row.Balanced,
    };

    /// <summary>
    /// <paramref name="settings"/> with <see cref="Upgrades"/> set on it.
    /// </summary>
    public static PathfindingSettings Upgraded(PathfindingSettings settings)
    {
        foreach (var (key, value) in Upgrades(settings)) typeof(PathfindingSettings).GetProperty(key)!.SetValue(settings, value);
        return settings;
    }

    /// <summary>
    /// The settings file, or null when there is none.
    /// </summary>
    static string? Find() =>
        new[] { Directory.GetCurrentDirectory(), DataFolder.Root, AppContext.BaseDirectory }
            .Select(folder => Path.Combine(folder, FileName))
            .FirstOrDefault(File.Exists);

    /// <summary>
    /// The mod's object under <c>modSettings</c>, or null when it has none.
    /// </summary>
    static JsonElement? Saved(JsonElement root, string modId)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("modSettings", out var all)) return null;
        if (all.ValueKind != JsonValueKind.Object || !all.TryGetProperty(modId, out var mine)) return null;
        return mine.ValueKind == JsonValueKind.Object ? mine : null;
    }

    /// <summary>
    /// Sets each saved value on its marked property, as the game does: a value that does not parse is passed over, a number is clamped to the
    /// setting's range.
    /// </summary>
    static void Apply(PathfindingSettings settings, JsonElement saved)
    {
        foreach (var property in typeof(PathfindingSettings).GetProperties())
        {
            if (property.GetCustomAttribute<SettingAttribute>() is not { } about) continue;
            if (!saved.TryGetProperty(property.Name, out var value) || value.ValueKind != JsonValueKind.String) continue;

            if (Parse(property.PropertyType, value.GetString() ?? "", about) is { } parsed) property.SetValue(settings, parsed);
        }
    }

    /// <summary>
    /// The text as a value of <paramref name="type"/> (bool, the profile's name, a whole number or a float clamped to the setting's range), or null
    /// when it is not one.
    /// </summary>
    static object? Parse(Type type, string text, SettingAttribute about)
    {
        if (type == typeof(bool)) return bool.TryParse(text, out bool flag) ? flag : null;
        if (type.IsEnum) return Enum.TryParse(type, text, ignoreCase: false, out var choice) && Enum.IsDefined(type, choice!) ? choice : null;
        if (type == typeof(int))
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int whole)
                ? Math.Clamp(whole, (int)about.Min, (int)about.Max)
                : null;
        if (type != typeof(float)) return null;

        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number)) return null;
        return Math.Clamp(number, (float)about.Min, (float)about.Max);
    }
}
