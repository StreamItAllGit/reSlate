# reSlate — Interfaces, Public Contracts & Schemas

- **Version:** `v0.4.0` *(GitHub Public-Ready Beta · `appId: "reslate"` · `engineId: "reSlate"` · `SupportedEngineTracks: ["0.4.x", "0.3.x", "0.2.x", "0.1.x"]`)*
- **Pinned Upstream Dependencies:** `Foundation v0.6.0` (`Foundation.Core`, `Foundation.Retro`, `Foundation.Installer`, `Foundation.Launcher`, plus Debug/`RESTATION_TEST_AUTOMATION`-only `Foundation.Automation` & `Foundation.UI`) & `reEngine v0.7.0` (`reEngine.Core`, `reEngine.Host`)

---

## 1. Fast-Path Lookup & Routing Table

| Domain / Task | Assembly | Key Public Types & Contracts |
| :--- | :--- | :--- |
| **`SlateOne` `.decomp` Provider (`D0`–`D5`)** | `reStation.Contracts`, `reSlate.Decomp` | `IReStationDecompProvider`, `PsxDecompPlatformProvider`, `AotRecipeSpec`, `PsxGteSlaExtension`, `PsxParityAndByteMatchVerifier`, `PsxD4CraftsmanshipValidator` |
| **Local AOT, Pure-Static Promoter & Collectibles** | `reStation.Core`, `reSlate.Player`, `reSlate.Compiler` | `PureStaticOverlayPromoter`, `PlayerLocalAotCompiler`, `PlayerMediaResolver`, `IRecompCompiledEntryLookup`, `ModuleAssemblyLoader`, `AotRecipeEmitter`, `DiscOverlaySliceResolver`, `ModuleManifestEmitter` |
| **Live Tier 3 Native JIT / IR & Readiness** | `reStation.Core` | `MipsIrLowerer`, `IrBasicBlock`, `RamPageEpochTable`, `RyuJitBlockBackend`, `ThreadedIrBackend`, `Tier3ExecutionCoordinator`, `JitBringupRecorder` (`IsPureStaticReady`), `PureStaticReadinessReport` |
| **CPU, GPU, Analog/Rumble, CD-DA, Multi-Disc & SPU** | `reStation.Contracts`, `reStation.Core` | `IReStationCpu`, `IReStationCpuEx`, `IOverlayRecompModule`, `ITextScopedOverlayRecompModule`, `IPsxRenderBackend`, `PsxJoypadPort` (`OnRumbleRequested`), `PsxPadTypes`, `DiscTrackEntry`, `CueTrackTableParser`, `MultiDiscVolumeManifest`, `MultiDiscVolumeManager`, `PsxCdRom` (`SwitchDisc`, `TryAutoSwitchDiscForFile`), `PsxSpu` (`SubmitCddaSector`), `MemCardMcrStore`, `QuickSaveTrailer` |
| **Multi-Bind Input, Host Bridge & CLI** | `reStation.Contracts`, `reStation.Core`, `reSlate.Player` | `GamepadBindingCode`, `KeyBindingsConfig`, `GameActionDescriptor`, `SettingsMigrationHelper`, `CliOptions`, `HostRumbleDispatcher`, `DemoCartRunner`, `PresentationFpsTracker`, `HostContractBridge`, `DebugAutomationHook` & `DebugAutomationDiagnostics` (`#if DEBUG \|\| RESTATION_TEST_AUTOMATION`) |
| **Pure Win32 Installer, Launcher & Sandbox E2E** | `reStation.Installer`, `reStation.Launcher`, `Dev\scripts\` | `ReStationInstallerTheme`, `ReStationInstallerBootstrap`, `ReStationInstallPathResolver`, `ReStationLegacyMigrationHelper`, `WizardAutomationSurfaceTarget` & `InstallerAutomationHook` (`#if DEBUG \|\| RESTATION_TEST_AUTOMATION`), `LauncherArgsHelper`, `build_release.ps1`, `package_helpers.ps1` (`Assert-InstallerPurity`), `run_stage2_sandbox_e2e.ps1` |

