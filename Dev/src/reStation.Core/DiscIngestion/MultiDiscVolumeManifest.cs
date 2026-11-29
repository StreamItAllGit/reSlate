// @module: reStation.Core.DiscIngestion.MultiDiscVolumeManifest
// @purpose: Unified multi-disc virtual volume manifest (<dataDir>\gamedata\disc_volume.json) aligned with Standard 18 activeDiscIndex/discCount (T4).
// @depends-on: System.Text.Json
// @exports: MultiDiscEntry, MultiDiscVolumeManifest

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace reStation.Core.DiscIngestion;

/// <summary>Metadata for one disc pre-indexed inside a unified multi-disc virtual volume.</summary>
public sealed class MultiDiscEntry
{
    [JsonPropertyName("discIndex")] public int DiscIndex { get; set; }
    [JsonPropertyName("sourceFile")] public string SourceFile { get; set; } = string.Empty;
    [JsonPropertyName("gameDataSubdir")] public string GameDataSubdir { get; set; } = string.Empty;
    [JsonPropertyName("serialNumber")] public string SerialNumber { get; set; } = string.Empty;
    [JsonPropertyName("volumeId")] public string VolumeId { get; set; } = string.Empty;
    [JsonPropertyName("discManifestPath")] public string DiscManifestPath { get; set; } = string.Empty;
}

/// <summary>Unified virtual volume tracking 1..N pre-indexed PS1 discs for prompt-free hot-switching.</summary>
public sealed class MultiDiscVolumeManifest
{
    public const string FileName = "disc_volume.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("moduleId")] public string ModuleId { get; set; } = string.Empty;
    [JsonPropertyName("virtualDiscVolumeId")] public string VirtualDiscVolumeId { get; set; } = string.Empty;
    [JsonPropertyName("activeDiscIndex")] public int ActiveDiscIndex { get; set; }
    [JsonPropertyName("discCount")] public int DiscCount { get; set; } = 1;
    [JsonPropertyName("discs")] public List<MultiDiscEntry> Discs { get; set; } = new();

    public static string GetVolumePath(string dataDir) =>
        Path.Combine(DiscManifest.GetGameDataDir(dataDir), FileName);

    public static MultiDiscVolumeManifest? TryLoad(string dataDir)
    {
        string path = GetVolumePath(dataDir);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<MultiDiscVolumeManifest>(File.ReadAllText(path, Encoding.UTF8), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(string dataDir)
    {
        string path = GetVolumePath(dataDir);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    public MultiDiscEntry? GetEntry(int discIndex) =>
        Discs.FirstOrDefault(d => d.DiscIndex == discIndex);
}
