using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Meitou.Modding;

namespace MeitouPathfinding;

/// <summary>
/// The player's saved values of <see cref="PathfindingSettings"/>, read straight from <c>meitou.user.json</c> for the data pass, which runs
/// before <c>AddSettings</c> is allowed (docs/modding.md "Data phase": no saved settings are offered there). The game keeps them under
/// <c>modSettings</c>, mod id, then the property's name, as invariant text (<c>true</c>, <c>2.5</c>); a default is not kept. The file is looked
/// for where the game looks: the working folder, then the game's own folder.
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
        var settings = new PathfindingSettings();
        if (Find() is not { } file) return settings;

        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            if (Saved(json.RootElement, modId) is { } saved) Apply(settings, saved);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log($"could not read {file} ({e.Message}); the data pass uses the default settings.");
        }
        return settings;
    }

    /// <summary>
    /// The settings file, or null when there is none.
    /// </summary>
    static string? Find() =>
        new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }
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
    /// The text as a value of <paramref name="type"/> (bool, or a float clamped to the setting's range), or null when it is not one.
    /// </summary>
    static object? Parse(Type type, string text, SettingAttribute about)
    {
        if (type == typeof(bool)) return bool.TryParse(text, out bool flag) ? flag : null;
        if (type != typeof(float)) return null;

        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number)) return null;
        return Math.Clamp(number, (float)about.Min, (float)about.Max);
    }
}