---

## 2. Public SDK / Library APIs

### 2.1 `reStation.Contracts` (`net8.0`)

#### Clean-Room `.decomp` & AOT Contracts (`IReStationDecompProvider.cs`)
- `ReStationExecutionTierModes`: `StaticAotOnly = "staticAotOnly"`, `AotWithJitFallback = "aotWithJitFallback"`, `AotWithThreadedIr = "aotWithThreadedIr"`, `JitBringup = "jitBringup"`, `InterpreterOracle = "interpreterOracle"`, `Default = AotWithJitFallback`, `TryNormalize`, `Normalize`, `IsValid`, `ToFoundationTierMode`, `FromFoundationTierMode`.
- `IReStationDecompProvider : IDecompPlatformProvider`: `EngineId` (`"reSlate"`), `SleighLanguageId` (`"MIPS:LE:32:R3000A_GTE"`), `BuildAotRecipeAsync(DecompRunOptions, CancellationToken)`, `ValidateCleanRoomPackage(string)`.
- `AotRecipeSpec` & `AotRecipeExecutableSpec`: `SchemaVersion`, `PlatformId` (`"ps1"`), `ModuleId`, `DiscSerial`, `ExecutionTierMode`, `SleighSpecId`, `TargetArchitecture` (`"R3000A"`), `LittleEndian`, `PrimaryBootExecutable`, `Executables`, `EntryAddresses`, `CleanRoomArtifacts`, `GeneratedCacheAssemblyName`, `ContainerOffsetBytes`, per-EXE `EntryAddresses`, `Validate(string)`.

#### Manifest, CPU, Host & GPU Contracts
- `ReStationEngineInfo` (`IReStationModuleManifest.cs`): `AppId = "reslate"`, `EngineId = "reSlate"`, `Version = "0.4.0"`, `CompatibleEngineTrack = "0.4.x"`, `PlatformId = "ps1"`, `DefaultPreloadRomDir = "data/rom"`, `DefaultAotRecipePath = "aot-recipe.json"`, `SupportedEngineTracks = ["0.4.x", "0.3.x", "0.2.x", "0.1.x"]`.
- `IReStationModuleManifest : IRecompModuleManifest` (`ReStationModuleManifest`): `SerialNumber`, `EntryAssembly`, `DefaultBootExecutable`, `ModuleTypeName`, `EngineVersion`, `CompatibleEngineTrack`, `DefaultFramerateMode`, `PreloadRomDir`, `SupportedEngineTracks`, `ExecutionTierMode`, `AotRecipe`, `AotRecipeSpec`, `LoadFromFile`, `SaveToFile`, `Validate` (bidirectional `EngineAliasCatalog.AreEquivalent` accepting `"reSlate"` and `"reStation"`).
- `IRecompModule` / `IOverlayRecompModule` / `ITextScopedOverlayRecompModule`: `ExeId`, `ExeName`, `TextStart`, `TextEnd`, `TryExecuteFunction(IReStationCpu, uint pc)`, `LoadRamAddress`, `ContentSizeBytes`, `ContentSha256Hex`, optional `VerifiedTextStart`, `VerifiedTextSizeBytes`, `TextSha256Hex`.
- `IReStationCpu` / `IReStationCpuEx`: Register/bus/GTE/MDEC accessors plus `UnwindTargetPc`, `SkipPolygonRasterization`, `BeginSubTickFrame()`, `HasCompiledEntry(uint)`, `RunSlice(uint, uint, bool)`, `TryAdvanceToNextVBlank()`, `TryWaitForVBlankCounter(uint, int, uint, int)`.
- `IReStationHost` / `IReStationHostEx` / `ISkipCutsceneHook` / `IRecompQuickSaveProvider`: `GameDataDirectory`, `SaveDirectory`, `RegisterModule`, `SetFramePatch`, `LoadExecutable`, `RunFrame`, `GetTelemetry()`, `IsOffscreen`, `HasPendingCapture`, `TargetFps`, `IsEnhancedFrameRateEnabled`, `IsModernMouseLookActive`, `WaitUntilTimestamp(long)`, `PresentSubTickFrame()`, `IsFastForwardEnabled`, `FastForwardMultiplier` (`2.0..4.0`), `RequestCutsceneSkip()`, `TrySkipCutscene`, `CaptureQuickSaveChunks`, `OnQuickSaveLoaded`.
- `IPsxRenderBackend` & `IPsxGpuBackendHooks`: Live 4-backend `PsxRenderBackendIds` (`"opengl"`, `"vulkan"`, `"parallelCpu"`, `"software"`), `Initialize`, `Resize`, `UploadVramRect`, `CopyVramRect`, `FillDisplayRect`, `SubmitPrimitive`, `EndFrameAndPresent`, `CaptureRgba`, `SetMaskBits`, `AttachHdTexturePack`, `ReblitPresentedDisplay`.
- `IRecompWidescreenProvider`, `IGameFramePatch`, `ISubTickFrameHook`, `PsxTelemetrySnapshot`: `IsActiveTrueWidescreenSupported`, `ToHeartbeatMetrics`, `ToHeartbeatLine`, `ToHudLine`, `ToFrameStats`.

