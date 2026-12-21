using System.Text.Json;
using Meitou.Data.Fcs;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The files the build carries: the Workshop identity (FCS updates item 3857516752 only with them) and the versions.
/// </summary>
static class WorkshopTests
{
    const string Name = "MeitouPathfinding", WorkshopId = "3857516752";

    /// <summary>The .mod header version of the release before this one (1.2.2); the project's must be above it.</summary>
    const int PreviousVersion = 9;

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
        ("the .mod: FCS type 17, no records, version raised, the author and description kept", c =>
        {
            var file = FcsReader.ReadFile(Path.Combine(Root, Name + ".mod"));
            c.That(file.FileType == FcsFileType.V17, "type 17", file.FileType.ToString());
            c.That(file.Records.Count == 0, "no records");
            c.That(file.Version == PreviousVersion + 1, $"header version {PreviousVersion + 1}", file.Version.ToString());
            c.That(file.Author == "kayser195", "author kept", file.Author);
            c.That(file.Description.Contains("Dimencia's Pathfinding Fix") && file.Description.Contains("SCARaw"), "credit for the preset values kept");
            c.That(!file.Description.Contains("squads together"), "no squad-keeping claim");
            c.That(file.Description.Replace("knows no acid", "").IndexOf("acid", StringComparison.OrdinalIgnoreCase) < 0, "no acid avoidance claim");
            c.That(file.Description.Contains("same start profile"), "multiplayer start profile said");
            c.That(file.Description.Contains("Engine guards") && file.Description.Contains("exactly the game's own"), "the engine guards said, answers unchanged");
            c.That(file.Description.Contains("Walker fixes") && file.Description.Contains("NPC behaviour"), "the walker fixes said, NPC behaviour changed");
            c.That(file.Description.Contains("1.3.1") && file.Description.Contains("Provisional"), "1.3.1 said: the back-off on Provisional answers, the rows");
            c.That(file.Description.Contains("1.3.2") && file.Description.Contains("followers") && file.Description.Contains("beside the navmesh"),
                "1.3.2 said: followers back off too, NPCs beside the navmesh put back");
            c.That(file.Description.Contains("1.3.3") && file.Description.Contains("seam") && file.Description.Contains("wall floor band"),
                "1.3.3 said: the seam rule, under the wall floor band switch");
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
            c.That(version == "1.3.3", "meitou.json 1.3.3", version);
            c.That(File.ReadAllText(Path.Combine(Root, Name + ".csproj")).Contains("<Version>1.3.3</Version>"), "the project 1.3.3");
            c.That(typeof(PathfindingMod).Assembly.GetName().Version?.ToString(3) == "1.3.3", "the DLL 1.3.3",
                typeof(PathfindingMod).Assembly.GetName().Version?.ToString());
            c.That(typeof(Engine.EngineGuards).Assembly.GetName().Version?.ToString(3) == "1.3.3", "the engine DLL 1.3.3");
            var assemblies = manifest.RootElement.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()).ToList();
            c.That(assemblies.SequenceEqual(["MeitouPathfinding.Engine.dll", "MeitouPathfinding.dll"]), "meitou.json lists both DLLs",
                string.Join(", ", assemblies));
        }),
    ];
}
