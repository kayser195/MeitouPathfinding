using System.Text.Json;
using Meitou.Data.Fcs;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The files the build carries: the Workshop identity (FCS updates item 3857516752 only with them) and the versions.
/// </summary>
static class WorkshopTests
{
    const string Name = "MeitouPathfinding", WorkshopId = "3857516752";

    /// <summary>The .mod header version of the release before this one (1.3.4); the project's must be above it.</summary>
    const int PreviousVersion = 12;

    /// <summary>The mod's folder, above the runner or the working folder; the project file marks it.</summary>
    static string Root
    {
        get
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                    if (File.Exists(Path.Combine(dir.FullName, Name + ".csproj"))) return dir.FullName;
            throw new DirectoryNotFoundException("the mod's folder");
        }
    }

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("the .mod: FCS type 17, no records, version raised, the author kept, the description MIT with no 1.x preset values", c =>
        {
            var file = FcsReader.ReadFile(Path.Combine(Root, Name + ".mod"));
            c.That(file.FileType == FcsFileType.V17, "type 17", file.FileType.ToString());
            c.That(file.Records.Count == 0, "no records");
            c.That(file.Version == PreviousVersion + 1, $"header version {PreviousVersion + 1}", file.Version.ToString());
            c.That(file.Author == "kayser195", "author kept", file.Author);
            c.That(file.Description.Contains("MIT since 2.0.0") && file.Description.Contains("1.0.0 to 1.3.4 stay under CC BY-SA 4.0"),
                "the licence said: MIT, 1.x CC BY-SA as published");
            foreach (string old in new[] { "SCAR", "Dimencia", "licence file included", "0.36", "0.625", "0.8125", "(to 9)", "16 to 13", "water avoidance 9 and 30" })
                c.That(!file.Description.Contains(old), $"no 1.x preset claim or credit: \"{old}\"");
            c.That(file.Description.Contains("16 to 9 in Balanced, 8.1 in Aggressive") && file.Description.Contains("under 6 to 6")
                && file.Description.Contains("under 10 to 10"), "the 2.0.0 numbers said");
            c.That(file.Description.Contains("2.0.0:") && file.Description.Contains("rebuilds the navmesh cache once")
                && file.Description.Contains("Custom keeps its values"), "2.0.0 said: own presets, migration, one cache rebuild");
            c.That(!file.Description.Contains("squads together"), "no squad-keeping claim");
            c.That(!file.Description.Contains("knows no acid"), "2.1.0: the old \"knows no acid\" line is gone");
            c.That(file.Description.Contains("2.1.0: hostile towns and acid water") && file.Description.Contains("NPCs only")
                && file.Description.Contains("Never forbidden") && file.Description.Contains("No acid ground and no acid rain")
                && file.Description.Contains("not spawned camps or nests") && file.Description.Contains("not on long road trips")
                && file.Description.Contains("the host's settings apply and everyone needs the same version"),
                "2.1.0 said: what the layer does and its limits (placed towns only, no acid ground or rain, NPCs only, not on road trips, multiplayer)");
            c.That(file.Description.Contains("same start profile"), "multiplayer start profile said");
            c.That(file.Description.Contains("Engine guards") && file.Description.Contains("exactly the game's own"), "the engine guards said, answers unchanged");
            c.That(file.Description.Contains("Walker fixes") && file.Description.Contains("NPC behaviour"), "the walker fixes said, NPC behaviour changed");
            c.That(file.Description.Contains("1.3.1") && file.Description.Contains("Provisional"), "1.3.1 said: the back-off on Provisional answers, the rows");
            c.That(file.Description.Contains("1.3.2") && file.Description.Contains("followers") && file.Description.Contains("beside the navmesh"),
                "1.3.2 said: followers back off too, NPCs beside the navmesh put back");
            c.That(file.Description.Contains("1.3.3") && file.Description.Contains("seam") && file.Description.Contains("wall floor band"),
                "1.3.3 said: the seam rule, under the wall floor band switch");
            c.That(file.Description.Contains("1.3.4 on 0.41.0, 0.42.0, 0.45.0, 0.46.1 and 0.46.2") && file.Description.Contains("still run first"),
                "1.3.4 said: the guards' tested versions, the game's own walker fixes since 0.45.0");
        }),
        ("the licence: MIT, no third-party licence file shipped", c =>
        {
            string licence = File.ReadAllText(Path.Combine(Root, "LICENSE"));
            c.That(licence.StartsWith("MIT License") && licence.Contains("Copyright (c) 2026 kayser195"), "LICENSE is MIT, 2026, kayser195");
            c.That(!Directory.Exists(Path.Combine(Root, "licenses")), "no licenses/ folder");
            c.That(!File.ReadAllText(Path.Combine(Root, Name + ".csproj")).Contains("licenses/"), "the project copies no licenses/");
            string readme = File.ReadAllText(Path.Combine(Root, "README.md"));
            c.That(readme.Contains("## How the presets are derived") && readme.Contains("1.0.0 to 1.3.4 used preset values from SCAR's Pathfinding Fix")
                && readme.Contains("CC BY-SA 4.0 as published"), "README: how the presets are derived, the 1.x history");
            c.That(!readme.Contains("## Credits"), "README: no Credits section");
        }),
        ("the .info names this mod and its Workshop item", c =>
        {
            string info = File.ReadAllText(Path.Combine(Root, "_" + Name + ".info"));
            c.That(info.Contains($"<id>{WorkshopId}</id>"), "id " + WorkshopId);
            c.That(info.Contains($"<mod>{Name}</mod>"), "mod name");
            c.That(new FileInfo(Path.Combine(Root, "_" + Name + ".img")).Length > 1000, "the picture is there");
        }),
        ("versions agree", c =>
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "meitou.json")));
            string version = manifest.RootElement.GetProperty("version").GetString()!;
            c.That(version == "2.1.0", "meitou.json 2.1.0", version);
            c.That(File.ReadAllText(Path.Combine(Root, Name + ".csproj")).Contains("<Version>2.1.0</Version>"), "the project 2.1.0");
            c.That(typeof(PathfindingMod).Assembly.GetName().Version?.ToString(3) == "2.1.0", "the DLL 2.1.0",
                typeof(PathfindingMod).Assembly.GetName().Version?.ToString());
            c.That(typeof(Engine.EngineGuards).Assembly.GetName().Version?.ToString(3) == "2.1.0", "the engine DLL 2.1.0");
            c.That(File.ReadAllText(Path.Combine(Root, "Engine", "MeitouPathfinding.Engine.csproj")).Contains("<Version>2.1.0</Version>"), "the engine project 2.1.0");
            var assemblies = manifest.RootElement.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()).ToList();
            c.That(assemblies.SequenceEqual(["MeitouPathfinding.Engine.dll", "MeitouPathfinding.dll"]), "meitou.json lists both DLLs",
                string.Join(", ", assemblies));
        }),
    ];
}