#### Multi-Bind & `Schema B` Input Contracts
- `GamepadBindingCode`: `None = 0`, `MinCode = 2001`, `MaxCode = 2032` (`South = 2001` .. `Paddle4 = 2023`, `DPadUp..Right = 2012..2015`, `LT = 2016`, `RT = 2017`, `Touchpad = 2020`).
- `KeyBindingsConfig`, `GameActionDescriptor`, `IModuleInputProfileProvider`, `INativeGameActionHook`, `NativeInputModeIds`, `NativeGameActionContext`: 3-tier KBM + gamepad/`LT`/`RT` slots (`MaxBindingsPerDevice = 3`), `ControlOptions` (`metadataJson`), `ControllerDpadMode`, `IsometricMoveMode`, `GamepadButtonsMask`, `KbmMoveMask`, `ControllerDpadClaimedByNonMoveMask`.

---

### 2.2 `reSlate.Decomp` (`MPL-2.0` Clean-Room Provider)
- `PsxDecompPlatformProvider : IReStationDecompProvider`: `RunDecompAsync`, `BuildAotRecipeAsync`, `ValidateCleanRoomOutput`, `ValidateCleanRoomPackage`.
- `PsxD4CraftsmanshipValidator`: Validates `D4_CleanSource` (`D4_FunctionalRewrite` read-alias), scans 6 decompiler-tell families, rejects `_01.._NN.c` fragments and `-Wno-everything` flags, verifies `-Wall -Wextra -Wno-unused-parameter` (`0` warnings), and validates `camelCase` `d4b_lockstep_report.json`.
- `PsxCleanExeAndOverlayLoader`, `PsxGteSlaExtension`, `PsxParityAndByteMatchVerifier`, `PsxAssetExtractors`, `PsxExportAndAssetPipeline`.

---

