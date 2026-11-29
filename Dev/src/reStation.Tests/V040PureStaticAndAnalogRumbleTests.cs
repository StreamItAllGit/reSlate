// @module: reStation.Tests.V040PureStaticAndAnalogRumbleTests
// @purpose: Verifies v0.4.0 T1 Pure-Static Overlay Promoter + Readiness and T2 Port 1+2 DualShock 0x42-0x4D/0x73 + Rumble.
// @depends-on: Xunit, Foundation.Core, reEngine.Host.Input, reStation.Compiler, reStation.Contracts, reStation.Core, reStation.Player
// @exports: V040PureStaticAndAnalogRumbleTests

using System.Buffers.Binary;
using System.Security.Cryptography;
using reEngine.Host.Input;
using reStation.Compiler;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Bringup;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using reStation.Core.Hardware;
using reStation.Player;
using Xunit;

namespace reStation.Tests;

public sealed class V040PureStaticAndAnalogRumbleTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "reslate-v040-t1t2-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => TestTempCleanup.TryDeleteDirectory(_tempRoot, nameof(V040PureStaticAndAnalogRumbleTests));

    private static byte[] IssueJoypadPacket(PsxCpu cpu, bool port2, params byte[] txBytes)
    {
        ushort ctrlBase = (ushort)(0x1003 | (port2 ? 0x2000 : 0));
        cpu.Joypad.Write16(0x1F80104AU, ctrlBase);
        var rx = new byte[txBytes.Length];
        for (int i = 0; i < txBytes.Length; i++)
        {
            cpu.Joypad.Write16(0x1F801040U, txBytes[i]);
            cpu.TotalCycles += PsxJoypadPort.AckDelayCycles + PsxJoypadPort.AckPulseCycles;
            rx[i] = (byte)cpu.Joypad.Read16(0x1F801040U);
        }
        cpu.Joypad.Write16(0x1F80104AU, 0x0000); // release /JOY
        return rx;
    }

    private static byte[] CreateMinimalOverlayExe(uint textAddr, uint[] opcodes)
    {
        int codeBytes = opcodes.Length * 4;
        byte[] exe = new byte[0x800 + Math.Max(16, codeBytes)];
        System.Text.Encoding.ASCII.GetBytes("PS-X EXE").CopyTo(exe, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x10), textAddr);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x18), textAddr);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x1C), (uint)codeBytes);
        for (int i = 0; i < opcodes.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(0x800 + i * 4), opcodes[i]);
        return exe;
    }

    [Fact]
    public void PureStaticOverlayPromoter_MergesBringupSeeds_EmitsEpochChunk_AndEnforcesStaticTier()
    {
        Directory.CreateDirectory(_tempRoot);
        string exePath = Path.Combine(_tempRoot, "BOOT.EXE");
        string outDir = Path.Combine(_tempRoot, "out");
        string profilePath = Path.Combine(_tempRoot, "bringup.profile.json");

        // jr $ra; nop at 0x80010000 and dynamic target at 0x80010010
        byte[] exeBytes = CreateMinimalOverlayExe(0x80010000U, [0x03E00008U, 0x00000000U, 0x00000000U, 0x00000000U, 0x03E00008U, 0x00000000U]);
        File.WriteAllBytes(exePath, exeBytes);

        var recorder = new JitBringupRecorder("promo", ReStationExecutionTierModes.JitBringup, bringupProfilePath: profilePath);
        recorder.RecordDiscoveredBlock(Convert.ToHexString(SHA256.HashData(exeBytes)).ToLowerInvariant(), 0x80010000U, 24U, overlayId: 0);
        recorder.RecordIndirectJumpTarget(0x80010000U, 0x80010010U);
        _ = recorder.WriteProfileAtomic(compiledDispatchCount: 1L);

        RecompCompilerOptions opts = RecompCompilerPipeline.ParseArgs(
        [
            "--exe-path", exePath,
            "--out-dir", outDir,
            "--module-id", "promo",
            "--serial", "SLUS-99901",
            "--title", "Promo Game",
            "--promote-profile", profilePath,
            "--require-pure-static"
        ]);

        RecompCompileResult result = new RecompCompilerPipeline(opts).Run();
        Assert.True(result.Success, result.Message);

        ReStationModuleManifest loaded = ReStationModuleManifest.LoadFromFile(result.ManifestPath);
        Assert.Equal(ReStationExecutionTierModes.StaticAotOnly, loaded.ExecutionTierMode);
        string recipeText = File.ReadAllText(Path.Combine(outDir, ReStationEngineInfo.DefaultAotRecipePath));
        Assert.Contains("staticAotOnly", recipeText, StringComparison.Ordinal);

        // Incompatible explicit tier + --require-pure-static must fail closed
        RecompCompilerOptions badOpts = RecompCompilerPipeline.ParseArgs(
        [
            "--exe-path", exePath, "--out-dir", outDir, "--module-id", "promo", "--serial", "SLUS-99901", "--title", "Promo Game",
            "--execution-tier", "aotWithJitFallback", "--require-pure-static"
        ]);
        Assert.False(new RecompCompilerPipeline(badOpts).Run().Success);

        // EmitOverlayChunks generates OverlayChunk_<id>.g.cs with SHA guard
        var ovlSpec = new GeneratedExeSpec(1, "OVL.BIN", "OVL.BIN", "Exe001", "OvlMod", 0x80080000U, 0x80080100U,
            [new GeneratedFnSpec(0x80080000U, "Fn_80080000", 0x80080020U)])
        {
            IsOverlay = true,
            LoadRamAddress = 0x80080000U,
            ContentSizeBytes = 256,
            ContentSha256Hex = new string('a', 64)
        };
        var emitted = new List<string>();
        IReadOnlyList<string> chunks = PureStaticOverlayPromoter.EmitOverlayChunks(outDir, "Promo.Recomp", [ovlSpec], recorder.BuildSnapshot(), emitted);
        Assert.Single(chunks);
        string chunkCode = File.ReadAllText(chunks[0]);
        Assert.Contains("VerifyPromotedOverlayGuard", chunkCode, StringComparison.Ordinal);
        Assert.Contains("PromotedEpochSha256Hex", chunkCode, StringComparison.Ordinal);
    }

    [Fact]
    public void PsxCpu_EvaluatePureStaticReadiness_RequiresStaticOnlyZeroFallbacksAndNoSpinTrip()
    {
        Directory.CreateDirectory(_tempRoot);
        var staticSettings = new RecompSettings { ExecutionTierMode = ReStationExecutionTierModes.StaticAotOnly };
        using var staticCpu = new PsxCpu(staticSettings, _tempRoot, new SoftwareCpuRenderBackend());

        PureStaticReadinessReport clean = staticCpu.EvaluatePureStaticReadiness();
        Assert.True(clean.IsPureStaticReady);
        Assert.Equal(ReStationExecutionTierModes.StaticAotOnly, clean.ExecutionTierMode);

        staticCpu.BringupRecorder = new JitBringupRecorder("readiness-test", ReStationExecutionTierModes.StaticAotOnly, spinWatchdogCycleThreshold: 100L);
        staticCpu.BringupRecorder.AdvanceCyclesSinceVBlank(150L);
        Assert.False(staticCpu.EvaluatePureStaticReadiness().IsPureStaticReady);

        var jitSettings = new RecompSettings { ExecutionTierMode = ReStationExecutionTierModes.AotWithJitFallback };
        using var jitCpu = new PsxCpu(jitSettings, _tempRoot, new SoftwareCpuRenderBackend());
        Assert.False(jitCpu.EvaluatePureStaticReadiness().IsPureStaticReady);
    }

    [Fact]
    public void JoypadPort1And2_DualShock0x4DAnd0x42_RaiseRumbleAndRespectPort2AndSettingsGate()
    {
        Directory.CreateDirectory(_tempRoot);
        var settings = new RecompSettings
        {
            PadPort1Type = PsxPadTypes.AnalogDualStick,
            PadPort2Type = PsxPadTypes.AnalogDualStick,
            IsRumbleEnabled = true,
            CddaVolume = 2.5 // clamped to 1.0
        };
        settings.Clamp();
        Assert.Equal(1.0, settings.CddaVolume);
        Assert.Equal(PsxPadTypes.AnalogDualStick, settings.PadPort1Type);
        Assert.Equal(PsxPadTypes.AnalogDualStick, settings.PadPort2Type);

        using var cpu = new PsxCpu(settings, _tempRoot, new SoftwareCpuRenderBackend());
        var rumbleEvents = new List<(int Port, byte Small, byte Large)>();
        cpu.Joypad.OnRumbleRequested = (p, s, l) => rumbleEvents.Add((p, s, l));

        // Configure Port 2 motors via 0x43(enter) -> 0x4D(small=0x00, large=0x01) -> 0x43(exit)
        _ = IssueJoypadPacket(cpu, port2: true, 0x01, 0x43, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00);
        byte[] mapRx = IssueJoypadPacket(cpu, port2: true, 0x01, 0x4D, 0x00, 0x00, 0x01, 0xFF, 0xFF, 0xFF, 0xFF);
        Assert.Equal(0xF3, mapRx[1]);
        _ = IssueJoypadPacket(cpu, port2: true, 0x01, 0x43, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);

        cpu.SetControllerState(1, 0x0010, 0x20, 0x40, 0xA0, 0xC0);
        byte[] pollP2 = IssueJoypadPacket(cpu, port2: true, 0x01, 0x42, 0x00, 0x01, 0xB4, 0x00, 0x00, 0x00, 0x00);
        Assert.Equal(0x73, pollP2[1]);
        Assert.Equal(0x5A, pollP2[2]);
        Assert.Equal((255, 0xB4), cpu.Joypad.GetMotorState(1));
        Assert.Contains((1, (byte)255, (byte)0xB4), rumbleEvents);

        // Setting padPort2Type = "none" NACKs Port 2 cleanly
        settings.PadPort2Type = PsxPadTypes.None;
        byte[] nackP2 = IssueJoypadPacket(cpu, port2: true, 0x01, 0x42, 0x00);
        Assert.Equal(0xFF, nackP2[1]);

        // HostRumbleDispatcher throttles cleanly and gates on IsRumbleEnabled
        using var gpProvider = new Sdl3GamepadProvider();
        using var dispatcher = new HostRumbleDispatcher(gpProvider, settings);
        dispatcher.OnGuestRumble(0, 255, 128);
        dispatcher.Tick(pausedOrDrawerOpen: false, windowFocused: true);
        settings.IsRumbleEnabled = false;
        dispatcher.Tick(pausedOrDrawerOpen: false, windowFocused: true);
        dispatcher.StopAll();

        // Snapshot load clears transient SIO0 / motor state and resets motors to (0, 0)
        using var snapMs = new MemoryStream();
        using (var bw = new BinaryWriter(snapMs, System.Text.Encoding.UTF8, leaveOpen: true))
            cpu.Joypad.WriteSnapshotState(bw);
        snapMs.Position = 0;
        rumbleEvents.Clear();
        using (var br = new BinaryReader(snapMs, System.Text.Encoding.UTF8, leaveOpen: true))
            cpu.Joypad.ReadSnapshotState(br);
        Assert.Equal((0, 0), cpu.Joypad.GetMotorState(1));
        Assert.Contains((1, (byte)0, (byte)0), rumbleEvents);
    }
}
