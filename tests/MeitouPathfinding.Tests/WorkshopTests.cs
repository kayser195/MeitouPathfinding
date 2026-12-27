using System.Text.Json;
using Meitou.Data.Fcs;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The files the build carries: the Workshop identity (FCS updates item 3857516752 only with them) and the versions.
/// </summary>
static class WorkshopTests
{
    const string Name = "MeitouPathfinding", WorkshopId = "3857516752";

    /// <summary>The .mod header version of the release before this one (2.2.0); the project's must be above it.</summary>
    const int PreviousVersion = 15;

    /// <summary>
    /// The longest header string allowed (bytes). FCS reads each header string into one shared 4,096-byte buffer it doubles only once, so a
    /// string over 8,192 bytes crashes it while it opens (2.1.1's first .mod: an 8,254-byte description); 8,000 keeps a margin.
    /// </summary>
    const int MaxHeaderString = 8000;

    /// <summary>
    /// Every length-prefixed string of a .mod header (type 17), walked as FCS's GameData.readHeader walks it: author, description,
    /// dependencies, references, then (inside the stated header length) the merged names and the delete requests. Problem: where the walk fails.
    /// </summary>
    static (List<(string Name, int Bytes)> Strings, string? Problem) FcsHeaderStrings(byte[] d)
    {
        var strings = new List<(string, int)>();
        int p = 0;
        int I32() { if (p + 4 > d.Length) throw new EndOfStreamException(); int v = BitConverter.ToInt32(d, p); p += 4; return v; }
        int U8() { if (p + 1 > d.Length) throw new EndOfStreamException(); return d[p++]; }
        void Str(string name)
        {
            int n = I32();
            if (n <= 0) { strings.Add((name, 0)); return; }
            if (p + n > d.Length) throw new EndOfStreamException();
            strings.Add((name, n));
            p += n;
        }
        try
        {
            if (I32() < 17) return (strings, "not an FCS type 17 file");
            long end = (uint)I32() + (long)p;
            I32();
            Str("author"); Str("description"); Str("dependencies"); Str("references");
            if (p < end)
            {
                I32(); I32(); int merged = U8();
                for (int k = 0; k < merged; k++) { if (I32() > 256) break; p -= 4; Str("merged name"); I32(); I32(); }
            }
            if (p < end)
            {
                int deletes = U8();
                while (deletes-- > 0) { Str("delete-request name"); I32(); Str("delete-request items"); }
            }
            return (strings, p == end ? null : $"the walk ends at byte {p}, the header says {end}");
        }
        catch (EndOfStreamException)
        {
            return (strings, $"the header ends early ({d.Length} bytes)");
        }
    }

