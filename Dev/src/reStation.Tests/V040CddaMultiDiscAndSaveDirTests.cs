// @module: reStation.Tests.V040CddaMultiDiscAndSaveDirTests
// @purpose: Verifies v0.4.0 T3 Redbook CD-DA + SPU Mixer and T4 Unified Multi-Disc Virtual Volume + DISC RSTX + --save-dir routing.
// @depends-on: Xunit, Foundation.Core, reStation.Contracts, reStation.Core, reStation.Player
// @exports: V040CddaMultiDiscAndSaveDirTests

using System.Buffers.Binary;
using System.IO.Compression;
using Foundation.Core;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Audio;
using reStation.Core.Bios;
using reStation.Core.CdRom;
using reStation.Core.Cpu;
using reStation.Core.DiscIngestion;
using reStation.Core.Gpu;
using reStation.Core.Saves;
using reStation.Player;
using Xunit;

namespace reStation.Tests;

public sealed class V040CddaMultiDiscAndSaveDirTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "reslate-v040-t3t4-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => TestTempCleanup.TryDeleteDirectory(_tempRoot, nameof(V040CddaMultiDiscAndSaveDirTests));

    private static byte[] IssueCdCmd(PsxCpu cpu, byte cmd, params byte[] args)
    {
        cpu.CdRom.WriteRegister(0, 1);
        cpu.CdRom.WriteRegister(3, 0x1F);
        cpu.CdRom.WriteRegister(0, 0);
        foreach (byte b in args) cpu.CdRom.WriteRegister(2, b);
        cpu.CdRom.WriteRegister(1, cmd);
        cpu.TotalCycles += 500;
        cpu.CdRom.TickTo(cpu.TotalCycles);
        var resp = new List<byte>(8);
        while ((cpu.CdRom.ReadRegister(0) & 0x20) != 0) resp.Add(cpu.CdRom.ReadRegister(1));
        return resp.ToArray();
    }

    private static void WriteSyntheticPsxIso(string path, string serialFileName, byte[]? exePayload = null)
    {
        byte[] iso = new byte[40 * 2048];
        int pvd = 16 * 2048;
        iso[pvd] = 1;
        System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(iso, pvd + 1);
        iso[pvd + 6] = 1;
        System.Text.Encoding.ASCII.GetBytes("RESLATE_VOL").CopyTo(iso, pvd + 40);
        BinaryPrimitives.WriteUInt32LittleEndian(iso.AsSpan(pvd + 80), 40U);
        BinaryPrimitives.WriteUInt16LittleEndian(iso.AsSpan(pvd + 128), 2048);

        int dirLba = 18;
        int rootDir = pvd + 156;
        rootDir.ToString();
        iso[pvd + 156] = 34;
        BinaryPrimitives.WriteUInt32LittleEndian(iso.AsSpan(pvd + 156 + 2), (uint)dirLba);
        BinaryPrimitives.WriteUInt32LittleEndian(iso.AsSpan(pvd + 156 + 10), 2048U);
        iso[pvd + 156 + 25] = 2;

        byte[] content = exePayload ?? CreatePsxExe(0x80010000U);
        int fileLba = 20;
        int off = dirLba * 2048;
        byte[] nameBytes = System.Text.Encoding.ASCII.GetBytes($"{serialFileName};1");
        int recLen = (33 + nameBytes.Length + 1) & ~1;
        iso[off] = (byte)recLen;
        BinaryPrimitives.WriteUInt32LittleEndian(iso.AsSpan(off + 2), (uint)fileLba);
        BinaryPrimitives.WriteUInt32LittleEndian(iso.AsSpan(off + 10), (uint)content.Length);
        iso[off + 32] = (byte)nameBytes.Length;
        nameBytes.CopyTo(iso, off + 33);
        content.CopyTo(iso, fileLba * 2048);

        File.WriteAllBytes(path, iso);
    }

    private static byte[] CreatePsxExe(uint pc0)
    {
        byte[] exe = new byte[0x800 + 16];
        System.Text.Encoding.ASCII.GetBytes("PS-X EXE").CopyTo(exe, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x10), pc0);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x18), 0x80010000U);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x1C), 16U);
        return exe;
    }

    [Fact]
    public void CueTrackTable_CddaPlayback_AndSpuMixerWithCddaVolume_WorkWithZeroDropsInFastForward()
    {
        Directory.CreateDirectory(_tempRoot);
        string audioBin = Path.Combine(_tempRoot, "track2.bin");
        byte[] audioSectors = new byte[4 * 2352];
        for (int i = 0; i < audioSectors.Length; i += 4)
        {
            BinaryPrimitives.WriteInt16LittleEndian(audioSectors.AsSpan(i), 8000);
            BinaryPrimitives.WriteInt16LittleEndian(audioSectors.AsSpan(i + 2), -8000);
        }
        File.WriteAllBytes(audioBin, audioSectors);

        string dataBin = Path.Combine(_tempRoot, "track1.bin");
        File.WriteAllBytes(dataBin, new byte[150 * 2352]);

        string cuePath = Path.Combine(_tempRoot, "multi.cue");
        File.WriteAllText(cuePath,
            "FILE \"track1.bin\" BINARY\r\n" +
            "  TRACK 01 MODE2/2352\r\n" +
            "    INDEX 01 00:00:00\r\n" +
            "FILE \"track2.bin\" BINARY\r\n" +
            "  TRACK 02 AUDIO\r\n" +
            "    INDEX 01 00:00:00\r\n");

        List<DiscTrackEntry> tracks = CueTrackTableParser.ParseCueFile(cuePath, _tempRoot);
        Assert.Equal(2, tracks.Count);
        Assert.Equal("data", tracks[0].Kind);
        Assert.Equal("audio", tracks[1].Kind);
        Assert.Equal(150U, tracks[1].StartLba);

        var settings = new RecompSettings { CddaVolume = 0.5, MasterVolume = 1.0, IsFastForwardEnabled = true, FastForwardMultiplier = 2.0 };
        using var cpu = new PsxCpu(settings, _tempRoot, new SoftwareCpuRenderBackend());
        var manifest = new DiscManifest { ModuleId = "cdda-test", SerialNumber = "SLUS-77701", PrimaryImagePath = dataBin, Tracks = tracks };
        cpu.AttachDisc(manifest);

        byte[] tn = IssueCdCmd(cpu, 0x13); // CdlGetTN
        Assert.Equal([0x02, 0x01, 0x02], tn);

        byte[] td = IssueCdCmd(cpu, 0x14, 0x02); // CdlGetTD(track 2 = LBA 150 -> 00:04:00 BCD)
        Assert.Equal([0x02, 0x00, 0x04], td);

        // CdlPlay track 2 -> advance 75 Hz cycles -> check CdlGetlocP track-relative vs abs
        _ = IssueCdCmd(cpu, 0x03, 0x02);
        Assert.True(cpu.CdRom.IsCddaPlaying);
        cpu.TotalCycles += PsxCdRomTiming.CyclesPerSectorSingleSpeed;
        cpu.CdRom.TickTo(cpu.TotalCycles);
        Assert.Equal(1L, cpu.CdRom.CddaSectorsPlayed);
        Assert.True(cpu.Spu.PendingCddaFrames > 0);

        byte[] locP = IssueCdCmd(cpu, 0x11);
        Assert.Equal(0x02, locP[0]); // track 2 BCD
        Assert.Equal(0x01, locP[4]); // rel frames = 00:00:01

        cpu.Spu.RenderFrames(PsxSpu.CddaQueueCapacityFrames / 4);
        Assert.Equal(0L, cpu.Spu.XaDrops);
        Assert.Equal(0L, cpu.Spu.CddaDrops);
        Assert.True(cpu.Spu.Output.BufferedSamples > 0);

        _ = IssueCdCmd(cpu, 0x09); // CdlPause
        Assert.False(cpu.CdRom.IsCddaPlaying);
    }

    [Fact]
    public async Task MultiDiscVirtualVolume_AutoSwitchesZeroPrompt_RoundTripsDiscRstx_AndIsolatesSaveDir()
    {
        Directory.CreateDirectory(_tempRoot);
        string mediaDir = Path.Combine(_tempRoot, "media");
        string dataDir = Path.Combine(_tempRoot, "data");
        string customSaveDir = Path.Combine(_tempRoot, "custom-saves");
        Directory.CreateDirectory(mediaDir);
        Directory.CreateDirectory(dataDir);

        string iso1 = Path.Combine(mediaDir, "disc1.iso");
        string iso2 = Path.Combine(mediaDir, "disc2.iso");
        WriteSyntheticPsxIso(iso1, "BOOT1.EXE", CreatePsxExe(0x80010000U));
        WriteSyntheticPsxIso(iso2, "DISC2.EXE", CreatePsxExe(0x80020000U));
        string m3u = Path.Combine(mediaDir, "game.m3u");
        File.WriteAllLines(m3u, ["disc1.iso", "disc2.iso"]);

        var moduleManifest = new ReStationModuleManifest { ModuleId = "multi-mod", SerialNumber = "SLUS-88801", Title = "MultiDisc" };
        DiscIngestResult ingest = await DiscVerifierAndExtractor.IngestAsync(m3u, dataDir, moduleManifest);
        Assert.True(ingest.Success, ingest.Message);
        Assert.NotNull(ingest.Manifest);
        Assert.Equal(2, ingest.Manifest!.DiscCount);

        using var cpu = new PsxCpu(new RecompSettings(), dataDir, new SoftwareCpuRenderBackend(), saveDirectory: customSaveDir);
        cpu.AttachDisc(ingest.Manifest);
        Assert.Equal(2, cpu.CdRom.DiscCount);
        Assert.Equal(0, cpu.CdRom.ActiveDiscIndex);

        // Zero-prompt auto-switch when looking up DISC2.EXE!
        Assert.True(cpu.CdRom.TryAutoSwitchDiscForFile("DISC2.EXE"));
        Assert.Equal(1, cpu.CdRom.ActiveDiscIndex);
        Assert.Equal("SLUS-88801 | Disc 2/2 (1 files)", UiOverlayPresenter.FormatDiscInfo(cpu.Disc, cpu.CdRom.ActiveDiscIndex, cpu.CdRom.DiscCount));

        // --save-dir routed MemCardMcrStore + QuickSaveManager + "DISC" RSTX chunk round-trip
        Assert.StartsWith(Path.GetFullPath(customSaveDir), cpu.Bios.MemCard.MemcardsDirectory, StringComparison.OrdinalIgnoreCase);
        QuickSaveManager.Save(cpu, dataDir, "multi-mod", 0);
        string slotPath = QuickSaveManager.GetSlotPath(dataDir, "multi-mod", 0, customSaveDir);
        Assert.StartsWith(Path.Combine(Path.GetFullPath(customSaveDir), "saves"), slotPath, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(slotPath));

        // Switch back to Disc 0, then quick-load slot 0 -> restores Disc 1 automatically!
        Assert.True(cpu.CdRom.SwitchDisc(0));
        Assert.Equal(0, cpu.CdRom.ActiveDiscIndex);
        Assert.True(QuickSaveManager.TryLoad(cpu, dataDir, "multi-mod", 0));
        Assert.Equal(1, cpu.CdRom.ActiveDiscIndex);

        // Escape rejection under APP_ISOLATED_TEST=1
        string? prevIso = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", "1");
        try
        {
            Assert.Throws<InvalidOperationException>(() => MemCardMcrStore.ResolveSaveBaseDir(dataDir, @"C:\forbidden\escape"));
            Assert.Throws<InvalidOperationException>(() => MemCardMcrStore.ResolveSaveBaseDir(dataDir, @"..\..\escape"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso);
        }

        // Prefix-bypass containment check in CueTrackTableParser (e.g. disc vs disc_other) & cyclic .m3u rejection
        string cueRoot = Path.Combine(_tempRoot, "disc");
        string siblingEscape = Path.Combine(_tempRoot, "disc_other");
        Directory.CreateDirectory(cueRoot);
        Directory.CreateDirectory(siblingEscape);
        File.WriteAllBytes(Path.Combine(siblingEscape, "evil.bin"), new byte[16]);
        string evilCue = Path.Combine(cueRoot, "prefix.cue");
        File.WriteAllLines(evilCue, ["FILE \"..\\disc_other\\evil.bin\" BINARY", "  TRACK 01 MODE2/2352", "    INDEX 01 00:00:00"]);
        List<DiscTrackEntry> parsed = CueTrackTableParser.ParseCueFile(evilCue, cueRoot);
        Assert.Single(parsed);
        Assert.Equal(Path.Combine(cueRoot, "evil.bin"), parsed[0].SourceFile);

        string cyclicM3u = Path.Combine(mediaDir, "cyclic.m3u");
        File.WriteAllLines(cyclicM3u, ["cyclic.m3u"]);
        MultiDiscVolumeResult cyclicResult = await MultiDiscVolumeManager.IngestVolumeAsync(cyclicM3u, dataDir, moduleManifest);
        Assert.False(cyclicResult.Success);
        Assert.Contains("Nested or cyclic", cyclicResult.Message, StringComparison.OrdinalIgnoreCase);
    }
}
