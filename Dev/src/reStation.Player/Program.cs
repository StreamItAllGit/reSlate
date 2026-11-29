// @module: reStation.Player.Program
// @purpose: reSlate.Player entry point: AttachConsole, CLI parse, --require-backend/--doctor/--automation-port gates, AppEnvironment containment, and host launch.
// @depends-on: System.Globalization, System.Runtime.CompilerServices, System.Runtime.InteropServices, Foundation.Core, Foundation.Retro, reEngine.Core.Manifests, reStation.Contracts, reStation.Core, reStation.Core.Cpu, reStation.Core.DiscIngestion
// @exports: Program

using System.Runtime.InteropServices;
using Foundation.Core;
using Foundation.Retro;
using reEngine.Core.Manifests;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Aot;
using reStation.Core.Bringup;
using reStation.Core.Cpu;
using reStation.Core.DiscIngestion;
using reStation.Core.Enhancement;
using reStation.Core.Gpu;

namespace reStation.Player;

internal static partial class Program
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && !Console.IsOutputRedirected && !Console.IsErrorRedirected)
            _ = AttachConsole(AttachParentProcess);

        try
        {
            return RunMain(args);
        }
        finally
        {
            Console.Out.Flush();
            Console.Error.Flush();
        }
    }

    internal static int RunMain(string[] args)
    {
        CliOptions options;
        try
        {
            options = CliOptions.Parse(args);
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }

        if (options.ShowHelp) { Console.WriteLine(CliOptions.HelpText); return 0; }
        if (options.ShowVersion) { Console.WriteLine($"reSlate v{ReStationEngineInfo.Version}"); return 0; }

#if !DEBUG && !RESTATION_TEST_AUTOMATION
        if (options.AutomationPort.HasValue)
        {
            Console.Error.WriteLine("Automation loopback (--automation-port) is disabled in Release builds (ExitCode=2).");
            return 2;
        }
#endif

        if (options.RequireBackendId is not null && options.BackendId is not null &&
            !string.Equals(options.BackendId, options.RequireBackendId, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"Requested --backend '{options.BackendId}' conflicts with --require-backend '{options.RequireBackendId}' (ExitCode={CliOptions.DeferredBackendExitCode}).");
            return CliOptions.DeferredBackendExitCode;
        }

        AppEnvironment env;
        try { env = options.CreateEnvironment(); }
        catch (InvalidOperationException ex) { Console.Error.WriteLine(ex.Message); return 3; }

        SettingsMigrationResult settingsMigration = SettingsMigrationHelper.MigrateForConfigPathIfNeeded(env.ConfigFilePath);
        bool hadConfigFile = File.Exists(env.ConfigFilePath);
        RecompSettings settings = RecompSettings.Load(env.ConfigFilePath).Value;
        options.ApplyOverrides(settings);

        using var logger = new ReStationLogger(env.LogDirectory, settings.ShouldEnableRuntimeLogs);
        CrashBundleService.RegisterGlobalHandlers(env.LogDirectory, ReStationEngineInfo.AppId, ReStationEngineInfo.Version, logger.GetRecentLines);
        logger.Info("BOOT", $"reSlate v{ReStationEngineInfo.Version} mode={env.PresentationMode} tray={options.TrayOnly} dryRun={env.DryRun} wait={options.ShouldWait} backend={settings.BackendId} scale={settings.ResolutionScale}x");
        if (settingsMigration.Migrated)
            logger.Info("CONFIG", $"Migrated legacy settings '{settingsMigration.LegacyPath}' -> '{settingsMigration.CanonicalPath}'.");

        try
        {
            if (options.RunDoctor)
                return RunDoctor(options, env, settings, logger);
            return RunApplication(options, env, settings, hadConfigFile, logger);
        }
        catch (InvalidOperationException ex) when (IsContainmentViolation(ex.Message))
        {
            logger.Error("CONTAINMENT", ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 3;
        }
        catch (Exception ex)
        {
            logger.Error("FATAL", $"{ex.GetType().Name}: {ex.Message}");
            CrashBundleService.TryWriteCrashBundle(env.LogDirectory, ReStationEngineInfo.AppId, ReStationEngineInfo.Version, ex, logger.GetRecentLines());
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int RunApplication(
        CliOptions options, AppEnvironment env, RecompSettings settings, bool hadConfigFile, ReStationLogger logger)
    {
        ReStationModuleManifest? manifest = null;
        string? moduleDir = null;
        if (!string.IsNullOrWhiteSpace(options.ModulePath))
        {
            string fullModule = Path.GetFullPath(options.ModulePath);
            manifest = ReStationModuleManifest.LoadFromFile(fullModule);
            moduleDir = RecompPackageReader.ResolveModuleRootDirectory(fullModule);
            logger.Info("MODULE", $"Loaded manifest '{manifest.ModuleId}' ({manifest.DisplayName}) serial={manifest.SerialNumber}.");
            ApplyFirstLaunchTimingDefaults(settings, options, manifest, hadConfigFile);
        }

        if (options.VerifyOnly)
            return RunVerify(options, env, settings, manifest, moduleDir, logger);

        bool isTray = env.PresentationMode == UiPresentationMode.TrayOrBackground || options.TrayOnly;
        DiscManifest? discManifest = DiscManifest.TryLoad(env.DataDirectory);
        string? pendingUiIngestMedia = null;
        if (isTray || manifest is null)
        {
            int mediaExit = TryResolveAndIngestMedia(options, env, settings, manifest, moduleDir, logger, ref discManifest);
            if (mediaExit != 0) return mediaExit;
        }
        else
        {
            string? candidateMedia = ResolveMediaCandidate(options, manifest, moduleDir, discManifest);
            if (!string.IsNullOrWhiteSpace(candidateMedia))
            {
                string fullMedia = Path.GetFullPath(candidateMedia);
                if (!File.Exists(fullMedia))
                {
                    string missingMsg = $"Media file not found: '{candidateMedia}'.";
                    logger.Error("DISC", missingMsg);
                    Console.Error.WriteLine(missingMsg);
                    return 4;
                }
                pendingUiIngestMedia = fullMedia;
            }
        }

        bool hdPacksEnabled = options.HdPacks ?? settings.IsHdTexturePackEnabled;
        if (hdPacksEnabled) settings.IsHdTexturePackEnabled = true;
        HdTexturePackStore hdPackStore = HdTexturePackStore.FromDataDirectory(env.DataDirectory, isEnabled: hdPacksEnabled);

        string winTitle = $"reSlate v{ReStationEngineInfo.Version} \u2014 F1 Settings | F3 HUD";
        string? requestedBackend = options.BackendId ?? options.RequireBackendId;
        using HostVideoSurface video = isTray
            ? HostVideoSurface.CreateOffscreen(settings, logger, "tray-or-background")
            : HostVideoSurface.Create(winTitle, settings, foreground: true, logger, backendOverride: requestedBackend);

        if (options.RequireBackendId is not null &&
            !string.Equals(video.Backend.BackendId, options.RequireBackendId, StringComparison.OrdinalIgnoreCase))
        {
            string reqErr = $"Required render backend '{options.RequireBackendId}' could not initialize; active fallback is '{video.Backend.BackendId}' ({video.FallbackReason ?? "unavailable"}).";
            logger.Error("VIDEO", reqErr);
            Console.Error.WriteLine(reqErr);
            return CliOptions.DeferredBackendExitCode;
        }

        var bridge = new HostContractBridge();
#if DEBUG || RESTATION_TEST_AUTOMATION
        using DebugAutomationHook? automation = options.AutomationPort is { } autoPort
            ? StartDebugAutomationHook(bridge, autoPort, options.AutomationToken, logger)
            : null;
#endif

        if (pendingUiIngestMedia is not null && manifest is not null)
        {
            int ingestExit = IngestMediaWithUiPump(
                pendingUiIngestMedia, video, env, settings, manifest, logger,
                out DiscManifest? ingestedDisc, out bool ingestCancelled, bridge
#if DEBUG || RESTATION_TEST_AUTOMATION
                , automation
#endif
                );
            if (ingestCancelled) return 0;
            if (ingestExit != 0) return ingestExit;
            if (ingestedDisc is not null) discManifest = ingestedDisc;
        }

        bool needsGate = !isTray && !options.DemoCart && (manifest is null || discManifest is null);
        if (needsGate && !RunFirstRunMediaGate(video, env, settings, logger, ref manifest, ref moduleDir, ref discManifest, options, bridge
#if DEBUG || RESTATION_TEST_AUTOMATION
                , automation
#endif
                ))
            return 0;

        if (isTray && !options.DemoCart && manifest is not null && discManifest is null)
        {
            logger.Warn("BOOT", "Tray/background session started without a verified disc image or data\\rom preload; exiting cleanly.");
            PsxTelemetrySnapshot idleSnap = PsxTelemetrySnapshot.Empty with { FrameNumber = 1, ResolutionScale = settings.ResolutionScale, BackendId = video.Backend.BackendId };
            logger.TryHeartbeat(1, 1, idleSnap.ToHeartbeatMetrics(), force: true);
            return 0;
        }

        IRecompGameModule? demoModule = null;
        if (options.DemoCart && manifest is null)
        {
            (manifest, discManifest, demoModule) = DemoCartRunner.Create();
            logger.Info("BOOT", "Loaded built-in clean-room --demo-cart synthetic bringup cart.");
        }

        ReStationModuleManifest effectiveManifest = manifest ?? new ReStationModuleManifest
        {
            ModuleId = "reslate-idle", Title = "reSlate", DisplayName = "reSlate"
        };
        var cpu = new PsxCpu(settings, env.DataDirectory, video.Backend, logger, options.SaveDir);
        if (hdPackStore.IsEnabled)
        {
            cpu.Gpu.AttachHdTexturePack(hdPackStore);
            logger.Info("VIDEO", $"HD texture packs active (entries={hdPackStore.IndexedCount}).");
        }
        if (discManifest is not null) cpu.AttachDisc(discManifest);

        bool isOffscreen = !video.HasWindow;
        double initialFps = ComputeTargetFps(settings, isOffscreen);
        int hostTargetFps = ResolveHostTargetFps(settings);
        bool unlockHostFps = settings.FrameRateMode == FrameRateMode.Enhanced && settings.TargetFps <= 0;
        using var pacer = new HighResFramePacer(initialFps);
        var hostOptions = new RecompHostOptions
        {
            TargetFps = hostTargetFps,
            UnlockFps = unlockHostFps,
            ScaleFactor = settings.ResolutionScale,
            EnableHudOverlay = settings.IsFpsOverlayEnabled
        };
        using var host = new ReStationHost(cpu, effectiveManifest, env.DataDirectory, hostOptions, pacer, logger)
        {
            CdSectorsPerSecProvider = () => cpu.CdSectorsPerSec,
            PresentationTracker = new PresentationFpsTracker()
        };

        IRecompGameModule? gameModule = demoModule;
        ModuleAssemblyLoader? moduleAlc = null;
        if (gameModule is not null)
        {
            gameModule.InitializeAsync(host, CancellationToken.None).GetAwaiter().GetResult();
        }
        else if (manifest is not null && moduleDir is not null && !string.IsNullOrWhiteSpace(manifest.EntryAssembly))
        {
            LocalAotLoadOptions aotOptions = BuildLocalAotLoadOptions(options, env, settings);
            gameModule = LoadGameModuleWithUiPump(manifest, moduleDir, aotOptions, video, isOffscreen, out moduleAlc, out bool quitDuringLoad);
            if (quitDuringLoad)
            {
                GC.KeepAlive(moduleAlc);
                return 0;
            }
            if (!string.IsNullOrWhiteSpace(moduleAlc?.AotFallbackWarning))
                logger.Warn("AOT", moduleAlc.AotFallbackWarning);
            cpu.WidescreenProvider = gameModule as IRecompWidescreenProvider;
            host.QuickSaveProvider = gameModule as IRecompQuickSaveProvider;
            host.SkipCutsceneHook = gameModule as ISkipCutsceneHook ?? cpu.FramePatch as ISkipCutsceneHook;
            logger.Info("MODULE", $"Loaded '{manifest.ModuleId}' tier={moduleAlc!.ResolvedExecutionTierMode} localAot={moduleAlc.LoadedFromLocalAotCache} cacheHit={moduleAlc.AotCacheHit} zeroRwx={moduleAlc.ForceZeroRwx} bringup={moduleAlc.JitBringupEnabled}.");
            gameModule.InitializeAsync(host, CancellationToken.None).GetAwaiter().GetResult();
        }

        string resolvedTier = moduleAlc?.ResolvedExecutionTierMode ?? settings.ExecutionTierMode;
        settings.ExecutionTierMode = resolvedTier;
        cpu.Tier3Coordinator.ExecutionTierMode = resolvedTier;
        if (options.JitBringup)
        {
            string bringupPath = !string.IsNullOrWhiteSpace(options.ProfilePath)
                ? Path.GetFullPath(options.ProfilePath)
                : AotCacheLayoutHelper.ResolveBringupProfilePath(
                    env.DataDirectory,
                    effectiveManifest.ModuleId,
                    moduleAlc?.CacheVersionSegment ?? effectiveManifest.Version);
            cpu.BringupRecorder = new JitBringupRecorder(
                effectiveManifest.ModuleId,
                moduleAlc?.ResolvedExecutionTierMode ?? ReStationExecutionTierModes.JitBringup,
                bringupProfilePath: bringupPath);
        }

        int loopExit = RunHostLoop(video, host, cpu, gameModule, manifest, discManifest, options, env, settings, pacer, logger, resolvedTier, bridge
#if DEBUG || RESTATION_TEST_AUTOMATION
            , automation
#endif
            );
        GC.KeepAlive(moduleAlc);
        return loopExit;
    }

#if DEBUG || RESTATION_TEST_AUTOMATION
    private static DebugAutomationHook StartDebugAutomationHook(
        HostContractBridge bridge, int port, string? token, ReStationLogger logger)
    {
        var hook = new DebugAutomationHook(bridge, port, token);
        hook.Start();
        logger.Info("AUTOMATION", $"Loopback server listening on 127.0.0.1:{hook.ListeningPort}");
        return hook;
    }
#endif

    internal static void ApplyFirstLaunchTimingDefaults(
        RecompSettings settings, CliOptions options, ReStationModuleManifest? manifest, bool hadConfigFile)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);
        if (!hadConfigFile && options.FpsMode is null && manifest?.DefaultFramerateMode == RecompTimingMode.LockedCap)
            settings.FrameRateMode = FrameRateMode.Original;
    }

    private static LocalAotLoadOptions BuildLocalAotLoadOptions(
        CliOptions options, AppEnvironment env, RecompSettings settings)
    {
        string? preloadDir = null;
        if (!string.IsNullOrWhiteSpace(options.PreloadMediaPath))
        {
            string fullPreload = Path.GetFullPath(options.PreloadMediaPath);
            preloadDir = Directory.Exists(fullPreload) ? fullPreload : Path.GetDirectoryName(fullPreload);
        }
        string? tierOverride = options.JitBringup
            ? ReStationExecutionTierModes.JitBringup
            : !string.Equals(settings.ExecutionTierMode, ReStationExecutionTierModes.Default, StringComparison.OrdinalIgnoreCase)
                ? settings.ExecutionTierMode
                : null;
        string? profilePath = string.IsNullOrWhiteSpace(options.ProfilePath)
            ? null
            : Path.GetFullPath(options.ProfilePath);
        return new LocalAotLoadOptions(
            DataDir: env.DataDirectory,
            PreloadRomDir: preloadDir,
            JitBringup: options.JitBringup,
            ForceZeroRwx: options.ForceZeroRwx,
            ExecutionTierModeOverride: tierOverride,
            BringupProfilePath: profilePath);
    }

    internal static string? ResolveMediaCandidate(CliOptions options, ReStationModuleManifest? manifest, string? moduleDir, DiscManifest? existingDisc)
    {
        if (!string.IsNullOrWhiteSpace(options.DiscPath)) return options.DiscPath;
        if (!string.IsNullOrWhiteSpace(options.PreloadMediaPath)) return options.PreloadMediaPath;
        if (existingDisc is null && manifest is not null && !string.IsNullOrWhiteSpace(moduleDir))
            return PreloadRomDetector.Detect(moduleDir, manifest).PrimaryMediaPath;
        return null;
    }

    private static bool IsContainmentViolation(string? message) =>
        !string.IsNullOrWhiteSpace(message) &&
        (message.Contains("Containment Violation", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("Path traversal blocked", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("cannot be a reparse point", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("must be relative to", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("forbidden '..' traversal", StringComparison.OrdinalIgnoreCase));

    private static int TryResolveAndIngestMedia(CliOptions options, AppEnvironment env, RecompSettings settings,
        ReStationModuleManifest? manifest, string? moduleDir, ReStationLogger logger, ref DiscManifest? discManifest)
    {
        string? candidateMedia = ResolveMediaCandidate(options, manifest, moduleDir, discManifest);
        if (string.IsNullOrWhiteSpace(candidateMedia)) return 0;

        string fullMedia = Path.GetFullPath(candidateMedia);
        if (!File.Exists(fullMedia))
        {
            string missingMsg = $"Media file not found: '{candidateMedia}'.";
            logger.Error("DISC", missingMsg);
            Console.Error.WriteLine(missingMsg);
            return 4;
        }

        if (manifest is null)
        {
            var opts = new MediaExtractionOptions(AppContext.BaseDirectory, CopyDirectMediaToDestination: false, ComputeSha256: false);
            MediaExtractionResult verify = MediaContainerExtractor.ExtractOrVerifyAsync(fullMedia, env.DataDirectory, opts).GetAwaiter().GetResult();
            if (!verify.Success)
            {
                bool containment = IsContainmentViolation(verify.DiagnosticMessage);
                logger.Error(containment ? "CONTAINMENT" : "DISC", verify.DiagnosticMessage);
                Console.Error.WriteLine(verify.DiagnosticMessage);
                return containment ? 3 : 4;
            }
            logger.Info("DISC", $"Validated CLI media '{Path.GetFileName(fullMedia)}' (module deferred).");
            return 0;
        }

        DiscIngestResult ingest = DiscVerifierAndExtractor
            .IngestAsync(fullMedia, env.DataDirectory, manifest, logger, AppContext.BaseDirectory)
            .GetAwaiter().GetResult();
        if (!ingest.Success)
        {
            bool containment = IsContainmentViolation(ingest.Message);
            logger.Error(containment ? "CONTAINMENT" : "DISC", ingest.Message);
            Console.Error.WriteLine(ingest.Message);
            return containment ? 3 : 4;
        }

        discManifest = ingest.Manifest;
        settings.LastDiscPath = Path.GetFileName(fullMedia);
        settings.Save(env.ConfigFilePath);
        return 0;
    }

    private static int RunVerify(CliOptions options, AppEnvironment env, RecompSettings settings,
        ReStationModuleManifest? manifest, string? moduleDir, ReStationLogger logger)
    {
        DiscManifest? disc = DiscManifest.TryLoad(env.DataDirectory);
        string? candidate = ResolveMediaCandidate(options, manifest, moduleDir, disc);
        bool cliMediaExists = !string.IsNullOrWhiteSpace(candidate) && File.Exists(Path.GetFullPath(candidate));
        bool ok = disc is not null || cliMediaExists;
        string msg = disc is not null
            ? $"Verified: {disc.SerialNumber} ({disc.Files.Count} files)"
            : cliMediaExists
                ? $"Preload ready: {Path.GetFileName(candidate!)}"
                : "Not verified: missing verified disc gamedata, --preload-media, and data\\rom preload.";
        Console.WriteLine(msg);
        logger.Info("VERIFY", msg);
        PsxTelemetrySnapshot verifySnap = PsxTelemetrySnapshot.Empty with
        {
            FrameNumber = 1, ResolutionScale = settings.ResolutionScale, BackendId = settings.BackendId
        };
        logger.TryHeartbeat(1, 1, verifySnap.ToHeartbeatMetrics(), force: true);
        return ok ? 0 : 1;
    }

    private static double ComputeTargetFps(RecompSettings settings, bool isOffscreen)
    {
        _ = settings;
        return isOffscreen ? 0.0 : 60.0;
    }
}