    /// <summary>A made-up type 17 header with these strings (no merged names or delete requests) and no records.</summary>
    static byte[] FcsHeaderBytes(string author, string description, string dependencies, string references)
    {
        var body = new MemoryStream();
        var w = new BinaryWriter(body);
        w.Write(14);
        foreach (string s in new[] { author, description, dependencies, references })
        {
            byte[] b = System.Text.Encoding.UTF8.GetBytes(s);
            w.Write(b.Length);
            w.Write(b);
        }
        w.Write(0u); w.Write(0u); w.Write((byte)0); w.Write((byte)0);
        var file = new MemoryStream();
        var f = new BinaryWriter(file);
        f.Write(17);
        f.Write((uint)body.Length);
        f.Write(body.ToArray());
        f.Write(0);
        return file.ToArray();
    }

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
        ("the .mod: FCS type 17, no records, version raised, the author kept, the description the one in tools/", c =>
        {
            var file = FcsReader.ReadFile(Path.Combine(Root, Name + ".mod"));
            c.That(file.FileType == FcsFileType.V17, "type 17", file.FileType.ToString());
            c.That(file.Records.Count == 0, "no records");
            c.That(file.Version == PreviousVersion + 1, $"header version {PreviousVersion + 1}", file.Version.ToString());
            c.That(file.Author == "kayser195", "author kept", file.Author);
            string text = File.ReadAllText(Path.Combine(Root, "tools", "description.txt")).Trim();
            c.That(file.Description.ReplaceLineEndings("\n") == text, "the description is tools/description.txt");
            c.That(text.Contains("MIT since 2.0.0") && text.Contains("1.0.0 to 1.3.4") && text.Contains("CC BY-SA 4.0"), "the licence said: MIT, 1.x CC BY-SA as published");
            c.That(text.Contains("Requires MeitouClient 0.49.1 or later") && text.Contains("the mod stays on") && !text.Contains("until I update"),
                "the minimum version, and what an update does");
            c.That(text.Contains("Every player needs the same version"), "multiplayer said");
        }),
        ("the .mod header FCS can read: no header string over 8,000 bytes (FCS crashes on one over 8,192), in the project and the Release folder", c =>
        {
            var files = new[] { Path.Combine(Root, Name + ".mod"), Path.Combine(Root, "bin", "Release", Name, Name + ".mod") }.Where(File.Exists).ToList();
            foreach (string path in files)
            {
                var (strings, problem) = FcsHeaderStrings(File.ReadAllBytes(path));
                c.That(problem is null, $"{path}: the header walks as FCS walks it", problem);
                var description = strings.FirstOrDefault(s => s.Name == "description");
                c.That(description.Bytes is > 0 and <= MaxHeaderString, $"{path}: the description is at most {MaxHeaderString} bytes", description.Bytes.ToString());
                foreach (var (name, bytes) in strings)
                    c.That(bytes <= MaxHeaderString, $"{path}: the header's {name} is at most {MaxHeaderString} bytes", bytes.ToString());
            }
            c.That(files.Count >= 1, "the project's .mod is there");
            // The walk itself: a made-up header with a long author, one with a long reference, one cut short.
            byte[] Header(string author, string refs) => FcsHeaderBytes(author, "d", "", refs);
            c.That(FcsHeaderStrings(Header(new string('a', 8100), "")).Strings.Any(s => s.Name == "author" && s.Bytes == 8100), "a long author is measured");
            c.That(FcsHeaderStrings(Header("a", new string('r', 9000))).Strings.Any(s => s.Name == "references" && s.Bytes == 9000), "a long reference is measured");
            c.That(FcsHeaderStrings(Header("a", "")[..20]).Problem is not null, "a cut-off header is a problem");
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
            c.That(version == "2.3.0", "meitou.json 2.3.0", version);
            c.That(File.ReadAllText(Path.Combine(Root, Name + ".csproj")).Contains("<Version>2.3.0</Version>"), "the project 2.3.0");
            c.That(typeof(PathfindingMod).Assembly.GetName().Version?.ToString(3) == "2.3.0", "the DLL 2.3.0",
                typeof(PathfindingMod).Assembly.GetName().Version?.ToString());
            c.That(typeof(Engine.EngineGuards).Assembly.GetName().Version?.ToString(3) == "2.3.0", "the engine DLL 2.3.0");
            c.That(File.ReadAllText(Path.Combine(Root, "Engine", "MeitouPathfinding.Engine.csproj")).Contains("<Version>2.3.0</Version>"), "the engine project 2.3.0");
            // The minimum version and the reference package are one.
            c.That(manifest.RootElement.GetProperty("gameVersion").GetString() == ">=" + Engine.Targets.OldestGame, "the minimum MeitouClient is the checked one");
            foreach (string project in new[] { Name + ".csproj", Path.Combine("Engine", "MeitouPathfinding.Engine.csproj") })
                c.That(File.ReadAllText(Path.Combine(Root, project)).Contains($"\"Meitou.References\" Version=\"{Engine.Targets.OldestGame}\""), $"{project}: its reference package");
            var assemblies = manifest.RootElement.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()).ToList();
            c.That(assemblies.SequenceEqual(["MeitouPathfinding.Engine.dll", "MeitouPathfinding.dll"]), "meitou.json lists both DLLs",
                string.Join(", ", assemblies));
        }),
    ];
}
