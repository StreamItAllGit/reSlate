// @module: reStation.Tests.V040CliLauncherAndPurityTests
// @purpose: Verifies v0.4.0 T5 CLI/Launcher R08 parity, --demo-cart clean-room execution, and Release WinForms/Foundation.UI IL purity.
// @depends-on: Xunit, reEngine.Host.Contracts, reStation.Contracts, reStation.Core, reStation.Installer, reStation.Launcher, reStation.Player
// @exports: V040CliLauncherAndPurityTests

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Foundation.Core;
using Foundation.Retro;
using reEngine.Host.Contracts;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using reStation.Launcher;
using reStation.Player;
using Xunit;

namespace reStation.Tests;

public sealed class V040CliLauncherAndPurityTests
{
    private static readonly string[] ForbiddenReleaseAssemblyRefs =
    [
        "System.Windows.Forms",
        "Foundation.UI",
        "Foundation.Automation"
    ];

    private static string FindSrcRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "Dev", "src", "reStation.slnx");
            if (File.Exists(candidate)) return Path.GetDirectoryName(candidate)!;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dev\\src\\reStation.slnx.");
    }

    private static IReadOnlyList<string> ReadAssemblyReferences(string assemblyPath)
    {
        using var fs = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var pe = new PEReader(fs);
        MetadataReader md = pe.GetMetadataReader();
        var names = new List<string>(md.AssemblyReferences.Count);
        foreach (AssemblyReferenceHandle handle in md.AssemblyReferences)
        {
            AssemblyReference ar = md.GetAssemblyReference(handle);
            names.Add(md.GetString(ar.Name));
        }
        return names;
    }

    [Fact]
    public void CliOptions_ParsesR08ParityFlags_PositionalOpen_Overscan_Rumble_AndCddaVolume()
    {
        CliOptions parsed = CliOptions.Parse(
        [
            "game_disc.chd",
            "--demo-cart",
            "--fullscreen",
            "--overscan", "4,8,6,2",
            "--audio-driver", "null",
            "--backend", "vulkan",
            "--require-backend",
            "--no-rumble",
            "--cdda-volume", "0.45",
            "--pad1-type", "digital",
            "--pad2-type", "analogDualStick"
        ]);

        Assert.Equal("game_disc.chd", parsed.OpenPath);
        Assert.Equal("game_disc.chd", parsed.DiscPath);
        Assert.True(parsed.DemoCart);
        Assert.True(parsed.Fullscreen);
        Assert.Equal(new HostOverscanCrop(4, 8, 6, 2), parsed.OverscanCrop);
        Assert.Equal("null", parsed.AudioDriver);
        Assert.Equal(PsxRenderBackendIds.Vulkan, parsed.RequireBackendId);
        Assert.False(parsed.Rumble);
        Assert.Equal(0.45, parsed.CddaVolume);
        Assert.Equal(PsxPadTypes.Digital, parsed.PadPort1Type);
        Assert.Equal(PsxPadTypes.AnalogDualStick, parsed.PadPort2Type);

        var settings = new RecompSettings();
        parsed.ApplyOverrides(settings);
        Assert.True(settings.IsFullscreen);
        Assert.False(settings.IsRumbleEnabled);
        Assert.Equal(0.45, settings.CddaVolume);
        Assert.Equal(PsxPadTypes.Digital, settings.PadPort1Type);
        Assert.Equal(PsxPadTypes.AnalogDualStick, settings.PadPort2Type);
        Assert.Equal(new HostOverscanCrop(4, 8, 6, 2), settings.OverscanCropPx);

        CliOptions sym = CliOptions.Parse(["--open", "mod.recomp", "--window", "--rumble", "on", "--overscan", "12"]);
        Assert.Equal("mod.recomp", sym.ModulePath);
        Assert.False(sym.Fullscreen);
        Assert.True(sym.Rumble);
        Assert.Equal(new HostOverscanCrop(12, 12, 12, 12), sym.OverscanCrop);
    }

    [Fact]
    public void LauncherArgsHelper_HandlesNewPathAndSyncWaitFlags()
    {
        Assert.True(LauncherArgsHelper.RequiresSyncWait(["--frames", "10"]));
        Assert.True(LauncherArgsHelper.RequiresSyncWait(["--dump-screenshot", "shot.png"]));
        Assert.True(LauncherArgsHelper.RequiresSyncWait(["--dump-audio", "out.wav"]));

        string callerCwd = Path.Combine(Path.GetTempPath(), "launcher-cwd-v040");
        string[] resolved = LauncherArgsHelper.ResolveRelativePathArgs(
            ["--open", "disc.cue", "--rom", "sub\\game.bin", "--require-backend", "--frames", "2"],
            callerCwd);
        Assert.Equal(Path.Combine(callerCwd, "disc.cue"), resolved[1]);
        Assert.Equal(Path.Combine(callerCwd, "sub", "game.bin"), resolved[3]);
        Assert.Equal("--require-backend", resolved[4]);
        Assert.Equal("--frames", resolved[5]);
    }

    [Fact]
    public async Task DemoCartRunner_BuildsCleanRoomModuleAndRendersNonBlankFrame()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "reslate-democart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var (manifest, disc, module) = DemoCartRunner.Create();
            Assert.Equal("demo-cart", manifest.ModuleId);
            Assert.Equal("DEMO-0001", disc.SerialNumber);

            var backend = new SoftwareCpuRenderBackend();
            var settings = new RecompSettings { ResolutionScale = 1 };
            using var cpu = new PsxCpu(settings, tmp, backend);
            using var pacer = new HighResFramePacer(0);
            using var logger = new ReStationLogger(tmp, enabled: false);
            using var host = new ReStationHost(cpu, manifest, tmp, new RecompHostOptions(), pacer, logger);

            await module.InitializeAsync(host, CancellationToken.None);
            await host.StepModuleFrameAsync(module, CancellationToken.None);
            cpu.Gpu.PresentFrame();
            byte[] rgba = backend.CaptureRgba(out int w, out int h);
            Assert.True(w > 0 && h > 0);
            Assert.Contains(rgba, b => b != 0);
        }
        finally
        {
            TestTempCleanup.TryDeleteDirectory(tmp, nameof(V040CliLauncherAndPurityTests));
        }
    }

    [Fact]
    public void ReleaseProjectsAndBinaries_ContainZeroWinFormsOrAutomationReferences()
    {
        string srcRoot = FindSrcRoot();
        string installerCsproj = File.ReadAllText(Path.Combine(srcRoot, "reStation.Installer", "reStation.Installer.csproj"));
        string releaseSection = installerCsproj.Split(["<PropertyGroup Condition="], StringSplitOptions.None)[0];
        Assert.DoesNotContain("UseWindowsForms", releaseSection, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ApplicationHighDpiMode", releaseSection, StringComparison.OrdinalIgnoreCase);

        string releasePlayer = Path.Combine(srcRoot, "reStation.Player", "bin", "Release", "net8.0-windows", "reSlate.Player.dll");
        if (File.Exists(releasePlayer))
        {
            IReadOnlyList<string> refs = ReadAssemblyReferences(releasePlayer);
            foreach (string forbidden in ForbiddenReleaseAssemblyRefs)
                Assert.DoesNotContain(forbidden, refs, StringComparer.OrdinalIgnoreCase);
        }

        string releaseInstaller = Path.Combine(srcRoot, "reStation.Installer", "bin", "Release", "net8.0-windows", $"reSlate-Setup-v{ReStationEngineInfo.Version}-win-x64.dll");
        if (File.Exists(releaseInstaller))
        {
            IReadOnlyList<string> refs = ReadAssemblyReferences(releaseInstaller);
            foreach (string forbidden in ForbiddenReleaseAssemblyRefs)
                Assert.DoesNotContain(forbidden, refs, StringComparer.OrdinalIgnoreCase);
        }
    }
}
