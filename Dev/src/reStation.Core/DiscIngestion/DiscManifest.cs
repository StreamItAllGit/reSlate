// @module: reStation.Core.DiscIngestion.DiscManifest
// @purpose: Verified disc manifest (gamedata\disc_manifest.json) mapping ISO9660 files to LBAs for CD-ROM streaming and EXE loading.
// @depends-on: System.Text.Json
// @exports: DiscFileEntry, DiscManifest, DiscIngestResult
// @owner: devv-audio-mdec (T3) — public surface T1-locked (PsxCpu/PsxCdRom/PsxBiosHle consume it).

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace reStation.Core.DiscIngestion;

/// <summary>One track entry (data or Redbook CD-DA audio) parsed from a <c>.cue</c> sheet or single-track image.</summary>
public sealed class DiscTrackEntry
{
    [JsonPropertyName("trackNumber")] public int TrackNumber { get; set; } = 1;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "data";
    [JsonPropertyName("startLba")] public uint StartLba { get; set; }
    [JsonPropertyName("sectorCount")] public uint SectorCount { get; set; }
    [JsonPropertyName("pregapSectors")] public uint PregapSectors { get; set; }
    [JsonPropertyName("sourceFile")] public string SourceFile { get; set; } = string.Empty;
    [JsonPropertyName("fileByteOffset")] public long FileByteOffset { get; set; }
}

/// <summary>One ISO9660 file on the verified disc.</summary>
public sealed class DiscFileEntry
{
    [JsonPropertyName("relativeFile")] public string RelativeFile { get; set; } = string.Empty;
    [JsonPropertyName("lba")] public uint Lba { get; set; }
    [JsonPropertyName("byteLength")] public uint ByteLength { get; set; }
    [JsonPropertyName("sectorCount")] public uint SectorCount { get; set; }
    /// <summary>True for Form2/XA/raw MDEC streams that must be read sector-by-sector from the image.</summary>
    [JsonPropertyName("isForm2Raw")] public bool IsForm2Raw { get; set; }
    [JsonPropertyName("sha256Hex")] public string Sha256 { get; set; } = string.Empty;
}

/// <summary>Module-aware disc manifest persisted under <c>&lt;dataDir&gt;\gamedata\</c>.</summary>
public sealed class DiscManifest
{
    public const string FileName = "disc_manifest.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("moduleId")] public string ModuleId { get; set; } = string.Empty;
    [JsonPropertyName("serialNumber")] public string SerialNumber { get; set; } = string.Empty;
    [JsonPropertyName("volumeId")] public string VolumeId { get; set; } = string.Empty;
    /// <summary>Absolute path of the verified primary raw image (.bin/.iso) used for raw sector reads.</summary>
    [JsonPropertyName("primaryImagePath")] public string PrimaryImagePath { get; set; } = string.Empty;
    [JsonPropertyName("cueSheetPath")] public string? CueSheetPath { get; set; }
    [JsonPropertyName("activeDiscIndex")] public int ActiveDiscIndex { get; set; }
    [JsonPropertyName("discCount")] public int DiscCount { get; set; } = 1;
    [JsonPropertyName("verifiedAtUtc")] public string VerifiedAtUtc { get; set; } = string.Empty;
    [JsonPropertyName("tracks")] public List<DiscTrackEntry> Tracks { get; set; } = new();
    [JsonPropertyName("files")] public List<DiscFileEntry> Files { get; set; } = new();

    public static string GetGameDataDir(string dataDir) => Path.Combine(Path.GetFullPath(dataDir), "gamedata");
    public static string GetManifestPath(string dataDir) => Path.Combine(GetGameDataDir(dataDir), FileName);

    public static DiscManifest? TryLoad(string dataDir)
    {
        string path = GetManifestPath(dataDir);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<DiscManifest>(File.ReadAllText(path, Encoding.UTF8), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(string dataDir)
    {
        string path = GetManifestPath(dataDir);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Finds the file whose sector range contains <paramref name="lba"/>.</summary>
    public DiscFileEntry? FindByLba(uint lba) =>
        Files.FirstOrDefault(f => lba >= f.Lba && lba < f.Lba + Math.Max(1U, f.SectorCount));

    /// <summary>Finds the track containing <paramref name="lba"/> (or null when no track table is present).</summary>
    public DiscTrackEntry? FindTrackByLba(uint lba)
    {
        DiscTrackEntry? match = null;
        foreach (DiscTrackEntry t in Tracks)
        {
            if (lba >= t.StartLba) match = t;
            else break;
        }
        if (match is not null && match.SectorCount > 0 && lba >= match.StartLba + match.SectorCount)
            return null;
        return match;
    }

    /// <summary>Returns the lead-out end LBA implied by the track table or ISO entries.</summary>
    public uint ComputeLeadOutLba()
    {
        if (Tracks.Count > 0)
        {
            DiscTrackEntry last = Tracks[^1];
            return last.StartLba + Math.Max(1U, last.SectorCount);
        }
        uint maxEnd = 0;
        foreach (DiscFileEntry f in Files)
            maxEnd = Math.Max(maxEnd, f.Lba + Math.Max(1U, f.SectorCount));
        return Math.Max(150U, maxEnd);
    }

    /// <summary>Finds a file by name, ignoring case, leading separators, and ISO9660 ";1" version suffixes.</summary>
    public DiscFileEntry? FindByName(string name)
    {
        string wanted = Normalize(name);
        return Files.FirstOrDefault(f => string.Equals(Normalize(f.RelativeFile), wanted, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string name)
    {
        string n = name.Replace('\\', '/').TrimStart('/');
        int semi = n.IndexOf(';');
        return semi >= 0 ? n[..semi] : n;
    }
}

/// <summary>Outcome of verifying/extracting user-supplied disc media.</summary>
public sealed record DiscIngestResult(bool Success, string Message, DiscManifest? Manifest);
