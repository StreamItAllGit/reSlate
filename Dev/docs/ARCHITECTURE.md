# reSlate — System Architecture & Symbol Map

- **Synced Version:** `0.4.0` (`2026-11-29` · Public Beta · `appId: "reslate"` · `engineId: "reSlate"` · Track `0.4.x`, Alias-Compatible with `0.3.x` / `0.2.x` / `0.1.x`; repository path `Personal/reStation`)
- **Scope:** Runtime Context, Assembly Dependency Graph, Execution Pipelines, File Inventory & Data Stores
- **License:** Mozilla Public License Version 2.0 (`MPL-2.0`, root [`LICENSE`](../../LICENSE))

---

## 1. System Context & Runtime Model

`reSlate` is a dedicated static recompilation engine — never a generic interpreter-driven compatibility layer — for `SlateOne` (`MIPS32 R3000A + GTE`) titles, decoupled across two clean-room stages: (1) an offline `.decomp` authoring pipeline (`reSlate.Decomp.dll` + `reSlate.Compiler.exe`) that converts user-supplied `PS-X EXE`/disc layouts into shareable `aot-recipe.json` + `module.recomp.json` metadata (`0` copyrighted ROMs or pre-built generated DLLs), plus `PureStaticOverlayPromoter` (`--promote-profile`, `--require-pure-static`) promoting `bringup.profile.json` trace entries into epoch/hash-guarded static overlay chunks, and (2) a player-PC runtime (`reSlate.exe` -> `reSlate.Player.exe` + `reStation.Core.dll`) that compiles `<Game>.Generated.dll` locally inside `<dataDir>\cache\` via `AotCacheManager`, loads it in a collectible `ModuleAssemblyLoader`, executes unlifted/bring-up blocks natively via live `Tier3ExecutionCoordinator` (`RyuJitBlockBackend` primary / Zero-RWX `ThreadedIrBackend` secondary, with `PsxInterpreter` quarantined strictly to `--execution-tier interpreterOracle`), certifies pure-static readiness via `PsxCpu.EvaluatePureStaticReadiness()`, and runs a `60.0 Hz`-locked VBlank/SPU/CD-DA frame loop with 4-backend live hot-swapping (`OpenGL 3.3` <-> `Vulkan` <-> `ParallelCpu` <-> `Software CPU`), Port 1+2 dual-analog & rumble haptics, multi-track Redbook CD-DA + `PsxSpu.Mixer`, Unified Multi-Disc Virtual Volumes (`0` swap prompts), `--save-dir` routing, Enhancement SDK (`ISubTickFrameHook` + path-contained `<dataDir>\hdpacks\`), and built-in quality-of-life controls (`F6` / `F7` / `F11` / `F12`). To keep existing `0.1.x`–`0.4.x` cartridges ABI-compatible, C# namespaces remain `reStation.*` and `reStation.Contracts.dll` / `reStation.Core.dll` retain their assembly names while `EngineAliasCatalog.AreEquivalent` bridges `reSlate` <-> `reStation`.

```mermaid
flowchart TB
    subgraph ROUTER["reEngine v0.7.0 Host Suite (%LOCALAPPDATA%\\Programs\\StreamItAll\\reEngine\\)"]
        RE["reEngine Router / Offline Toolchain (toolchain\\)"]
        SLIB["Foundation v0.6.0 & reEngine v0.7.0 (reEngine.Core + reEngine.Host in Dev\\lib\\ RO)"]
    end

    subgraph DECOMP["Authoring Pipeline (Offline Clean-Room)"]
        DEC["reSlate.Decomp.dll (IDecompPlatformProvider, R3000A_GTE, D4_CleanSource 6-Tell & -Wall Gate)"]
        CMP["reSlate.Compiler.exe (--emit-clean-room / --promote-profile -> PureStaticOverlayPromoter)"]
    end

    subgraph RUNTIME["Player Runtime (reSlate.exe -> reSlate.Player.exe -> reStation.Core.dll)"]
        LNC["reSlate.exe (JobObjectGuard + --open / --demo-cart / --save-dir / --doctor)"]
        AOT["PlayerLocalAotCompiler + AotCacheManager -> data\\cache\\<Game>.Generated.dll"]
        ALC["ModuleAssemblyLoader (Collectible ALC + reEngine.Host Shared)"]
        CPU["PsxCpu + EvaluatePureStaticReadiness + SIO0 0x81 / Port 1+2 Analog & Rumble / CD-DA"]
        VID["PsxGpu.SetBackend: OpenGL 3.3 <-> Vulkan (R16UI/VulkanPresenter) <-> ParallelCpu <-> Software + hdpacks\\"]
        UI["HostContractBridge + UiOverlayPresenter + SlideOverSettingsDrawer + HostRumbleDispatcher"]
    end

    RE -->|"routes --module / --open / --require-backend / --doctor"| LNC
    RE -.->|"Full toolchain\\"| DEC
    SLIB --> DEC
    SLIB --> RUNTIME
    DEC -->|"aot-recipe.json + D4_CleanSource"| CMP
    CMP -->|".recomp ZIP (zero Generated.dll)"| AOT
    LNC -->|"--wait supervised"| AOT
    AOT --> ALC --> CPU
    CPU --> VID --> UI
