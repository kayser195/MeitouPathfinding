using System.Text;
using HarmonyLib;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>Writes Engine/KnownPrints.cs from the running MeitouClient (MEITOU_PRINTS=1), after the mod was tested on it.</summary>
static class Prints
{
    public static void Write()
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Engine/KnownPrints.cs"));
        string text = File.ReadAllText(path);
        PathFixes.Install(new Harmony("tests.prints"), _ => { });
        var hazard = HazardTargets.Current.All.Select(s => (Key: s.ToString(), Print: Targets.Check(s).Fingerprint ?? "none"));
        text = Put(text, "Hazard", hazard);
        text = Put(text, "PathFixes", PathFixes.LookedUp.Select(p => (p.Key, p.Value)));
        int at = text.IndexOf("Version = \"", StringComparison.Ordinal) + "Version = \"".Length;
        text = text[..at] + Gate.GameVersion + text[text.IndexOf('"', at)..];
        File.WriteAllText(path, text);
        Console.WriteLine($"{path}: the code of MeitouClient {Gate.GameVersion}");
    }

    static string Put(string text, string name, IEnumerable<(string Key, string Print)> prints)
    {
        int start = text.IndexOf($"> {name} = new Dictionary<string, string>", StringComparison.Ordinal);
        int open = text.IndexOf("    {\n", start, StringComparison.Ordinal) + "    {\n".Length;
        int close = text.IndexOf("    };", open, StringComparison.Ordinal);
        var lines = new StringBuilder();
        foreach (var (key, print) in prints.OrderBy(p => p.Key, StringComparer.Ordinal)) lines.Append($"        [\"{key}\"] = \"{print}\",\n");
        return text[..open] + lines + text[close..];
    }
}