### 2.3 `reStation.Core`, `reSlate.Compiler`, `reSlate.Player` & Installer APIs (`v0.4.0`)
- **Pure-Static Promotion & Readiness (`PureStaticOverlayPromoter`, `PsxCpu.Readiness`):** `PureStaticOverlayPromoter.LoadProfile`, `TryPrepareOptions`, `MergeSeedsForExe`, `EmitOverlayChunks` (`OverlayChunk_<id>.g.cs` with `VerifyPromotedOverlayGuard` / `TryExecutePromotedStatic`), `ComputePromotionEpochDigest`; `PsxCpu.EvaluatePureStaticReadiness()` returning `PureStaticReadinessReport(IsPureStaticReady, ExecutionTierMode, CompiledDispatchCount, JitDispatchCount, ThreadedIrDispatchCount, InterpreterFallbackCount, IsSpinWatchdogTripped, Summary)`.
- **Port 1+2 Analog & Rumble (`PsxPadTypes`, `PsxJoypadPort.Protocol`, `HostRumbleDispatcher`):** `PsxPadTypes` (`"none"`, `"digital"`, `"analogDualStick"`); `PsxJoypadPort.OnRumbleRequested` (`Action<int, byte, byte>?`) driven by `0x42–0x4D` / `0x73` dual-port state machines; `HostRumbleDispatcher` (`OnGuestRumble`, `Tick`, `StopAll`) routing 100ms-throttled `HostRumbleRequest` pulses to `reEngine.Host.Input.Sdl3GamepadProvider.TryRumble`.
- **Multi-Track CD-DA & SPU Mixer (`CueTrackTableParser`, `DiscManifest`, `PsxCdRom.Cdda`, `PsxSpu.Mixer`):** `DiscTrackEntry` (`TrackNumber`, `Kind`, `StartLba`, `SectorCount`, `PregapSectors`, `SourceFile`, `FileByteOffset`); `CueTrackTableParser.PopulateTracks` / `ParseCueFile`; `PsxCdRom` (`IsCddaPlaying`, `CddaSectorsPlayed`, `CurrentTrackNumber`, `CdlPlay`, `CdlPause`, `CdlGetTN`, `CdlGetTD`, track-relative `CdlGetlocP`); `PsxSpu` (`SubmitCddaSector`, `ResetCddaState`, `PendingCddaFrames`, `CddaFramesQueued`, `CddaDrops`, `ResampleOrTrimFastForwardAudio`).
- **Unified Multi-Disc Virtual Volume & `--save-dir` (`MultiDiscVolumeManifest`, `MultiDiscVolumeManager`, `QuickSaveTrailer`, `MemCardMcrStore`):** `MultiDiscVolumeManager.ParseM3uPlaylist`, `IngestVolumeAsync`, `TryResolveDiscManifest`; `PsxCdRom.SwitchDisc(int)` / `TryAutoSwitchDiscForFile(string)`; `QuickSaveTrailer.ChunkDisc` (`"DISC"`, `CaptureDiscChunk`, `RestoreDiscChunk`); `MemCardMcrStore.ResolveSaveBaseDir(dataDir, saveDir)` + `PsxCpu.SaveDirectory` + `QuickSaveManager` contained `saveDirOverride`; `UiOverlayPresenter.FormatDiscInfo`.
- **Tier 3 IR/JIT, `.mcr` Repair & Settings (`Tier3ExecutionCoordinator`, `MemCardMcrStore.Repair`, `SettingsMigrationHelper`):** `BringupProfileDocument.IsPureStaticReady`, `GetSlotBlockSummary` / `ReclaimOrphanedNamelessBlocks`, `SettingsMigrationHelper.MigrateForConfigPathIfNeeded`.
- **Pure Win32 Installer & Debug Automation (`Program.cs`, `WizardAutomationSurfaceTarget`, `DebugAutomationHook`):** `InstallerWizardForm.RunDialog()` in `Release` (`0` WinForms/`Foundation.UI`/`Foundation.Automation` PE refs; `ExitCode = 2` on `--automation-port`); `#if DEBUG || RESTATION_TEST_AUTOMATION` `WizardAutomationSurfaceTarget` (`SPACE`/`ESC`/`ENTER` + pointer hit-testing) and `DebugAutomationHook` / `DebugAutomationDiagnostics`.

---

