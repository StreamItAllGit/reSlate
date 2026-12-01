# Changelog

All notable changes to `reSlate` (formerly `reStation`, repository path `Personal/reStation`) will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed
- **720p Settings Drawer Controls Overflow & Disc Title Clipping (`SlideOverSettingsDrawer.Tabs.cs`):** Moved `Customize Keybinds (3 Tiers)...` directly beneath `Mouse Sens`, arranged `5+` module `ControlOptions` in a compact 2-column grid so all `7` options + `Active Tier` fit cleanly inside a `1280x720` window without bottom clipping, and preserved `... (<SerialNumber>)` when truncating long `Tab_DiscMedia` module titles (`327/327` unit tests passing with `0` warnings).
- **Clean Outer Root & Release Layout:** Migrated outer repository layout onto the 4-file clean root standard and `docs\` + OS-subfolder `Releases\` layout, and updated `e2e-qa/viewer` helper paths.

## [0.4.0] - 2026-11-29
### Added
- **Pure-Static Overlay Promoter & Runtime Readiness Gate (`PureStaticOverlayPromoter`, `RecompCompilerPipeline`, `PsxCpu.Readiness`):** Added `--promote-profile <path>` and `--require-pure-static` CLI options in `reSlate.Compiler` to merge `bringup.profile.json` trace entries and indirect-jump targets into per-executable AOT seeds, emit epoch/hash-guarded `OverlayChunk_<id>.g.cs` (`IOverlayRecompModule`) verification wrappers (`VerifyPromotedOverlayGuard`, `TryExecutePromotedStatic`), and expose `PsxCpu.EvaluatePureStaticReadiness()` (`PureStaticReadinessReport`) certifying `isPureStaticReady` under `staticAotOnly`.
- **Port 1+2 Dual-Analog & Rumble Gamepads (`PsxJoypadPort.Protocol`, `HostRumbleDispatcher`, `RecompSettings`):** Added `isRumbleEnabled`, `cddaVolume`, `padPort1Type`, and `padPort2Type` (`none`, `digital`, `analogDualStick`) to `RecompSettings`, lifted the Port 2 disconnect NACK when `padPort2Type != "none"`, implemented full `0x42–0x4D` / `0x73` dual-analog and dual-motor haptic command handling in `PsxJoypadPort`, and wired throttled Port 1+2 rumble forwarding through `HostRumbleDispatcher` -> `reEngine.Host.Input.Sdl3GamepadProvider.TryRumble`.
- **Multi-Track Redbook CD-DA & Lockstep `PsxSpu.Mixer` (`CueTrackTableParser`, `DiscManifest`, `PsxCdRom.Cdda`, `PsxSpu.Mixer`):** Extended `DiscManifest` with `DiscTrackEntry` tables, parsed single- and multi-file `.cue` sheets (`MODE1`/`MODE2`/`AUDIO`, `PREGAP`, `INDEX 00/01`) via `CueTrackTableParser`, implemented `CdlPlay (0x03)`, `CdlPause (0x09)`, `CdlGetTN (0x13)`, `CdlGetTD (0x14)`, track-relative BCD `CdlGetlocP (0x11)`, and `75 Hz` PCM streaming, and extracted modular `PsxSpu.Mixer.cs` mixing CD-DA stereo + `CddaVolume` ahead of Fast-Forward decimation (`xaDrops == 0`).
- **Unified Multi-Disc Virtual Volume & `--save-dir` Routing (`MultiDiscVolumeManifest`, `MultiDiscVolumeManager`, `QuickSaveTrailer`, `MemCardMcrStore`, `ReStationHost`):** Added `.m3u` playlist and multi-disc pre-indexing into `<dataDir>\gamedata\disc_<idx>\` (`disc_volume.json`), zero-prompt `PsxCdRom.SwitchDisc` / `TryAutoSwitchDiscForFile` disc transitions with clean CD/XA/CD-DA state resets, `"DISC"` `"RSTX"` quick-save serialization, passive `Disc X/N` HUD/drawer telemetry (`UiOverlayPresenter`), and `--save-dir` routing across `PsxCpu`, `PsxBiosHle`, `MemCardMcrStore`, and `QuickSaveManager` under strict path containment (`APP_ISOLATED_TEST=1`).
- **CLI/Launcher Parity, Clean-Room `--demo-cart` & `F11`/`F12` Hotkeys (`CliOptions`, `LauncherArgsHelper`, `DemoCartRunner`, `Program.EventPump`):** Added `--open` / positional `<path>`, `--rom`, `--demo-cart`, `--fullscreen` / `--window`, `--overscan <px|t,b,l,r>`, `--audio-driver <auto|sdl3|null>`, flag-form `--require-backend`, `--rumble` / `--no-rumble`, `--cdda-volume`, `--pad1-type` / `--pad2-type`, `SyncWaitFlags` forwarding for `--frames` / `--dump-screenshot` / `--dump-audio`, `F11` / `Alt+Enter` fullscreen toggle, and `F12` PNG screenshots (`<dataDir>\screenshots\`).
- **Visual Assets & `v0.4.0` Verification Suites (`V040PureStaticAndAnalogRumbleTests`, `V040CddaMultiDiscAndSaveDirTests`, `V040CliLauncherAndPurityTests`):** Added clean-room runtime preview captures (`reslate-mediagate.png`, `reslate-player-f1-f3.png`) embedded in `README.md` alongside isolated Release + Debug `/warnaserror` unit coverage for `v0.4.0` features.

### Changed
- **SDK Lockstep (`Foundation v0.6.0` + `reEngine v0.7.0`) & Pure Win32 `reStation.Installer` Migration (`reStation.Installer`, `package_helpers.ps1`):** Synced `Foundation v0.6.0` and `reEngine v0.7.0` (`hostProtocolVersion: "0.7.0"`, `minSuiteVersion: "0.7.0"`, `compatibleEngineTrack: "0.4.x"`), pruned unused library helper trees, removed stale build staging directories, and migrated `reStation.Installer` onto pure Win32 `InstallerWizardForm.RunDialog()` with Debug/Test-only `WizardAutomationSurfaceTarget` (`System.Windows.Forms` and `Foundation.UI` stripped completely from `Release`), cutting Stage 2 wizard install duration by **`-56.1%`** (`2482.0 ms -> 1089.1 ms`) and silent uninstall + purge duration by **`-80.4%`** (`2760.0 ms -> 540.8 ms`).
- **Hot-Path SPU CD-DA Enqueue & CD-DA Sector Tick Optimizations (`PsxSpu.Mixer.cs`, `PsxCdRom.Cdda.cs`):** Replaced per-sample byte-unpacking in `PsxSpu.SubmitCddaSector` with `MemoryMarshal.Cast<byte, short>` wraparound span copies (**`-91.9%`** enqueue time) and cached the active track lookup across consecutive `TickCdda` sectors (**`-97.1%`** CD-DA tick overhead), preserving exact `100%` parity.
- **Public Documentation & Trademark Consistency (`README.md`, `FEATURES.md`, `ROADMAP.md`, `CHANGELOG.md`):** Embedded clean-room Media Gate and `F1`/`F3` screenshots in `README.md`, aligned public architecture phrasing on `SlateOne (MIPS32 R3000A)`, streamlined `ROADMAP.md` for `0.4.0 -> 0.5.0`, archived resolved parity/SEO/E2E reports, and trimmed `0.1.x` changelog entries beyond the 2-prior-minor window.

### Fixed
- **Setup Wizard `SPACE` Keyboard Automation (`WizardAutomationSurfaceTarget.cs`):** Handled `"SPACE"` / `"SPACEBAR"` input for `Wizard_DetailsToggle` via Win32 `BM_CLICK`, resolving keyboard toggle failures in `run_stage2_sandbox_e2e.ps1`.
- **Single-Pass Packaging & Stage 2 Purity Gates (`build_release.ps1`, `package_helpers.ps1`):** Enforced zero `System.Windows.Forms`, `Foundation.UI`, and `Foundation.Automation` references across both `reSlate.Player`/`SharedLibs` and `reSlate-Setup` (`ExitCode = 2` on `--automation-port` in `Release`).

## [0.3.3] - 2026-11-28
### Added
- **UI-Pumped Cold-Archive Ingest & Pre-1.0 UI Version Visibility (`Program.cs`, `Program.MediaGate.cs`, `SlideOverSettingsDrawer.cs`, `UiOverlayPresenter.cs`):** Reordered interactive (`!isTray`) startup so `HostVideoSurface` and Debug/Test automation hooks initialize before `DiscVerifierAndExtractor.IngestAsync` runs, pumping SDL events inside `FirstRunMediaGateView.RenderStatus(...)` during cold `.7z`/`.zip`/`.chd` extraction (`< 5s` first window with `Esc`/close cancellation and preserved `ExitCode = 3` / `4` + `LastDiscPath` persistence); surfaced the active `v<Version>` clearly inside the `F1` drawer header, `F3` HUD, and an unobtrusive main-UI badge.
- **Safe `.mcr` Orphaned Nameless Block Auto-Backup & Reclaim (`MemCardMcrStore.Repair.cs`, `PsxBiosHle.cs`):** Added automatic mount-time directory scanning (`blocks 1..15`) to detect strictly orphaned nameless chains (`alloc = 0x51..0x53`, empty name, zeroed `0x0000` magic—never touching named saves or valid `'SC'` headers), create an atomic contained `.bak-<timestamp>` backup before mutation, reclaim orphaned blocks to `0xA0` with recomputed XOR parity, log `[MEMCARD]` notices, and expose `GetSlotBlockSummary` / `ReclaimOrphanedNamelessBlocks`.
- **GitHub Community Profile, CI/Pages Workflows & Project Charter (`.github/`, `CHARTER.md`):** Added `CODE_OF_CONDUCT.md`, `PULL_REQUEST_TEMPLATE.md`, structured YAML `ISSUE_TEMPLATE` forms (`bug_report.yml`, `feature_request.yml`, `config.yml`), Windows `.NET 8.0` Release+Debug `/warnaserror` `ci.yml`, visibility-gated `pages.yml` documentation site builder, and plain-English Project Charter.

### Changed
- **Hot-Path Allocation, Stream-Hashing & SPU Scale Optimizations (`ParallelBandRasterizer.cs`, `DiscVerifierAndExtractor.cs`, `Iso9660RawReader.cs`, `PlayerMediaResolver.cs`, `PsxSpu.cs`):** Replaced per-flush array copies and `ParallelOptions` allocations in `ParallelBandRasterizer` with `CollectionsMarshal.AsSpan` and cached options (`100%` SHA-256 bit-exact with `Software`); added inline `HashingWriteStream` + `IncrementalHash` streaming and rented sector buffers in ISO-9660 extraction; replaced full-container reads in `PlayerMediaResolver` with offset-seeked `TextSizeBytes` `ArrayPool<byte>` reads + `stackalloc` signature scanning; and cached `_cdScaleL/R` and `_mainScaleL/R` out of `PsxSpu.TickSample()`.
- **Release Runtime Minimization & Public Documentation Sync (`build_release.ps1`, `README.md`, `FEATURES.md`, `ROADMAP.md`):** Stripped diagnostic crash-dump helpers (`createdump.exe`, `mscordaccore*.dll`, `mscordbi.dll`, `Microsoft.DiaSymReader*.dll`) during release staging, centralized temporary-directory cleanup in `reStation.Tests` via `TestTempCleanup`, revamped `README.md` with live workflow/release badges, a 1-minute Quickstart, `"Formerly reStation"` notes, and `"Compatible Ecosystem"` links, and synced manifests and manuals to `v0.3.3`.

## [0.3.2] - 2026-11-23
### Fixed
- **BIOS `A0:0x1A` (`strncpy`) for Memory Card Directory Creation (`PsxBiosHle.cs`, `Hotfix032BiosStrncpyTests.cs`):** Implemented `case 0x1A:` (`CopyNString`) inside `PsxBiosHle.HandleA0` with exact ANSI C `strncpy` zero-padding/truncation semantics and `NotifyRamWriteRange` coherence; resolves empty `.mcr` directory filenames emitted by `libmcrd` `_card_create2` (`313/313` Release & Debug `/warnaserror`).

### Changed
- **Workspace Hygiene (`2026-11-20`):** Purged 20.47 MB of disposable caches.

## [0.3.1] - 2026-11-20
### Added
- **Hardware `Vulkan` & Deterministic `ParallelCpu` Render Backends (`VulkanRenderBackend`, `ParallelCpuRenderBackend`):** Implemented `VulkanBindings.cs`, `VulkanDeviceContext.cs` (`vulkan-1.dll`, `VK_FORMAT_R16_UINT` `1024x512` `VkImage` + canonical `1x` VRAM mirror), `VulkanRenderBackend.cs` / `VulkanRenderBackend.Pipelines.cs`, and shared `reEngine.Host.Rendering.VulkanPresenter` swapchain compositing (`WindowVulkan`, `[VK_FALLBACK]`, `--require-backend` `ExitCode = 6`); added deterministic `16px`-band `ParallelBandRasterizer.cs` + `ParallelCpuRenderBackend.cs` + `ParallelCpuPresenter` (`100%` SHA-256 bit-exact with `SoftwareCpuRenderBackend` at `1x` across `1`/`4`/`16` threads and `50` consecutive runs), `GP0(E6h)` mask-bit protection, Hor+ `16:9` wings, `1x`–`8x` PGXP, canonical `1x` `GP0(C0h)` preservation, and live `HostBackendProbe` `--doctor` diagnostics.
- **Enhancement SDK (`ISubTickFrameHook`, `<dataDir>\hdpacks\`), Aspect Modes & QoL (`Fast-Forward`, `Cutscene Skip`):** Added `SubTickInterpolationSdk.cs` (`ISubTickFrameHook` `> 60 Hz` / `Max` interpolation locking hardware VBlank/SPU at `60.0 Hz`), pure `.NET 8.0` `MinimalPngDecoder.cs` + `HdTexturePackStore.cs` over `HdPackResolver` (leaving canonical `1x` VRAM untouched), `ISkipCutsceneHook` (`F7` / `System_SkipCutscene`), audio-safe `Fast-Forward` (`F6` primary / auxiliary `Tab` hold guarded against bindings in both Modern PC and active `1:1` profiles, `2x..4x` SPU ring decimation keeping `xaDrops == 0` in `PsxSpu`), and `PsxDrawerDescriptorProvider` `F1` Video/System drawer controls.
- **Bounded `VSync` Wait & $O(1)$ Compiler/Overlay Hints (`TryWaitForVBlankCounter`, `ContainerOffsetBytes`, `EntryAddresses`):** Added `IReStationCpuEx.TryWaitForVBlankCounter` in `PsxCpu.Scheduling.cs`, optional `AotRecipeExecutableSpec.{ContainerOffsetBytes, EntryAddresses}`, `"program"` filtering in `ExeScanHelpers.LoadFunctionsJson`, and validated `.github/workflows/release.yml`.

### Changed
- **SDK Alignment (`Foundation v0.5.2` + `reEngine v0.5.0`), v2 Manifests & `Settings` Migration:** Synced upstream `-hf.<n>` `SemVer` precedence fix, `"suiteId": "reEngine"` installer/theme parity, v2 `engine.manifest.json`, automatic `isWidescreen16By9 -> aspectRatioMode = "horPlus16By9"` migration on load (`RecompSettings.cs`), CLI `--aspect-mode` / `--hd-packs` / `--fast-forward` forwarding, and expanded verification to **`310/310`** dual Release & Debug `/warnaserror` tests (`0` warnings).

### Fixed
- **Framework-Dependent `SharedLibs` Compiler SDK & Stage 2 Sandbox E2E:** Rewrote `Publish-SharedLibsSdk` (`package_helpers.ps1`) to stage clean framework-dependent `reSlate.Compiler` (`net8.0`, `--no-self-contained`) and `reSlate.Player` (`net8.0-windows`) verified live via both `reSlate.Compiler.exe --help` and `dotnet reSlate.Compiler.dll --help` (eliminating `0x80008083` `hostpolicy.dll` errors), replaced `6` non-test empty `catch` blocks with `Trace.WriteLine`, and added `"-t:Rebuild,Publish"` + preserved Windows OS known-folder env vars in E2E helpers.

### Security
- **HD Pack Containment, Zero-Automation Pure Release & `AllowAutoStart = false`:** Enforced fail-closed `ExitCode = 3` path/reparse containment across `<dataDir>\hdpacks\`, preserved zero `Foundation.Automation` / `System.Windows.Forms` PE references across `Release` and `SharedLibs` binaries (`ExitCode = 2` on `--automation-port`), and enforced fail-closed `ExitCode = 6` when `--require-backend` cannot initialize or conflicts with `--tray-only`.

## [0.3.0-hf.3] - 2026-11-19
### Fixed
- **CD-ROM `CdlGetlocP` (`0x11`) Minute-Rollover Layout (`PsxCdRom.cs`):** Split `0x10` (`CdlGetlocL`) and `0x11` (`CdlGetlocP`) so `CdlGetlocP` returns canonical 8-byte `{ track=0x01, index=0x01, pm, ps, pf, am, as, af }` BCD subchannel coordinates.
- **OpenGL VRAM Readback & QuickSave / Live-Switch Sync (`OpenGl33RenderBackend.Readback.cs`, `PsxGpu.cs`):** Implemented owner-thread OpenGL `_vramFbo` readback and invoked `SyncBackendToVramMirror()` before `SaveQuickSlot` capture and `ApplyLiveBackendSwitch`.
- **Frame-Patch `Pc` Alignment & Fast Overlay/Loop AOT Re-Entry (`PsxCpu.cs`, `PsxCpu.Scheduling.cs`, `MipsLifter.cs`, `RecompCompilerPipeline.cs`):** Synchronized `Pc = canonPc` prior to frame-patch interception, added `ITextScopedOverlayRecompModule`, and emitted loop back-edge + call-return `MidEntries`.
### Added
- **Diagnostic Telemetry Metrics & Regression Suite (`DebugAutomationDiagnostics.cs`, `Hotfix030Hf3RegressionTests.cs`):** Appended `cpuMs` and `ovHash` counters to `#if DEBUG || RESTATION_TEST_AUTOMATION` `Diag_Telemetry` (`281/281` dual Release + Debug `/warnaserror` tests, `0` warnings).