```

---

## 2. Assembly / `.dll` & Module Dependency Graph

```mermaid
flowchart LR
    EXT["Dev\\lib\\ Pin: Foundation.{Core,Retro,Installer,Launcher}.dll (v0.6.0) + reEngine.{Core,Host}.dll (v0.7.0)"]
    AUT["Foundation.Automation.dll + Foundation.UI.dll (Debug || RESTATION_TEST_AUTOMATION ONLY)"]
    CON["reStation.Contracts.dll (net8.0, ABI Lock)"]
    CORE["reStation.Core.dll (net8.0, ABI Lock)"]
    DEC["reSlate.Decomp.dll (net8.0)"]
    CMP["reSlate.Compiler.exe (net8.0)"]
    PLY["reSlate.Player.exe (net8.0 / Debug net8.0-windows)"]
    LNC["reSlate.exe (net8.0-windows SingleFile Stub)"]
    INS["reSlate-Setup-v0.4.0-win-x64.exe (Pure Win32 net8.0-windows)"]
    TST["reStation.Tests.dll (xUnit, APP_ISOLATED_TEST=1)"]

    EXT --> CON
    EXT --> CORE
    EXT --> DEC
    EXT --> INS
    EXT --> LNC
    EXT --> PLY
    AUT -.->|"Debug/Test Only"| PLY
    AUT -.->|"Debug/Test Only"| INS
    AUT -.->|"Debug/Test Only"| TST
    CON --> CORE
    CON --> DEC
    CON --> CMP
    CON --> PLY
    CORE --> CMP
    CORE --> PLY
    PLY --> LNC
    CON --> TST
    CORE --> TST
    DEC --> TST
    CMP --> TST
    PLY --> TST
    LNC --> TST
    INS --> TST