## 3. CLI Flags Summary
- **Player / Launcher (`reSlate.exe` / `reSlate.Player.exe`):** `<path>`, `--open <path>`, `--module <path>`, `--disc <path>`, `--rom <path>`, `--preload-media <path>`, `--demo-cart`, `--backend opengl|vulkan|parallelCpu|software`, `--require-backend [<id>]` (`ExitCode = 6`), `--scale <1|2|4|8>`, `--aspect-mode <nativePar|fourByThree|squareInteger|nativeFit|horPlus16By9>`, `--overscan <px|t,b,l,r>`, `--fullscreen`, `--window`, `--hd-packs [on|off]`, `--fast-forward [on|off]`, `--fps-mode original|enhanced`, `--target-fps <n|unlocked>`, `--vsync [on|off]`, `--no-vsync`, `--audio-driver <auto|sdl3|null>`, `--rumble [on|off]`, `--no-rumble`, `--cdda-volume <0..1>`, `--pad1-type <none|digital|analogDualStick>`, `--pad2-type <none|digital|analogDualStick>`, `--frames <n>`, `--dump-screenshot <png>`, `--dump-audio <wav>`, `--data-dir <dir>`, `--config <path>`, `--log-dir <dir>`, `--save-dir <dir>`, `--fixture <path>`, `--port <n>`, `--automation-port <n>` / `--automation-token <tok>` (`Debug`/`RESTATION_TEST_AUTOMATION` only; `ExitCode = 2` in `Release`), `--tray-only`, `--dry-run`, `--verify`, `--open-settings`, `--enable-logs`, `--show-fps`, `--jit-bringup`, `--force-zero-rwx`, `--execution-tier <mode>`, `--profile <json>`, `--reengine-dir <dir>`, `--suite-dir <dir>`, `--doctor`, `--wait`, `--version`, `--help`.
- **Compiler (`reSlate.Compiler.exe`):** `--disc`, `--gamedata-dir`, `--exe-path`, `--decomp-dir`, `--functions-json`, `--out-dir`, `--module-id`, `--serial`, `--title`, `--version`, `--aot-recipe`, `--promote-profile <json>`, `--require-pure-static [on|off]`, `--execution-tier`, `--emit-clean-room`, `--out-package`, `--compile-dll`, `--compile-generated-dll`, `--data-dir`, `--thin-shell`, `--help`.
- **Installer (`reSlate-Setup-v<Ver>-win-x64.exe`):** `--profile Lightweight|Full`, `--reengine-dir`, `--suite-dir`, `--install-dir`/`--target-dir`, `--payload`, `--data-dir`, `--config`, `--log-dir`, `--automation-port`/`--automation-token` (`ExitCode = 2` in `Release`), `--migrate-legacy`, `--confirm-legacy-cleanup`, `--uninstall`, `--purge-data`, `--silent`/`--quiet`, `--dry-run`, `--verify`, `--tray-only`, `--no-launch`, `--help`.
- **Release & E2E Scripts (`Dev\scripts\`):** `build_release.ps1` (`-Version`, `-CertThumbprint`, `-AuditScriptPath`, `-SkipSourceArchive`, `-SkipTests`); `run_stage2_sandbox_e2e.ps1` (`-Version`, `-InstallerPath`, `-TestAutomationExe`, `-ReleaseExe`, `-SandboxRoot`, `-EvidenceDir`, `-RequireAllFourDrives`, `-SkipInstallerSandbox`, `-SkipUiAutomation`, `-SkipReleaseGate`, `-DryRun`, `-TimeoutSeconds`).

---

## 4. File Contracts & Manifests
- **`aot-recipe.json` & `disc_volume.json` / `disc_manifest.json`:** `aot-recipe.json` (`schemaVersion: 1`, `platformId: "ps1"`, `executables[]` with `containerOffsetBytes` & `entryAddresses[]`); `disc_volume.json` (`schemaVersion: 1`, `moduleId`, `virtualDiscVolumeId`, `activeDiscIndex`, `discCount`, `discs[]`); `disc_manifest.json` adds `activeDiscIndex`, `discCount`, and `tracks[]` (`DiscTrackEntry`).
- **`module.recomp.json`:** Supports `engineId: "reSlate"` or `"reStation"`, `supportedEngineTracks: ["0.4.x", "0.3.x", "0.2.x", "0.1.x"]`, `executionTierMode`, `aotRecipe` (`"aot-recipe.json"`), and zero bundled `*.Generated.dll`.
- **`engine.manifest.json`, `.ready` & `sdk-manifest.json`:** Version-2 engine manifest (`"schemaVersion": 2`, `"manifestType": "standalone-app"`, `"hostProtocolVersion": "0.7.0"`, `"minSuiteVersion": "0.7.0"`, `"suiteId": "reEngine"`, `"engineId": "reSlate"`, `"appId": "reslate"`, `"compatibleEngineTrack": "0.4.x"`, `"supportedEngineTracks": ["0.4.x", "0.3.x", "0.2.x", "0.1.x"]`).
- **Save & Memory Card Formats:** `"RST1"` (`SchemaVersion = 1`) + `"RSTX"` sections (`"BIOS"`, `"MCD2"`, `"DISC"`, `"OVLY"`); 128 KB raw `.mcr` slots in `<saveDir|dataDir>\memcards\`.

---

## 5. Versioning & Compatibility Notes
- **Backward Compatibility (`reSlate` Partial Rename):** `reStation.Contracts.dll` and `reStation.Core.dll` retain their PE assembly names (`reStation.*` C# namespaces, `AssemblyVersion = 0.3.0.0`) so existing `0.1.x`–`0.4.0` `.recomp` cartridges bind cleanly at runtime, while shipped binaries and SDK drops use `reSlate.*`, `engines\reSlate\`, and `SharedLibs\reSlate\v0.4.0\`.
- **Scope (`v0.4.0` Shipped Baseline):** Builds on `Foundation v0.6.0` + `reEngine v0.7.0` with pure Win32 `reStation.Installer`, `PureStaticOverlayPromoter`, Port 1+2 dual-analog & throttled `Sdl3GamepadProvider` rumble, multi-track `.cue` Redbook CD-DA + `PsxSpu.Mixer`, Unified Multi-Disc Virtual Volumes (`0` swap prompts + `"DISC"` `"RSTX"`), `--save-dir` routing, and `--open`/`--demo-cart`/`F11`/`F12` CLI/hotkey parity.
- **Planned Additive Contract Horizon (`v0.5.0` $\rightarrow$ `v1.0.0` $\rightarrow$ `v2.0.0–v5.0.0`, Preserving `AssemblyVersion = 0.3.0.0` Until `v1.0.0`):**
  - **`v0.5.0` (`reEngine.Host` Cutover + Native 3D DX12 / GPU Vulkan):** Consumes `OwnerThreadId`/`FlushAndSyncForSnapshot`/`TryReadSurfaceRect` (`D3d12Presenter` & `VulkanPresenter`), `IHostGpuSurfaceCallbacks`, `UseCustomOverlayLayer`, and `IHostSessionControl.TryRumble`; adds `IPsxAudioCategoryTarget`, `IPsxHardwareSurfaceTarget`, `videoFilterMode` shaders, and domain-split settings migration.
  - **`v0.6.0` (10-Rail UX + Raw-Media JIT + 8-File Dual-Installer):** `IHostPromptGlyphProvider`, canonical `isLookYInverted`, `.mcr`-coherent 1-Step Quick-Save Undo, and Dual-Installer `payloadAssets[]` / `installerDeliveryKind` manifest schema.
  - **`v0.7.0`–`v5.0.0`:** `IRecompResearchSnapshotProvider` + `ISubtitleCueProvider` (`v0.7.0`) $\rightarrow$ `1.x` ABI Freeze (`v1.0.0` Symmetric `2+` Gold) $\rightarrow$ `IRecompAchievementProvider` / `Metal` (`v2.0.0`) $\rightarrow$ `StateRingBuffer` Rewind / `.reTas` (`v3.0.0`) $\rightarrow$ `(baseSha256, patchSha256)` Soft Patching (`v4.0.0`) $\rightarrow$ Rollback Netplay (`v5.0.0`).
