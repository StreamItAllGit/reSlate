// @module: reStation.Compiler.PureStaticOverlayPromoter
// @purpose: Promotes bringup.profile.json entries and indirect jump targets into epoch/hash-guarded static overlay chunks (T1).
// @depends-on: System.Security.Cryptography, System.Text, System.Text.Json, reStation.Contracts, reStation.Core.Bringup
// @exports: PureStaticOverlayPromoter

using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using reStation.Contracts;
using reStation.Core.Bringup;

namespace reStation.Compiler;

/// <summary>Promotes <see cref="BringupProfileDocument"/> overlay and indirect-jump telemetry into pure-static seeds and guarded chunks.</summary>
public static class PureStaticOverlayPromoter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Loads and validates a <see cref="BringupProfileDocument"/> JSON snapshot.</summary>
    public static BringupProfileDocument LoadProfile(string profilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profilePath);
        string full = Path.GetFullPath(profilePath);
        if (!File.Exists(full))
            throw new FileNotFoundException($"Bringup profile was not found: '{full}'.", full);

        using FileStream fs = new(full, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
        BringupProfileDocument? doc = JsonSerializer.Deserialize<BringupProfileDocument>(fs, JsonOptions);
        if (doc is null || doc.SchemaVersion < 1)
            throw new InvalidDataException($"Bringup profile '{full}' has invalid schemaVersion.");
        return doc;
    }

    /// <summary>Validates <c>--promote-profile</c> and <c>--require-pure-static</c> options and resolves effective execution tier.</summary>
    internal static bool TryPrepareOptions(
        RecompCompilerOptions options,
        out BringupProfileDocument? profile,
        out string effectiveExecutionTier,
        out string? error)
    {
        ArgumentNullException.ThrowIfNull(options);
        profile = null;
        error = null;
        string requestedTier = ReStationExecutionTierModes.Normalize(options.ExecutionTierMode);
        effectiveExecutionTier = requestedTier;

        if (!string.IsNullOrWhiteSpace(options.PromoteProfilePath))
        {
            try
            {
                profile = LoadProfile(options.PromoteProfilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                error = $"Failed to load --promote-profile: {ex.Message}";
                return false;
            }
        }

        if (options.RequirePureStatic)
        {
            if (options.ExecutionTierExplicit &&
                !string.Equals(requestedTier, ReStationExecutionTierModes.StaticAotOnly, StringComparison.Ordinal))
            {
                error = $"--require-pure-static cannot be combined with explicit --execution-tier '{requestedTier}'; expected '{ReStationExecutionTierModes.StaticAotOnly}'.";
                return false;
            }
            if (profile is not null && profile.IsSpinWatchdogTripped)
            {
                error = "--require-pure-static rejected bringup profile because the non-VBlank spin watchdog was tripped.";
                return false;
            }
            if (profile is not null && profile.Entries.Count == 0 && profile.DiscoveredFunctionCount == 0)
            {
                error = "--require-pure-static rejected empty bringup profile (0 discovered entries).";
                return false;
            }
            effectiveExecutionTier = ReStationExecutionTierModes.StaticAotOnly;
        }

        return true;
    }

    /// <summary>Merges AOT recipe seeds with matching <see cref="BringupProfileDocument"/> function and indirect-jump targets for <paramref name="exe"/>.</summary>
    internal static IReadOnlyCollection<uint>? MergeSeedsForExe(
        DiscoveredExe exe,
        IReadOnlyList<DiscoveredExe> allExes,
        IReadOnlyCollection<uint>? globalSeeds,
        BringupProfileDocument? profile)
    {
        bool hasGlobal = globalSeeds is { Count: > 0 };
        if (!hasGlobal && profile is null) return null;

        var merged = new HashSet<uint>();
        if (hasGlobal)
        {
            uint targetStart = exe.Header.TextAddr;
            uint targetEnd = exe.Header.TextEnd;
            List<DiscoveredExe>? overlapping = CollectOverlappingExes(exe, allExes, targetStart, targetEnd);
            foreach (uint raw in globalSeeds!)
            {
                uint canon = DiscExeLoader.CanonicalRam(raw);
                if (canon < targetStart || canon >= targetEnd) continue;
                if (overlapping is null || !ContainedInAny(canon, overlapping))
                    merged.Add(canon);
            }
        }

        if (profile is not null)
        {
            uint start = DiscExeLoader.CanonicalRam(exe.Header.TextAddr);
            uint end = DiscExeLoader.CanonicalRam(exe.Header.TextEnd);
            IReadOnlyList<BringupFunctionRecord> entries = profile.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                BringupFunctionRecord entry = entries[i];
                uint pc = DiscExeLoader.CanonicalRam(entry.EntryPc);
                bool overlayMatches = entry.OverlayId == exe.ExeId || entry.OverlayId <= 0;
                if (overlayMatches && pc >= start && pc < end && (pc & 3U) == 0U)
                    merged.Add(pc);
            }
            IReadOnlyList<BringupIndirectJumpRecord> jumps = profile.IndirectJumpTargets;
            for (int i = 0; i < jumps.Count; i++)
            {
                uint dst = DiscExeLoader.CanonicalRam(jumps[i].TargetPc);
                if (dst >= start && dst < end && (dst & 3U) == 0U)
                    merged.Add(dst);
            }
        }

        if (merged.Count == 0) return null;
        uint[] sorted = new uint[merged.Count];
        merged.CopyTo(sorted);
        Array.Sort(sorted);
        return sorted;
    }

    /// <summary>Emits epoch/hash-guarded static overlay dispatch chunks (<c>OverlayChunk_&lt;id&gt;.g.cs</c>) for overlay modules.</summary>
    internal static IReadOnlyList<string> EmitOverlayChunks(
        string outDir,
        string rootNamespace,
        IReadOnlyList<GeneratedExeSpec> specs,
        BringupProfileDocument? profile,
        List<string> emittedFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootNamespace);
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(emittedFiles);

        var chunkPaths = new List<string>();
        var sb = new StringBuilder(2048);
        using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        for (int i = 0; i < specs.Count; i++)
        {
            GeneratedExeSpec spec = specs[i];
            if (!spec.IsOverlay) continue;

            string modDir = Path.Combine(outDir, spec.FolderName);
            Directory.CreateDirectory(modDir);
            string epochDigest = ComputePromotionEpochDigest(spec, profile, sha);
            string path = Path.Combine(modDir, $"OverlayChunk_{spec.FolderName}.g.cs");

            sb.Clear();
            sb.Append("// <auto-generated /> Pure-static epoch/hash-guarded overlay chunk for ").AppendLine(spec.ExeName);
            sb.AppendLine("using System.Security.Cryptography;");
            sb.AppendLine("using reStation.Contracts;");
            sb.AppendLine();
            sb.Append("namespace ").Append(rootNamespace).Append('.').Append(spec.FolderName).AppendLine(";");
            sb.AppendLine();
            sb.Append("public sealed partial class ").Append(spec.ClassName).AppendLine(" : IOverlayRecompModule");
            sb.AppendLine("{");
            sb.Append("    public const string PromotedEpochSha256Hex = \"").Append(epochDigest).AppendLine("\";");
            sb.Append("    public const int PromotedFunctionCount = ").Append(spec.Functions.Count).AppendLine(";");
            sb.AppendLine();
            sb.AppendLine("    public bool VerifyPromotedOverlayGuard(IReStationCpu cpu)");
            sb.AppendLine("    {");
            sb.AppendLine("        if (cpu is null) return false;");
            sb.AppendLine("        byte[]? ram = cpu.Ram;");
            sb.AppendLine("        if (ram is null) return false;");
            sb.AppendLine("        ITextScopedOverlayRecompModule? scoped = this as ITextScopedOverlayRecompModule;");
            sb.AppendLine("        uint verifyStart = scoped is not null && scoped.VerifiedTextSizeBytes > 0 ? scoped.VerifiedTextStart : LoadRamAddress;");
            sb.AppendLine("        int verifyLen = scoped is not null && scoped.VerifiedTextSizeBytes > 0 ? scoped.VerifiedTextSizeBytes : ContentSizeBytes;");
            sb.AppendLine("        string expectedSha = scoped is not null && !string.IsNullOrEmpty(scoped.TextSha256Hex) ? scoped.TextSha256Hex : ContentSha256Hex;");
            sb.AppendLine("        if (verifyLen <= 0 || string.IsNullOrEmpty(expectedSha)) return false;");
            sb.AppendLine("        int offset = (int)(verifyStart & 0x1FFFFFFFU);");
            sb.AppendLine("        if (offset < 0 || offset + verifyLen > ram.Length) return false;");
            sb.AppendLine("        string actual = Convert.ToHexString(SHA256.HashData(ram.AsSpan(offset, verifyLen))).ToLowerInvariant();");
            sb.AppendLine("        return string.Equals(actual, expectedSha, StringComparison.OrdinalIgnoreCase);");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public bool TryExecutePromotedStatic(IReStationCpu cpu, uint pc) =>");
            sb.AppendLine("        VerifyPromotedOverlayGuard(cpu) && TryExecuteFunction(cpu, pc);");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Utf8NoBom);
            emittedFiles.Add(path);
            chunkPaths.Add(path);
        }

        return chunkPaths;
    }

    internal static string ComputePromotionEpochDigest(GeneratedExeSpec spec, BringupProfileDocument? profile)
    {
        using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        return ComputePromotionEpochDigest(spec, profile, sha);
    }

    private static string ComputePromotionEpochDigest(GeneratedExeSpec spec, BringupProfileDocument? profile, IncrementalHash sha)
    {
        Span<byte> buf = stackalloc byte[256];
        int written = 0;

        AppendIntUtf8(sha, buf, ref written, spec.ExeId);
        AppendByte(sha, buf, ref written, (byte)'|');
        AppendStringUtf8(sha, buf, ref written, spec.ContentSha256Hex);
        AppendByte(sha, buf, ref written, (byte)'|');
        AppendStringUtf8(sha, buf, ref written, spec.TextSha256Hex);
        AppendByte(sha, buf, ref written, (byte)'|');
        AppendStringUtf8(sha, buf, ref written, profile?.ModuleId);
        AppendByte(sha, buf, ref written, (byte)'|');
        AppendIntUtf8(sha, buf, ref written, profile?.DiscoveredFunctionCount ?? 0);

        List<GeneratedFnSpec> functions = spec.Functions;
        int fnCount = functions.Count;
        if (fnCount > 0)
        {
            uint[] addrs = ArrayPool<uint>.Shared.Rent(fnCount);
            try
            {
                for (int i = 0; i < fnCount; i++) addrs[i] = functions[i].Addr;
                Array.Sort(addrs, 0, fnCount);
                for (int i = 0; i < fnCount; i++)
                {
                    if (written + 9 > buf.Length)
                    {
                        sha.AppendData(buf[..written]);
                        written = 0;
                    }
                    buf[written++] = (byte)'|';
                    WriteHex8UpperAscii(addrs[i], buf.Slice(written, 8));
                    written += 8;
                }
            }
            finally
            {
                ArrayPool<uint>.Shared.Return(addrs);
            }
        }

        if (written > 0) sha.AppendData(buf[..written]);
        Span<byte> hash = stackalloc byte[32];
        _ = sha.TryGetHashAndReset(hash, out _);
        return FormatLowerHex(hash);
    }

    private static void AppendByte(IncrementalHash sha, Span<byte> buf, ref int written, byte b)
    {
        if (written >= buf.Length) { sha.AppendData(buf[..written]); written = 0; }
        buf[written++] = b;
    }

    private static void AppendIntUtf8(IncrementalHash sha, Span<byte> buf, ref int written, int value)
    {
        if (written + 16 > buf.Length) { sha.AppendData(buf[..written]); written = 0; }
        _ = value.TryFormat(buf[written..], out int n, provider: CultureInfo.InvariantCulture);
        written += n;
    }

    private static void AppendStringUtf8(IncrementalHash sha, Span<byte> buf, ref int written, string? s)
    {
        if (string.IsNullOrEmpty(s)) return;
        int maxBytes = Encoding.UTF8.GetMaxByteCount(s.Length);
        if (maxBytes <= buf.Length)
        {
            if (written + maxBytes > buf.Length) { sha.AppendData(buf[..written]); written = 0; }
            written += Encoding.UTF8.GetBytes(s, buf[written..]);
            return;
        }
        if (written > 0) { sha.AppendData(buf[..written]); written = 0; }
        byte[] rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            int n = Encoding.UTF8.GetBytes(s, rented);
            sha.AppendData(rented.AsSpan(0, n));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static void WriteHex8UpperAscii(uint value, Span<byte> dst)
    {
        ReadOnlySpan<byte> hex = "0123456789ABCDEF"u8;
        for (int i = 7; i >= 0; i--)
        {
            dst[i] = hex[(int)(value & 0xFU)];
            value >>= 4;
        }
    }

    private static string FormatLowerHex(ReadOnlySpan<byte> bytes)
    {
        Span<char> chars = stackalloc char[bytes.Length * 2];
        const string hex = "0123456789abcdef";
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            chars[i * 2] = hex[b >> 4];
            chars[i * 2 + 1] = hex[b & 0xF];
        }
        return new string(chars);
    }

    private static List<DiscoveredExe>? CollectOverlappingExes(
        DiscoveredExe target,
        IReadOnlyList<DiscoveredExe> allExes,
        uint targetStart,
        uint targetEnd)
    {
        if (allExes.Count <= 1) return null;
        List<DiscoveredExe>? overlapping = null;
        for (int i = 0; i < allExes.Count; i++)
        {
            DiscoveredExe other = allExes[i];
            if (ReferenceEquals(other, target)) continue;
            if (other.Header.TextAddr < targetEnd && other.Header.TextEnd > targetStart)
            {
                overlapping ??= new List<DiscoveredExe>(4);
                overlapping.Add(other);
            }
        }
        return overlapping;
    }

    private static bool ContainedInAny(uint canonAddr, List<DiscoveredExe> exes)
    {
        for (int i = 0; i < exes.Count; i++)
        {
            DiscoveredExe other = exes[i];
            if (canonAddr >= other.Header.TextAddr && canonAddr < other.Header.TextEnd)
                return true;
        }
        return false;
    }
}