## [0.3.0-hf.2] - 2026-11-19
### Added
- **All-Tier Controller Rebinding & `KeyBindingsConfig.ControllerBindings` (`Global 1:1`, `Game 1:1`, `Modern PC`):** Added `[Label | KBM | Gamepad]` slots, `LT`/`RT` trigger capture, `Del`/`Bksp` clearability (`0`), and additive `NativeGameActionContext` masks.
- **Rolling Presentation Swap Tracker (`PresentationFpsTracker`) & Debug/Test E2E Diagnostics:** Decoupled displayed swap FPS telemetry from the `60 Hz` VBlank pacer and added `#if DEBUG || RESTATION_TEST_AUTOMATION`-only `DebugAutomationDiagnostics`.
### Changed
- **Clean Single-Slot Modern Controller Replacement & VSync Clarity:** Updated `RecompSettings.SetModernControllerSlot` and clarified `"VSync (Caps to Monitor Hz)"`.
### Fixed
- **VBlank Clamp Crash (`TryAdvanceToNextVBlank`), `30`/`60–240+`/`Max` Presentation & `libmcrd` Async Card I/O:** Clamped `minWake`, fixed `30 FPS` decimation + inter-VBlank presentation, and preserved `ToT[10]` DCB pointers across `RestoreSnapshot` (`277/277` tests).