```

### Dependency Rules (Allowed vs. Forbidden)
- **Allowed:** Pinned `Dev\lib\` SDK binaries (`Foundation v0.6.0`, `reEngine v0.7.0` including `reEngine.Host.dll` referenced by `Core`, `Compiler`, and `Player`), unidirectional `Contracts -> Core / Decomp -> Compiler / Player -> Launcher`, pure Win32 `Installer -> Foundation.Installer` (`InstallerWizardForm.RunDialog()`), and `#if DEBUG || RESTATION_TEST_AUTOMATION` conditional `Foundation.Automation` / `Foundation.UI` + `<UseWindowsForms>` in `Player` / `Installer` (100% stripped from `Release` & `SharedLibs`).
- **Forbidden:** Cross-repo writes to sibling `Foundation\`, `reEngine\`, or read-only research repos; bundled `*.Generated.dll` or `*.g.cs` inside `.recomp`/`.decomp`; `GPLv3` loaders or vendor SDK headers (`.gdt`/`.til`); unapproved non-test source files exceeding the `400` code-only SLOC ceiling; `Foundation.Automation.dll` / `System.Windows.Forms` / `Foundation.UI` PE references in `Release` or `SharedLibs`; silent interpreter fallback outside `--execution-tier interpreterOracle`; or `AGENTS.md` staged inside `Builds\`/`Portable.zip`.

---

## 3. End-to-End Data Flow per Major Pipeline

### A. Clean-Room `SlateOne` `.decomp` & Pure-Static Promotion (`D0`–`D5` + `PureStaticOverlayPromoter`)
1. [`PsxDecompPlatformProvider.RunDecompAsync`](../src/reStation.Decomp/PsxDecompPlatformProvider.cs#L48-L132) validates `module.decomp.json` + `.slaspec`, runs `DecompD4StrictnessValidator`, and enforces [`PsxD4CraftsmanshipValidator`](../src/reStation.Decomp/PsxD4CraftsmanshipValidator.cs) across 6 decompiler-tell families + real `-Wall -Wextra -Wno-unused-parameter` `0`-warning checks (`PSX_D4_CRAFTSMANSHIP_FAILED`).
2. [`PureStaticOverlayPromoter`](../src/reStation.Compiler/PureStaticOverlayPromoter.cs) + [`RecompCompilerPipeline`](../src/reStation.Compiler/RecompCompilerPipeline.cs) consume `--promote-profile <bringup.profile.json>` and `--require-pure-static` (enforcing `staticAotOnly`), merge `Entries` and `IndirectJumpTargets` into per-EXE seed sets (`MergeSeedsForExe`), and emit hash/epoch-guarded `OverlayChunk_<id>.g.cs` (`VerifyPromotedOverlayGuard` / `TryExecutePromotedStatic`) alongside `ComputePromotionEpochDigest`. At runtime, [`PsxCpu.EvaluatePureStaticReadiness()`](../src/reStation.Core/Cpu/PsxCpu.Readiness.cs) certifies `IsPureStaticReady` (`staticAotOnly`, zero JIT/IR/interpreter dispatches, spin watchdog clear).

### B. Media Ingestion, Multi-Disc Virtual Volume, Local AOT & `--save-dir` Routing
1. [`Program.cs`](../src/reStation.Player/Program.cs) parses CLI via `CliOptions.Parse(args)` (`--open`, positional `<path>`, `--rom`, `--demo-cart`, `--save-dir`, `--audio-driver`, `--rumble`/`--no-rumble`, `--cdda-volume`, `--pad1-type`, `--pad2-type`, `--fullscreen`/`--window`, `--overscan`, `--backend`, `--require-backend`, `--aspect-mode`, `--hd-packs`, `--fast-forward`), initializes `HostVideoSurface` and Debug/Test automation hooks before cold archive extraction on interactive launches (`IngestMediaWithUiPump` + `FirstRunMediaGateView.RenderStatus` with `Esc`/close cancel), and migrates `<dataDir>\settings.json` to `<dataDir>\config\settings.json`.
2. [`MultiDiscVolumeManager.IngestVolumeAsync`](../src/reStation.Core/DiscIngestion/MultiDiscVolumeManager.cs) resolves `.m3u` playlists (containment-checked) or single discs into `<dataDir>\gamedata\disc_<idx>\` (`disc_volume.json` via [`MultiDiscVolumeManifest`](../src/reStation.Core/DiscIngestion/MultiDiscVolumeManifest.cs)), while [`CueTrackTableParser`](../src/reStation.Core/DiscIngestion/CueTrackTableParser.cs) populates `DiscManifest.Tracks` (`DiscTrackEntry`) with single/multi-file LBA and byte offsets. During play, [`PsxCdRom.SwitchDisc`](../src/reStation.Core/CdRom/PsxCdRom.cs) and `TryAutoSwitchDiscForFile` transition discs with zero user prompts, resetting CD/XA/CD-DA queues and updating passive `Disc X/N` telemetry (`UiOverlayPresenter.FormatDiscInfo`).
3. Optional `--save-dir` (`saveDirOverride`) routes through `ReStationHost` -> `PsxCpu.SaveDirectory` -> `PsxBiosHle` -> [`MemCardMcrStore.ResolveSaveBaseDir`](../src/reStation.Core/Bios/MemCardMcrStore.cs) and [`QuickSaveManager`](../src/reStation.Core/Saves/QuickSaveManager.cs) under `AppEnvironment.AssertPathContained`, while [`QuickSaveTrailer`](../src/reStation.Core/Saves/QuickSaveTrailer.cs) serializes `"BIOS"`, `"MCD2"`, `"DISC"`, and module `"OVLY"` chunks inside `"RSTX"` trailers.

### C. Frame Timing, 4-Backend GPU, Port 1+2 Analog/Rumble, CD-DA & SPU Mixer
1. **4-Backend GPU & Overlay Compositing:** [`VulkanRenderBackend`](../src/reStation.Core/Gpu/VulkanRenderBackend.cs) (`VK_FORMAT_R16_UINT` `1024x512` `VkImage` + canonical `1x` VRAM mirror) presents via `reEngine.Host.Rendering.VulkanPresenter` with `UiOverlayPresenter` RGBA and `HostViewportGeometry` aspect/overscan rects; [`ParallelBandRasterizer`](../src/reStation.Core/Gpu/ParallelBandRasterizer.cs) executes zero-allocation deterministic `16px` horizontal scanline bands (`100%` SHA-256 bit-exact to `SoftwareCpuRenderBackend` at `1x`). `F11`/`Alt+Enter` toggles borderless fullscreen and `F12` captures PNGs to `<dataDir>\screenshots\`.
2. **Port 1+2 Dual-Analog & Rumble Haptics:** [`PsxJoypadPort`](../src/reStation.Core/Hardware/PsxJoypadPort.cs) + [`PsxJoypadPort.Protocol`](../src/reStation.Core/Hardware/PsxJoypadPort.Protocol.cs) maintain `[2]` per-port controller states, lift Port 2 NACK when `padPort2Type != "none"`, decode `0x42–0x4D` / `0x73` analog & actuator packets, and raise `OnRumbleRequested` into [`HostRumbleDispatcher`](../src/reStation.Player/HostRumbleDispatcher.cs), which throttles delta/100ms keepalives to `reEngine.Host.Input.Sdl3GamepadProvider.TryRumble` and mutes cleanly when paused/unfocused.
3. **Redbook CD-DA & `PsxSpu.Mixer`:** [`PsxCdRom.Cdda`](../src/reStation.Core/CdRom/PsxCdRom.Cdda.cs) handles `CdlPlay`, `CdlPause`, `CdlGetTN`, `CdlGetTD`, track-relative BCD `CdlGetlocP`, and `75 Hz` PCM streaming (caching active track lookup for `-97.1%` tick overhead) into [`PsxSpu.Mixer`](../src/reStation.Core/Audio/PsxSpu.Mixer.cs), which bulk-copies stereo PCM via `MemoryMarshal.Cast` (`-91.9%` enqueue overhead) and mixes CD-DA (`cddaVolume`) ahead of Fast-Forward decimation (`xaDrops == 0`).

---

## 4. File & Symbol Lookup Registry (`Dev\src` + `Dev\scripts` Non-Test Files `<= 400` Code SLOC)

All non-test C# and PowerShell source files comply strictly with the `400` code-only SLOC limit (`0` files over `400`). Key `v0.4.0` anchors include:

| File | Scope | Primary Exports & Responsibility |
| :--- | :--- | :--- |
| `Dev/scripts/{build_release,package_helpers}.ps1` | Packaging | `Assert-CodeOnlySlocGate`, `Assert-BinaryPurity` & `Assert-InstallerPurity` (banning `Foundation.Automation`, `System.Windows.Forms`, `Foundation.UI`), `Publish-SharedLibsSdk`, `New-EngineManifestJson` (`hostProtocolVersion: "0.7.0"`), 7-file `Releases\` |
| `Dev/scripts/{run_stage2_sandbox_e2e,stage2_e2e_helpers,sanitize_release_docs}.ps1` | Stage 2 & Hygiene | `-t:Rebuild,Publish` automation build, 4-drive sandbox E2E, `Win32VisibleWindow`, end-user markdown sanitizer |
| `Dev/src/reStation.Contracts/{IReStationModuleManifest,IPsxRenderBackend,ISkipCutsceneHook}.cs` | Contracts | `ReStationEngineInfo` (`0.4.0`, `0.4.x`), `EngineAliasCatalog`, `PsxRenderBackendIds`, `ISkipCutsceneHook` |
| `Dev/src/reStation.Compiler/{PureStaticOverlayPromoter,RecompCompilerPipeline}.cs` | Compiler | `--promote-profile`, `--require-pure-static`, `MergeSeedsForExe`, `EmitOverlayChunks`, `ComputePromotionEpochDigest` |
| `Dev/src/reStation.Core/Cpu/{PsxCpu,PsxCpu.Readiness,PsxCpu.Scheduling,PsxCpu.Snapshot}.cs` | CPU & Sched | `EvaluatePureStaticReadiness`, `SaveDirectory`, `Tier3ExecutionCoordinator`, `TryWaitForVBlankCounter` |
| `Dev/src/reStation.Core/Hardware/{PsxJoypadPort,PsxJoypadPort.Protocol,SioMemCardProtocol}.cs` | SIO0 & Pads | Port 1+2 `0x42–0x4D` / `0x73`, `OnRumbleRequested`, `SioMemCardProtocol` (`0x52`/`0x57`/`0x53`, dock `0x58..0x5F` NACK) |
| `Dev/src/reStation.Core/DiscIngestion/{DiscManifest,CueTrackTableParser,MultiDiscVolumeManifest,MultiDiscVolumeManager}.cs` | Disc & Multi-Disc | `DiscTrackEntry`, `.cue` parser, `.m3u` pre-indexer (`disc_volume.json`), `TryResolveDiscManifest` |
| `Dev/src/reStation.Core/CdRom/{PsxCdRom,PsxCdRom.Cdda,PsxCdRom.Media}.cs` | CD-ROM & CD-DA | `SwitchDisc`, `TryAutoSwitchDiscForFile`, `CdlPlay`/`Pause`/`GetTN`/`GetTD`/`GetlocP`, cached track PCM streaming |
| `Dev/src/reStation.Core/Audio/{PsxSpu,PsxSpu.Mixer}.cs` | SPU Mixer | `SubmitCddaSector` (`MemoryMarshal.Cast`), `TickSample` (`cddaVolume` + XA + ADPCM), `ResampleOrTrimFastForwardAudio` |
| `Dev/src/reStation.Core/Bios/{MemCardMcrStore,MemCardMcrStore.Repair,PsxBiosHle.MemCard}.cs` | Memory Cards | `--save-dir` `ResolveSaveBaseDir`, Slot 1+2 `.mcr`, `.bak-<timestamp>` orphan reclaim, `A0:0x1A` `strncpy`, `libmcrd` |
| `Dev/src/reStation.Core/Saves/{QuickSaveManager,QuickSaveTrailer}.cs` | Quick-Saves | `"RST1"` + `"RSTX"` (`"BIOS"`, `"MCD2"`, `"DISC"`, `"OVLY"`), `--save-dir` routing |
| `Dev/src/reStation.Installer/{Program,WizardAutomationSurfaceTarget,ReStationInstallerTheme}.cs` | Setup Wizard | Pure Win32 `InstallerWizardForm.RunDialog()`, Debug-only `SPACE`/pointer `WizardAutomationSurfaceTarget` (`0` Release WinForms/UI) |
| `Dev/src/reStation.Player/{Program*,DemoCartRunner,HostRumbleDispatcher,HostInputMapper,UiOverlayPresenter}.cs` | Player UI | `--demo-cart`, `HostRumbleDispatcher` (`Sdl3GamepadProvider.TryRumble`), `F11`/`F12`, `Disc X/N` HUD/drawer telemetry |
| `Dev/src/reStation.Tests/V040*.cs` | Verification | `V040PureStaticAndAnalogRumbleTests`, `V040CddaMultiDiscAndSaveDirTests`, `V040CliLauncherAndPurityTests` (`APP_ISOLATED_TEST=1`) |

---

## 5. Settings & Persistence Ownership Map (Single-File Transition Exception)

> **Scoped Compatibility Exception (Expires at `v0.5.0`):** Single-file `<dataDir>\config\settings.json` (`37` `RecompSettings` camelCase keys, incl. `v0.4.0` `cddaVolume`, `isRumbleEnabled`, `padPort1Type`, `padPort2Type`) is retained through `v0.4.x` for seamless `0.1.x`–`0.4.x` backward compatibility. **Expires at `v0.5.0`** upon `reEngine.Host` domain split (`settings.video.json`, `settings.audio.json`, plus `settings.controls.json` / `settings.packs.json` across `v0.6.0–v0.7.0`) via atomic `.bak` migration.

| Persistence File / Store | Owning Component | Schema Keys |
| :--- | :--- | :--- |
| `<dataDir>\config\settings.json` (`Dev\data\settings.example.json`) | `RecompSettings` + `SettingsMigrationHelper` | `appId` (`"reslate"`), `executionTierMode`, `backendId`, `resolutionScale`, `isWidescreen16By9`, `aspectRatioMode`, `overscanCropPx`, `isHdTexturePackEnabled`, `isFastForwardEnabled`, `fastForwardMultiplier`, `masterVolume`, `cddaVolume`, `isRumbleEnabled`, `padPort1Type`, `padPort2Type`, `frameRateMode`, `targetFps`, `isVsyncEnabled`, `isPgxpEnabled`, `isFpsOverlayEnabled`, `keyBindings`, `modernActionBindings`, `modernControllerBindings`, `metadataJson` |
| `<dataDir>\gamedata\disc_volume.json` & `disc_<idx>\` | `MultiDiscVolumeManager` + `MultiDiscVolumeManifest` | `virtualDiscVolumeId`, `activeDiscIndex`, `discCount`, `discs[]` (`discIndex`, `sourceFile`, `gameDataSubdir`, `serialNumber`, `volumeId`, `discManifestPath`), `tracks[]` (`DiscTrackEntry`) |
| `<dataDir>\hdpacks\hdpack.manifest.json` | `HdTexturePackStore` + `HdPackResolver` | `entries` / `overrides` (`clutSha256Hex`, `rectSha256Hex`, `relativeFilePath`); canonical `1x` VRAM left untouched |
| `<dataDir>\cache\<moduleId>\<romSha256_16>-reSlate-0.4.0-<modVer>\<moduleId>.Generated.dll` | `PlayerLocalAotCompiler` + `AotCacheManager` | Local machine-compiled AOT assemblies + manifest index |
| `<saveDir\|dataDir>\saves\*.rst1` & `memcards\*.mcr` | `QuickSaveManager` + `MemCardMcrStore` | `"RST1"` + `"RSTX"` (`"BIOS"`, `"MCD2"`, `"DISC"`, `"OVLY"`); dual 128 KB `.mcr` slots + `.bak-<timestamp>` orphan reclaim backups |
| `Dev\logs\` & `<InstallDir>\logs\` | `ReStationLogger` | `runtime.log` (`<=15s` heartbeats), `crashes\crash_*.json`, `screenshots\` (`F12` PNGs) |

---

## 6. Failure Modes, Security & Testing Summary

- **Mid-Stack Quick-Load (`F9`) & Multi-Disc Coherence:** `SaveQuickSlot` syncs VRAM on the GL owner thread and emits `"BIOS"`, `"MCD2"`, `"DISC"`, and `"OVLY"` chunks; on `F9`, `QuickSaveTrailer.RestoreDiscChunk` switches discs without prompting before resuming mid-stack AOT/IR execution (`PsxInterpreter` quarantined to `interpreterOracle`).
- **Release Purity & Fail-Closed Containment:** Pure `Release` binaries (`reSlate.Player`, `reSlate.Compiler`, `reSlate-Setup`, and `SharedLibs`) contain zero `Foundation.Automation`, `System.Windows.Forms`, or `Foundation.UI` references (`ExitCode = 2` on `--automation-port`); `AppEnvironment.AssertPathContained` enforces `ExitCode = 3` across `--data-dir`, `--save-dir`, `--config`, `--log-dir`, `.m3u` playlists, and `<dataDir>\hdpacks\`.
- **Verification Gates:** Dual-config zero-warning unit suite (`APP_ISOLATED_TEST=1` `-c Release` & `-c Debug /warnaserror`) plus 4-drive Stage 2 Sandbox E2E (`Dev\scripts\run_stage2_sandbox_e2e.ps1` + `WinSta0\exebox-*`, `hostDiffCount == 0`, PNGs verified via `read_file`).

---

## 7. Design Decisions Log (ADR)

- **ADR-001–ADR-006 (2026-11-15–2026-11-16 · `v0.2.0`–`v0.2.8`):** Established local `<dataDir>\cache\` AOT over bundled `.Generated.dll`, bespoke `MPL-2.0` `R3000A_GTE` `.slaspec`, `IRecompWidescreenProvider` + unstretched Hor+ `16:9` side wings (`4:3` FMVs), dual-layer UI compositing, multi-bind `Schema A/B` + `ControlOptions`, and decoupled `60 Hz` VBlank/SPU pacing.
- **ADR-007–ADR-009 (2026-11-18–2026-11-20 · `v0.3.0`–`v0.3.1`):** Cut over product identity to `reSlate` while locking `reStation.{Contracts,Core}` ABI; wired live Tier 3 RyuJIT / Zero-RWX IR (`PsxInterpreter` quarantined); added `Vulkan` (`R16UI` + `VulkanPresenter`) and deterministic `16px`-band `ParallelCpu` (`100%` SHA-256 bit-exact @ `1x`), `SubTickInterpolationSdk`, `<dataDir>\hdpacks\`, `F6`/`F7` QoL, `TryWaitForVBlankCounter`, $O(1)$ `ContainerOffsetBytes`, framework-dependent `SharedLibs`, and the transitional single-file `settings.json` exception expiring at `v0.5.0`.
- **ADR-010 (2026-11-20 · `v0.4.0–v5.0.0` Horizon):** Charted the path from `v0.4.0` (Pure-Static Promoter, Port 1+2 analog/rumble, Redbook CD-DA, Unified Multi-Disc Virtual Volume, `--save-dir`) through `v0.5.0` (Native 3D DX12 + GPU Vulkan parity + `reEngine.Host` shell consolidation + domain-split settings) and `v0.6.0` (Raw-Media JIT + 10-Rail UX + 1-Step Undo + 8-file Dual-Installer) to `v1.0.0` (`2+` Gold) and `v2.0–v5.0`.
- **ADR-011 (2026-11-28 · `v0.3.3`):** Initialized `HostVideoSurface` before cold archive extraction (`< 5s` live progress + `Esc` cancel), added safe `.mcr` orphan block reclaim (`MemCardMcrStore.Repair`), landed zero-alloc `ParallelBandRasterizer` / stream-hashed ISO / range-read `PlayerMediaResolver` / cached `PsxSpu` scales, stripped Release crash-dump helpers, and added `CHARTER.md` + CI/Pages.
- **ADR-012 (2026-11-29 · `v0.4.0`):** Upgraded to `Foundation v0.6.0` + `reEngine v0.7.0` and migrated `reStation.Installer` to pure Win32 `InstallerWizardForm.RunDialog()` (stripping `System.Windows.Forms` / `Foundation.UI` from Release and cutting install/uninstall times by `-56.1%` / `-80.4%`); added `PureStaticOverlayPromoter` (`--promote-profile`, `--require-pure-static`, `PsxCpu.EvaluatePureStaticReadiness()`); lifted Port 2 NACK with `0x42–0x4D` / `0x73` dual-analog + throttled `HostRumbleDispatcher`; shipped multi-track `.cue` CD-DA + cached-track `PsxCdRom.Cdda` (`-97.1%` tick) + bulk-copied `PsxSpu.Mixer` (`-91.9%` enqueue); added `.m3u` Unified Multi-Disc Virtual Volumes (`"DISC"` `"RSTX"` + `0` swap prompts), `--save-dir` containment routing, and `--open`/`--demo-cart`/`F11`/`F12` CLI/hotkey parity.
