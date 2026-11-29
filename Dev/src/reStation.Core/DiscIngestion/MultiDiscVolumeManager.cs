// @module: reStation.Core.DiscIngestion.MultiDiscVolumeManager
// @purpose: Pre-indexes .m3u playlists or multi-disc .cue/.chd sets into <dataDir>\gamedata\disc_<idx>\ for 0-prompt disc switching (T4).
// @depends-on: System.Security.Cryptography, Foundation.Core, reStation.Contracts
// @exports: MultiDiscVolumeResult, MultiDiscVolumeManager

using System.Security.Cryptography;
using System.Text;
using Foundation.Core;
using reStation.Contracts;

namespace reStation.Core.DiscIngestion;

/// <summary>Outcome of indexing a single disc or multi-disc virtual volume.</summary>
public sealed record MultiDiscVolumeResult(
    bool Success,
    string Message,
    MultiDiscVolumeManifest? Volume,
    DiscManifest? ActiveManifest);

public static class MultiDiscVolumeManager
{
    /// <summary>Parses a <c>.m3u</c> playlist resolving contained relative or explicit disc paths.</summary>
    public static IReadOnlyList<string> ParseM3uPlaylist(string m3uPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(m3uPath);
        string fullM3u = Path.GetFullPath(m3uPath);
        if (!File.Exists(fullM3u))
            throw new FileNotFoundException($"M3U playlist was not found: '{fullM3u}'.", fullM3u);

        string playlistDir = Path.GetDirectoryName(fullM3u) ?? ".";
        var entries = new List<string>();
        foreach (string raw in File.ReadLines(fullM3u, Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            string resolved = Path.IsPathRooted(line)
                ? Path.GetFullPath(line)
                : AppEnvironment.AssertPathContained(Path.GetFullPath(Path.Combine(playlistDir, line)), playlistDir);
            entries.Add(resolved);
        }
        return entries;
    }

    /// <summary>Ingests a <c>.m3u</c> set (or single image) into <c>&lt;dataDir&gt;\gamedata\disc_&lt;idx&gt;\</c> and saves <c>disc_volume.json</c>.</summary>
    public static async Task<MultiDiscVolumeResult> IngestVolumeAsync(
        string inputPath,
        string dataDir,
        IReStationModuleManifest module,
        ReStationLogger? logger = null,
        string? toolsBaseDirectory = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        ArgumentNullException.ThrowIfNull(module);

        string fullInput = Path.GetFullPath(inputPath);
        if (!File.Exists(fullInput))
            return new MultiDiscVolumeResult(false, $"Disc volume input not found: '{fullInput}'.", null, null);

        IReadOnlyList<string> discInputs = string.Equals(Path.GetExtension(fullInput), ".m3u", StringComparison.OrdinalIgnoreCase)
            ? ParseM3uPlaylist(fullInput)
            : [fullInput];
        if (discInputs.Count == 0)
            return new MultiDiscVolumeResult(false, $"Playlist '{Path.GetFileName(fullInput)}' contains no disc entries.", null, null);

        string gameDataRoot = DiscManifest.GetGameDataDir(dataDir);
        Directory.CreateDirectory(gameDataRoot);
        var entries = new List<MultiDiscEntry>(discInputs.Count);
        DiscManifest? activeManifest = null;
        string volIdSeed = $"{module.ModuleId}|{string.Join('|', discInputs.Select(Path.GetFileName))}";
        string volumeId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(volIdSeed)))[..16].ToLowerInvariant();

        for (int idx = 0; idx < discInputs.Count; idx++)
        {
            ct.ThrowIfCancellationRequested();
            if (string.Equals(Path.GetExtension(discInputs[idx]), ".m3u", StringComparison.OrdinalIgnoreCase))
                return new MultiDiscVolumeResult(false, $"Nested or cyclic .m3u playlist entry rejected: '{Path.GetFileName(discInputs[idx])}'.", null, null);
            string discDataRoot = AppEnvironment.AssertPathContained(Path.Combine(gameDataRoot, $"disc_{idx}"), gameDataRoot);
            DiscIngestResult sub = await DiscVerifierAndExtractor.IngestAsync(
                discInputs[idx], discDataRoot, module, logger, toolsBaseDirectory, ct).ConfigureAwait(false);
            if (!sub.Success || sub.Manifest is null)
                return new MultiDiscVolumeResult(false, $"Disc {idx + 1}/{discInputs.Count} ingest failed: {sub.Message}", null, null);

            sub.Manifest.ActiveDiscIndex = idx;
            sub.Manifest.DiscCount = discInputs.Count;
            sub.Manifest.Save(discDataRoot);

            string relSubdir = Path.Combine("gamedata", $"disc_{idx}", "gamedata");
            entries.Add(new MultiDiscEntry
            {
                DiscIndex = idx,
                SourceFile = Path.GetFileName(discInputs[idx]),
                GameDataSubdir = relSubdir,
                SerialNumber = sub.Manifest.SerialNumber,
                VolumeId = sub.Manifest.VolumeId,
                DiscManifestPath = Path.Combine(relSubdir, DiscManifest.FileName)
            });

            if (idx == 0)
                activeManifest = sub.Manifest;
        }

        var volume = new MultiDiscVolumeManifest
        {
            ModuleId = module.ModuleId,
            VirtualDiscVolumeId = volumeId,
            ActiveDiscIndex = 0,
            DiscCount = discInputs.Count,
            Discs = entries
        };
        volume.Save(dataDir);

        if (activeManifest is not null)
        {
            var rootManifest = CloneForRoot(activeManifest, activeIndex: 0, discCount: discInputs.Count);
            rootManifest.Save(dataDir);
            activeManifest = rootManifest;
        }

        return new MultiDiscVolumeResult(
            true,
            $"Indexed unified virtual volume '{volumeId}' ({discInputs.Count} disc(s)).",
            volume,
            activeManifest);
    }

    /// <summary>Loads the <see cref="DiscManifest"/> and its backing gamedata directory for <paramref name="discIndex"/>.</summary>
    public static bool TryResolveDiscManifest(
        MultiDiscVolumeManifest volume,
        string baseDataDir,
        int discIndex,
        out DiscManifest? manifest,
        out string discGameDataDir)
    {
        manifest = null;
        discGameDataDir = string.Empty;
        MultiDiscEntry? entry = volume.GetEntry(discIndex);
        if (entry is null) return false;

        string fullBase = Path.GetFullPath(baseDataDir);
        string subRoot = Path.GetFullPath(Path.Combine(fullBase, "gamedata", $"disc_{discIndex}"));
        string contained = AppEnvironment.AssertPathContained(subRoot, fullBase);
        manifest = DiscManifest.TryLoad(contained);
        if (manifest is null) return false;
        manifest.ActiveDiscIndex = discIndex;
        manifest.DiscCount = Math.Max(volume.DiscCount, volume.Discs.Count);
        discGameDataDir = DiscManifest.GetGameDataDir(contained);
        return true;
    }

    private static DiscManifest CloneForRoot(DiscManifest src, int activeIndex, int discCount) => new()
    {
        SchemaVersion = src.SchemaVersion,
        ModuleId = src.ModuleId,
        SerialNumber = src.SerialNumber,
        VolumeId = src.VolumeId,
        PrimaryImagePath = src.PrimaryImagePath,
        CueSheetPath = src.CueSheetPath,
        ActiveDiscIndex = activeIndex,
        DiscCount = discCount,
        VerifiedAtUtc = src.VerifiedAtUtc,
        Tracks = new List<DiscTrackEntry>(src.Tracks),
        Files = new List<DiscFileEntry>(src.Files)
    };
}
