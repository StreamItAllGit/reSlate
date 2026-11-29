// @module: reStation.Core.DiscIngestion.CueTrackTableParser
// @purpose: Parses single- or multi-file .cue sheets (MODE1/MODE2/AUDIO, PREGAP, INDEX 00/01) into DiscTrackEntry records (T3).
// @depends-on: Foundation.Core, reStation.Core.DiscIngestion.DiscManifest
// @exports: CueTrackTableParser

using System.Globalization;
using Foundation.Core;

namespace reStation.Core.DiscIngestion;

/// <summary>Parses <c>.cue</c> sheets into deterministic <see cref="DiscTrackEntry"/> tables.</summary>
public static class CueTrackTableParser
{
    public const int RawSectorBytes = 2352;
    public const int UserSectorBytes = 2048;

    private sealed class MutableTrack
    {
        public int Number;
        public string Kind = "data";
        public string SourceFile = string.Empty;
        public int Stride = RawSectorBytes;
        public long FileBytes;
        public uint Index00Lba;
        public uint Index01Lba;
        public bool HasIndex00;
        public uint PregapSectors;
        public bool IsFirstInFile;
    }

    /// <summary>Populates <see cref="DiscManifest.Tracks"/> from <paramref name="cueSheetPath"/> or primary image metadata.</summary>
    public static void PopulateTracks(DiscManifest manifest, string? cueSheetPath, string primaryImagePath, string mediaRootDir)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        manifest.Tracks.Clear();

        if (!string.IsNullOrWhiteSpace(cueSheetPath) && File.Exists(cueSheetPath))
        {
            List<DiscTrackEntry> parsed = ParseCueFile(cueSheetPath, mediaRootDir);
            if (parsed.Count > 0)
            {
                manifest.Tracks.AddRange(parsed);
                return;
            }
        }