## [0.3.0-hf.1] - 2026-11-18
### Fixed
- **Installer `reEngine` Root Collision & Existing-Engine Path Resolution (`ReStationInstallerBootstrap`, `ReStationWizardPathNormalizer`, `ReStationInstallPathResolver`):** Rejected populated `reEngine` directories and poisoned registry paths so upgrades resolve cleanly to `engines\reSlate\v<Ver>\` (`268/268` tests).

## [0.3.0] - 2026-11-18
### Added
- **Live Tier 3 Native AOT/JIT Dispatch & Canonical `isPureStaticReady`:** Wired `Tier3ExecutionCoordinator` (`RyuJitBlockBackend` + Zero-RWX `ThreadedIrBackend`) into `PsxCpu`, quarantined `PsxInterpreter` to `--execution-tier interpreterOracle`, and emitted `BringupProfileDocument.IsPureStaticReady`.
- **Unified `SIO0 0x81` Memory Cards, `D4_CleanSource` Craftsmanship Gate & Stage 2 Sandbox E2E:** Added `SioMemCardProtocol`, Slot 1+2 `<dataDir>\memcards\` `MemCardMcrStore`, `PsxD4CraftsmanshipValidator` (6 decompiler-tell checks + `-Wall` gate), `build_release.ps1` / `run_stage2_sandbox_e2e.ps1`, and `266/266` dual Release & Debug tests.
### Changed
- **Product Rename & ABI-Preserving Cutover (`reStation` -> `reSlate`):** Switched deliverables to `reSlate.*` while preserving `reStation.{Contracts,Core}` ABI via `EngineAliasCatalog.AreEquivalent`, migrated `<dataDir>\config\settings.json`, and synced `Foundation v0.5.0` + `reEngine v0.3.0`.
### Fixed
- **Installer Existing-Directory Auto-Detection & RyuJIT / Frame Cadence:** Fixed `ReStationInstallPathResolver`, `RyuJitBlockBackend` `Rfe`/`Lwc2`/`Swc2`/`Mfc0`, `MipsIrLowerer` `jalr`, `60.0 Hz` VBlank/SPU lock, and `SDL_KeyboardEvent.repeat` filtering.
### Security
- Enforced fail-closed `ExitCode = 2` on `--automation-port` in Release, `ExitCode = 3` path containment, `AllowAutoStart = false`, and zero-ROM/BIOS/secret hygiene.

## [0.2.8] - 2026-11-16
### Added
- **Per-Game Control Options (`ControlOptions` & `metadataJson`) & Regression Coverage (`184/184` Tests):** Added dynamic module-declared game control options inside `F1 -> Controls`.
### Fixed
- **Unstretched Hor+ `16:9` Widescreen, Decoupled `60 Hz` VBlank Loop & Event/SPU Cleanup:** Rendered widened side-wing geometry while keeping 2D HUDs and 24-bit FMVs centered at `4:3`, latched mid-tick input edges, implemented `B0:0x09 CloseEvent` reuse, and bounded SPU draining.

## [0.2.7] - 2026-11-15
### Added
- **Kernel `IntRP` Chains, `GetC0Table` & Quick-Save Extension Hook (`180/180` Tests):** Wired `ToT[0]`/`SysEnqIntRP`/`SysDeqIntRP`/`GetC0Table` and `IRecompQuickSaveProvider` `"RSTX"` hooks.
### Fixed
- **Controller Poll IRQ Timing & `--jit-bringup` Watchdog Exit Preservation (`ExitCode = 5`):** Fixed modern input ordering and non-VBlank spin watchdog enforcement.

## [0.2.6-hf.1] - 2026-11-15
### Changed
- **SDK Sync & Isolated Test Harness Cleanup (`175/175` Tests):** Migrated onto `AppEnvironment.AssertPathContained`, `UiPresentationMode.TrayOrBackground`, and `APP_ISOLATED_TEST=1`.
### Removed
- **Retired Legacy Test Harnesses:** Removed standalone non-production runner classes and legacy CLI harness flags.

## [0.2.0]–[0.2.6] - 2026-11-15
### Added
- **Clean-Room `.decomp` Provider (`MPL-2.0`), Local `<dataDir>\cache\` AOT & Tier 3 IR/JIT (`161`–`176` Tests):** Shipped `R3000A + GTE` SLEIGH `.slaspec`, local `<dataDir>\cache\` AOT with `<container>#<slice>` overlay lifting, `RyuJitBlockBackend` / `ThreadedIrBackend`, user-scope suite installer (`AllowAutoStart = false`), and 3-tier `Keybinds` drawer.
### Fixed
- **Mid-Stack `F9` Resume, Joypad `/ACK` Timing, `O(1)` Tail-Jump Trampoline & Cold AOT Pumping:** Restored mid-stack `F9` quick-loads, finite `/ACK` pulses, timer read/write sync, iterative tail-jump dispatch, `F3` strip clamping, and post-ingestion `data\gamedata` discovery.

*(Earlier `v0.1.0`–`v0.1.5` entries are archived in Git `v0.1.*` tag history and `Archive\` snapshots.)*
