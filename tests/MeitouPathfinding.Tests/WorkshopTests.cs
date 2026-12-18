using System.Text.Json;
using Meitou.Data.Fcs;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The files the build carries: the Workshop identity (FCS updates item 3857516752 only with them) and the versions.
/// </summary>
static class WorkshopTests
{
    const string Name = "MeitouPathfinding", WorkshopId = "3857516752";

    /// <summary>The .mod header version of the release before this one (1.0.0); the project's must be above it.</summary>
    const int PreviousVersion = 1;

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
            c.That(file.Description.Contains("Dimencia's Pathfinding Fix") && file.Description.Contains("SCARaw"), "credits kept");
            c.That(!file.Description.Contains("squads together"), "no squad-keeping claim");
            c.That(file.Description.Replace("knows no acid", "").IndexOf("acid", StringComparison.OrdinalIgnoreCase) < 0, "no acid avoidance claim");
            c.That(file.Description.Contains("same start profile"), "multiplayer start profile said");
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
            c.That(version == "1.1.0", "meitou.json 1.1.0", version);
            c.That(File.ReadAllText(Path.Combine(Root, Name + ".csproj")).Contains("<Version>1.1.0</Version>"), "the project 1.1.0");
            c.That(typeof(PathfindingMod).Assembly.GetName().Version?.ToString(3) == "1.1.0", "the DLL 1.1.0",
                typeof(PathfindingMod).Assembly.GetName().Version?.ToString());
        }),
    ];
}