        if (!string.IsNullOrWhiteSpace(primaryImagePath) && File.Exists(primaryImagePath))
        {
            long len = new FileInfo(primaryImagePath).Length;
            int stride = len % RawSectorBytes == 0 ? RawSectorBytes : UserSectorBytes;
            uint sectors = (uint)Math.Max(1L, len / stride);
            manifest.Tracks.Add(new DiscTrackEntry
            {
                TrackNumber = 1,
                Kind = "data",
                StartLba = 0,
                SectorCount = sectors,
                PregapSectors = 0,
                SourceFile = primaryImagePath,
                FileByteOffset = 0
            });
        }
    }

    /// <summary>Parses a <c>.cue</c> file into ordered <see cref="DiscTrackEntry"/> rows with LBA and byte offsets.</summary>
    public static List<DiscTrackEntry> ParseCueFile(string cueSheetPath, string? containedRootDir = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cueSheetPath);
        string fullCue = Path.GetFullPath(cueSheetPath);
        string cueDir = Path.GetDirectoryName(fullCue) ?? ".";
        string containmentRoot = Path.TrimEndingDirectorySeparator(
            string.IsNullOrWhiteSpace(containedRootDir) ? cueDir : Path.GetFullPath(containedRootDir));
        string containmentPrefix = containmentRoot + Path.DirectorySeparatorChar;

        var rawTracks = new List<MutableTrack>();
        string currentFile = string.Empty;
        long currentFileBytes = 0;
        int fileCount = 0;
        bool isFirstTrackInFile = false;
        MutableTrack? active = null;

        foreach (string rawLine in File.ReadLines(fullCue))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("REM ", StringComparison.OrdinalIgnoreCase)) continue;

            if (line.StartsWith("FILE ", StringComparison.OrdinalIgnoreCase))
            {
                string fileName = ExtractQuotedOrSecondToken(line);
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    currentFile = string.Empty;
                    currentFileBytes = 0L;
                    fileCount++;
                    isFirstTrackInFile = true;
                    active = null;
                    continue;
                }
                string candidate = Path.GetFullPath(Path.Combine(cueDir, fileName));
                if (string.Equals(candidate, containmentRoot, StringComparison.OrdinalIgnoreCase)
                    || candidate.StartsWith(containmentPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    currentFile = candidate;
                }
                else
                {
                    string leaf = Path.GetFileName(fileName);
                    currentFile = string.IsNullOrWhiteSpace(leaf)
                        ? string.Empty
                        : AppEnvironment.AssertPathContained(Path.Combine(containmentRoot, leaf), containmentRoot);
                }
                currentFileBytes = File.Exists(currentFile) ? new FileInfo(currentFile).Length : 0L;
                fileCount++;
                isFirstTrackInFile = true;
                active = null;
                continue;
            }

            if (line.StartsWith("TRACK ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
                {
                    string mode = parts[2].ToUpperInvariant();
                    bool isAudio = mode == "AUDIO";
                    int stride = mode.Contains("2048", StringComparison.Ordinal) ? UserSectorBytes : RawSectorBytes;
                    active = new MutableTrack
                    {
                        Number = num,
                        Kind = isAudio ? "audio" : "data",
                        SourceFile = currentFile,
                        Stride = stride,
                        FileBytes = currentFileBytes,
                        IsFirstInFile = isFirstTrackInFile
                    };
                    isFirstTrackInFile = false;
                    rawTracks.Add(active);
                }
                continue;
            }

            if (active is null) continue;
            if (line.StartsWith("PREGAP ", StringComparison.OrdinalIgnoreCase))
            {
                active.PregapSectors = ParseMsfToLba(line[7..].Trim());
            }
            else if (line.StartsWith("INDEX ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
                {
                    uint lba = ParseMsfToLba(parts[2]);
                    if (idx == 0) { active.Index00Lba = lba; active.HasIndex00 = true; }
                    else if (idx == 1) { active.Index01Lba = lba; }
                }
            }
        }

        if (rawTracks.Count == 0) return new List<DiscTrackEntry>();

        bool singleBackingFile = fileCount <= 1;
        var result = new List<DiscTrackEntry>(rawTracks.Count);
        uint discCursorLba = 0;

        for (int i = 0; i < rawTracks.Count; i++)
        {
            MutableTrack cur = rawTracks[i];
            if (singleBackingFile)
            {
                uint start = cur.Index01Lba;
                uint pregap = cur.HasIndex00 && cur.Index01Lba >= cur.Index00Lba
                    ? cur.Index01Lba - cur.Index00Lba
                    : cur.PregapSectors;
                uint totalFileSectors = cur.FileBytes > 0 ? (uint)(cur.FileBytes / cur.Stride) : 0U;
                uint nextStart = i + 1 < rawTracks.Count
                    ? rawTracks[i + 1].Index01Lba
                    : totalFileSectors;
                uint sectorCount = nextStart > start ? nextStart - start : 0U;
                result.Add(new DiscTrackEntry
                {
                    TrackNumber = cur.Number,
                    Kind = cur.Kind,
                    StartLba = start,
                    SectorCount = sectorCount,
                    PregapSectors = pregap,
                    SourceFile = cur.SourceFile,
                    FileByteOffset = (long)start * cur.Stride
                });
            }
            else
            {
                bool sameFileNext = i + 1 < rawTracks.Count &&
                                    string.Equals(rawTracks[i + 1].SourceFile, cur.SourceFile, StringComparison.OrdinalIgnoreCase);
                uint totalFileSectors = cur.FileBytes > 0 ? (uint)(cur.FileBytes / cur.Stride) : 0U;
                uint trackStartInFile = cur.Index01Lba;
                uint pregap = cur.HasIndex00 && cur.Index01Lba >= cur.Index00Lba
                    ? cur.Index01Lba - cur.Index00Lba
                    : cur.PregapSectors;
                uint endInFile = sameFileNext ? rawTracks[i + 1].Index01Lba : totalFileSectors;
                uint sectorCount = endInFile > trackStartInFile ? endInFile - trackStartInFile : 0U;
                discCursorLba += cur.PregapSectors;
                result.Add(new DiscTrackEntry
                {
                    TrackNumber = cur.Number,
                    Kind = cur.Kind,
                    StartLba = discCursorLba,
                    SectorCount = sectorCount,
                    PregapSectors = pregap,
                    SourceFile = cur.SourceFile,
                    FileByteOffset = (long)trackStartInFile * cur.Stride
                });
                discCursorLba += sectorCount;
            }
        }

        return result;
    }

    private static string ExtractQuotedOrSecondToken(string line)
    {
        int q1 = line.IndexOf('"');
        if (q1 >= 0)
        {
            int q2 = line.IndexOf('"', q1 + 1);
            if (q2 > q1) return line[(q1 + 1)..q2];
        }
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? parts[1] : string.Empty;
    }

    internal static uint ParseMsfToLba(string msf)
    {
        string[] parts = msf.Trim().Split(':');
        if (parts.Length != 3) return 0U;
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ||
            !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int f))
            return 0U;
        return (uint)Math.Max(0, (m * 60 + s) * 75 + f);
    }
}
