using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Meitou.Content;
using Meitou.Modding;
using MeitouPathfinding.Bodies;

namespace MeitouPathfinding;

/// <summary>
/// The player's saved values of <see cref="PathfindingSettings"/>, read straight from <c>meitou.user.json</c> for the data pass, which runs
/// before <c>AddSettings</c> is allowed (docs/modding.md "Data phase": no saved settings are offered there). The game keeps them under
/// <c>modSettings</c>, mod id, then the property's name, as invariant text (<c>true</c>, <c>2.5</c>); a default is not kept. The file is looked
/// for where the game keeps it: the working folder (the launcher starts the game in Meitou's data folder), Meitou's data folder itself, then the
/// game's own folder. A 1.0.0 file is carried over to this version's settings (<see cref="Upgrades"/>).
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
    /// The changes that carry settings of an older layout (<see cref="PathfindingSettings.SettingsLayout"/> under
    /// <see cref="PathfindingSettings.CurrentLayout"/>) over to this version, by property name; none when they are current. 1.0.0 kept the human
    /// footprint, whose value over the human's 4 was the scale every race got (4 → 1, 3.25 → 0.8125, 2.5 → 0.625: the three profiles'), and lifted
    /// every land race's water avoidance under the setting: a profile takes its new threshold, Custom keeps that behaviour (40, the slider's top).
    /// The retired human footprint goes back to its default, so a later file no longer holds it.
    /// </summary>
    public static IReadOnlyList<(string Key, object Value)> Upgrades(PathfindingSettings settings)
    {
        if (settings.SettingsLayout >= PathfindingSettings.CurrentLayout) return [];

        // Layout 2 (1.1.0 to 1.2.2) lacks the walker fixes (1.3.0): each takes its profile's value (Custom: Balanced's, on), so a VanillaSafe
        // file stays VanillaSafe.
        bool walkers = settings.Profile != PathProfile.VanillaSafe;
        (string, object)[] walkerFixes =
        [
            (nameof(PathfindingSettings.BackOffUnreachable), walkers),
            (nameof(PathfindingSettings.RecoverOffMesh), walkers),
            (nameof(PathfindingSettings.LongStepsInPieces), walkers),
            (nameof(PathfindingSettings.WallFloorBand), walkers),
        ];
        if (settings.SettingsLayout == 2) return [.. walkerFixes, (nameof(PathfindingSettings.SettingsLayout), PathfindingSettings.CurrentLayout)];

        float scale = Math.Clamp(settings.HumanFootprint / RaceRule.DefaultFootprint, 0.5f, 1f);
        float liftBelow = settings.Profile switch
        {
            PathProfile.Aggressive => 30f,
            PathProfile.Custom => 40f,
            _ => 6f,
        };
        return
        [
            (nameof(PathfindingSettings.WideFootprintScale), scale),
            (nameof(PathfindingSettings.HazardLiftBelow), liftBelow),
            (nameof(PathfindingSettings.HumanFootprint), new PathfindingSettings().HumanFootprint),
            .. walkerFixes,
            (nameof(PathfindingSettings.SettingsLayout), PathfindingSettings.CurrentLayout),
        ];
    }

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
