# reSlate — Roadmap & Milestones

**Current Active Version:** `0.4.0` *(Public Pre-1.0 Beta — Pure Win32 Setup Wizard, `Foundation v0.6.0` + `reEngine v0.7.0`, Pure-Static Overlay Promoter, Port 1+2 Analog/Rumble, Redbook CD-DA + SPU Mixer, Unified Multi-Disc Virtual Volume, `--save-dir` Routing & CLI/Hotkey Parity)*  
**Next Target Milestone:** `0.5.0` *(Native 3D DirectX 12, Full GPU Vulkan Parity, `reEngine.Host` Cutover, Audio Filters/Jukebox, `F12` Capture Filters & Domain-Split Settings)*  
**Lifecycle State:** [`active.state`](../../active.state)  
**Last Updated:** `2026-11-29`

---

## 1. North Star Goal
Deliver the canonical, clean-room **SlateOne (`MIPS32 R3000A + GTE`) Static Recompilation Engine, `.decomp` Lifter, Player-PC Local AOT Compiler & Native RyuJIT / Shared-IR Translator** (**`reSlate`**, formerly `reStation`, repository path `Personal/reStation`) under `reEngine` (`%LOCALAPPDATA%\Programs\StreamItAll\reEngine\engines\reSlate\v<Ver>\` + immutable downstream SDK drops) — **strictly a native static recompilation stack, never a generic compatibility interpreter**:
1. **`v0.4.0` Core Engine & Media Completion *(Shipped `2026-11-29`)*:** Graduated `--jit-bringup` traces into `100%` static C# overlays (`PureStaticOverlayPromoter`, `isPureStaticReady == true`), unlocked Port 1+2 analog sticks (`0x73`) & dual-motor rumble (`0x42–0x4D`), shipped multi-track `.cue` Redbook CD-DA + `PsxSpu.Mixer`, upgraded multi-disc handling to a **Unified Multi-Disc Virtual Volume** (`0` swap prompts + `"DISC"` `"RSTX"` chunk), wired `--save-dir` end-to-end, migrated the Setup Wizard to pure Win32 (`0` Release WinForms), and added `--open` / `--demo-cart` / `F11` / `F12` CLI/hotkey parity.
2. **`v0.5.0`–`v0.7.0` Path to Windows Desktop Gold (`win-x64`):**
   - **`v0.5.0` *(Next)*:** Add a full native 3D **DirectX 12 (`"directx"`)** rasterizer + native GPU **Vulkan** rasterization parity, retire interim `reSlate.Player` host scaffolding onto `reEngine.Host`, add JIT ON/OFF toggle, RAM media preload, Fast Boot splash skip, crash-recovery Safe Mode, VRR/`21:9` Ultrawide/HUD anchoring/24-bit color/Presentation Filters/clean-filtered `F12`, Dedicated Audio LP/HP filters + SPU Jukebox, Form1 fast data load (`xaDrops == 0`), live `SDL_GetAudioStreamQueued` telemetry, and domain-split settings migration.
   - **`v0.6.0`:** Certify **Standalone Raw-Media Tier 3 JIT Boot** (booting arbitrary SlateOne discs best-effort via native Tier 3 RyuJIT / Zero-RWX IR without `.recomp` or AOT for day-1 research/bring-up, failing closed under `staticAotOnly` with zero silent interpreter fallback), move onto **`reEngine.Host` `10-Rail` controller-navigable overlay + `Quit Game`**, Dynamic Device Prompts, accessibility/focus toggles, canonical `isLookYInverted`, Save/Password Vaults, **Quick-Save 1-Step Undo** with full `.mcr` + RAM coherence, and the **8-file Dual-Installer (`Online Setup` + `Offline Setup` + `Portable.zip`)**.
   - **`v0.7.0`:** Wire SlateOne extractors & hooks for `assets.catalog.json`, Asset Dumper Wizard, deterministic `hd_recipe.json`/`subtitle_recipe.json`, `.re*` live Hot-Reload, Bundled Manual/Notebook/Tracker (`tracker.layout.json`), **Built-In SlateOne Research Tools** (`RAM/Hex`, `VRAM/CLUT`, `SPU/CD-XA Solo`, `Exec/Overlay Profiler`), Opt-In Release Runtime Control API (`127.0.0.1` Bearer + `Host`/`Origin` `403`, completely separate from Release `--automation-port` `ExitCode = 2`), Clean-Capture exclusion, and Add-to-Steam readiness.
3. **`v1.0.0` Windows Desktop Going Gold (`win-x64` — Symmetric `2+` Lockstep):** Lock the `1.x` public ABI (`"0.1.x"`–`"0.7.x"` cartridge backward compat preserved), validate all **4 mandatory Windows production backends (`opengl`, `vulkan`, `directx`, `parallelCpu`)** plus `software` parity oracle, Standalone Raw-Media JIT boot, 8-file Dual-Installer + conditional SignPath CI, and achieve **Confirmed Gold (`isPureStaticReady == true` & `isHumanPlaytestSignedOff == true`)** across **`>= 2` downstream SlateOne `.recomp` titles** — targeting **`CrownDepths-ForsakenIsle-SlateOne-02-Recomp` (`SLUS-00158`)** and **`MeadowValley-BackToEarth-SlateOne-04-Recomp` (`SLUS-01115`)**.
4. **Loose Horizon Beyond `v1.0.0` (`v1.1.0–v5.0.0` Major Version Summits):** Advance through **`v2.0.0`** (10-Platform Cross-Platform + `Metal` + `W^X` Zero-RWX + `reEngine` Hub + Quick-Resume + Committed Tick-End Achievements), **`v3.0.0`** (Replayability & Creator Suite: compact Rewind ring buffer, Photo Mode, `.reTas`, Cheats, Speedrun, Host Frame Gen), **`v4.0.0`** (Remix Engine: Soft Patching `IPS`/`BPS`/`UPS`/`xdelta` + `.reMod` Hook SDK + Randomizer), and **`v5.0.0`** (Connected Summit: deterministic Rollback Netplay & Co-Op/Multiworld hooks) — with every major summit requiring **`>= 2`** verified downstream titles.
5. **Governance & Zero-Asset CI:** Schema keys for each milestone must be registered before its plan lock, automated CI runs strictly on zero-asset synthetic fixtures (`data\rom\` stays local and gitignored), and major/minor bumps follow maintainer approval (`active.state`).

---

## 2. Active In-Dev Milestone (`0.5.0` — Native 3D DirectX 12, Full GPU Vulkan Parity & `reEngine.Host` Cutover)
*(Requires upstream `reEngine.Host` GPU surface callbacks, snapshot readback synchronization, custom overlay coexistence, and `IHostSessionControl.TryRumble`. Pre-plan schema lock required for `videoFilterMode`.)*
- [ ] **Native 3D DirectX 12 (`"directx"`) & Full GPU Vulkan Parity:** Implement hardware DirectX 12 3D rasterization (`D3d12Bindings.cs`, `D3d12RenderBackend*.cs` — HLSL shaders, `R16_UINT` VRAM/UAV barriers, two-pass STP, `GP0(E6h)`, PGXP, Hor+ `16:9`/`21:9`, `hdpacks\`, `GP0(C0h)` readback) AND upgrade `VulkanRenderBackend` to full native GPU shader/render-pass rasterization parity with `OpenGL 3.3`.
- [ ] **Retire Interim `reSlate.Player` Host Shell onto `reEngine.Host`:** Consolidate windowing/surface scaffolding onto `IHostGpuSurfaceCallbacks` + `UseCustomOverlayLayer`, and add `isJitEnabled` toggle, `shouldPreloadMediaToRam`, `isFastBootEnabled` HLE splash skip, and `booting.sentinel` Safe Mode recovery.
- [ ] **Display, VRR, `21:9` Ultrawide, Filters & Dedicated Audio Jukebox:** Wire monitor/background FPS/late-latch VRR pacing, `horPlus21By9`, `hudAnchorMode`, 24-bit/dithering/presentation filters (`xbrz`, `ntscComposite`, `crtAperture`), clean/filtered `F12` capture, `IPsxAudioCategoryTarget` LP/HP filters + SPU Sound Test/Jukebox, Form1-only `shouldFastLoadData` (`xaDrops == 0`), and live `SDL_GetAudioStreamQueued` `audioFillPct` telemetry.
- [ ] **Domain-Split Settings Migration & 4-Backend Stage 2 E2E:** Expire the `v0.3.1–v0.4.x` single-file `settings.json` compatibility exception onto domain-split `settings.video.json` and `settings.audio.json` via atomic `.bak` migration (`0.1.x–0.4.x` import preserved) and verify full 4-backend Stage 2 Sandbox E2E.

---

## 3. Upcoming Milestones (`v0.6.0` $\rightarrow$ `v1.0.0` Desktop Gold $\rightarrow$ `v2.0.0–v5.0.0` Horizon)

```mermaid
flowchart LR
    V040["v0.4.0 (Shipped Beta)\nWin32 Setup + Pure-Static + Analog/Rumble + CD-DA + Multi-Disc"] --> V050["v0.5.0 (Next)\nNative 3D DX12 & GPU Vulkan + reEngine.Host Cutover + Domain Settings"]
    V050 --> V060["v0.6.0\nRaw-Media JIT + 10-Rail UI/Vaults/1-Step Undo + 8-File Dual-Installer"]
    V060 --> V070["v0.7.0\nCatalog/Dumper/Recipes/.re* Hot-Reload + SlateOne Research Tools & API"]
    V070 --> V100["v1.0.0 (DESKTOP GOLD win-x64)\n4 GPU/CPU Backends + Raw JIT + 2+ Confirmed Gold"]
    V100 --> V110["v1.1.0–v1.4.0\nLinux/macOS(Metal)/Deck, Mobile W^X, WASM & Console HALs"]
    V110 --> V200["v2.0.0 (CROSS-PLATFORM & HUB)\n10 Targets + Quick-Resume + Tick-End Achievements"]
    V200 --> V300["v3.0.0 (CREATOR SUITE)\nRewind + Photo Mode + .reTas + Cheats/Speedrun"]
    V300 --> V400["v4.0.0 (REMIX ENGINE)\nSoft Patching + .reMod SDK + Randomizer Hooks"]
    V400 --> V500["v5.0.0 (CONNECTED SUMMIT)\nDeterministic Rollback Netplay & Multiworld"]
```

### `v0.6.0` — Standalone Raw-Media Tier 3 JIT Boot, 10-Rail UX, Vaults, Quick-Save 1-Step Undo & 8-File Dual-Installer
- [ ] **Standalone Raw-Media Tier 3 JIT Boot:** Bootstrap arbitrary SlateOne disc images (`--disc <media>` without `.recomp`/AOT) via `SYSTEM.CNF` + transient serial/hash isolation + `InitPAD`/`FlushCache`/`LoadExec`/`libmcx` under Tier 3 RyuJIT / Zero-RWX IR (`staticAotOnly` fails closed cleanly; silent interpreter stays forbidden).
- [ ] **10-Rail Menu, Prompts, Accessibility & Vaults/1-Step Undo:** Retire interim `SlideOverSettingsDrawer` onto `reEngine.Host`'s **10-Rail Two-Column Controller Menu + `Quit Game`**, dynamic `promptGlyphMode` device prompts, focus/background-gamepad isolation, extended analog/gyro/turbo tuning, canonical `isLookYInverted` migration, `profileId` Save/Password Vaults, and **Quick-Save 1-Step Undo** (`128 KB` `.mcr` + `ToT[10]` coherence).
- [ ] **8-File Dual-Installer Packaging (`Online` + `Offline` + `Portable.zip`):** Upgrade build/CI scripts for compact Online Setup + full Offline Setup + `Portable.zip` with sorted `SHA256SUMS.txt` and `127.0.0.1` loopback HTTP + tampered-hash negative E2E checks.

### `v0.7.0` — Clean-Room Asset Catalog, Recipes, `.re*` Hot-Reload & Built-In SlateOne Research / Runtime API
- [ ] **Clean-Room Asset Extractors, Recipes & Live `.re*` Hot-Reload:** Extend `PsxAssetExtractors` with `XA` `.wav` and `STR`/`MDEC` metadata -> complete `assets.catalog.json`, 1-click Asset Dumper, deterministic local `hd_recipe.json` & `subtitle_recipe.json`, atomic VBlank hot-reload across `.reTexture`/`.reAudio`/`.reFont`/`.reLang`/`.reSub`/`.reMod` packs, and Bundled Manual / `tracker.layout.json` hooks.
- [ ] **Built-In SlateOne Research Tools, Runtime Control API & Clean-Capture:** Ship Release-clean `ResearchInspector` (`RAM/Hex`, `VRAM/CLUT/Texture-Page`, `SPU/CD-XA Solo`, `CPU/Overlay Profiler`, active in Raw-Media JIT sessions) strictly separated from `#if DEBUG` automation, integrate opt-in loopback `HostRuntimeApiServer` (keeping Release `--automation-port` fail-closed at `ExitCode = 2`), add `Clean-Capture` UI exclusion, and wire Add-to-Steam readiness.

### `v1.0.0` — Windows Desktop Going Gold (`win-x64` — Symmetric `2+` Lockstep)
- [ ] **Cornerstone Goal:** Certify `reSlate v1.0.0` (`win-x64`) alongside `reEngine v1.0.0` (`compatibleEngineTrack: "1.x"`, preserving `"0.1.x"`–`"0.7.x"` & `reStation.{Contracts,Core}` ABI), passing 4-backend hardware/CPU parity (`opengl`, native GPU `vulkan`, native 3D `directx`, bit-exact `parallelCpu` + `software` oracle), Standalone Raw-Media Tier 3 JIT Boot, 8-file Dual-Installer verification (local Authenticode + SignPath CI), 4-drive Stage 2 Sandbox E2E, and **Symmetric `>= 2` Downstream `v1.0.0` Confirmed Gold Titles (`isPureStaticReady == true` & `isHumanPlaytestSignedOff == true`)** — led by `CrownDepths-ForsakenIsle-SlateOne-02-Recomp` (`SLUS-00158`) and `MeadowValley-BackToEarth-SlateOne-04-Recomp` (`SLUS-01115`).

### Post-1.0 Loose Major Horizon (`v1.1.0–v5.0.0` — Anchor Roadmap)
*(Every Major Summit `v2.0.0`–`v5.0.0` requires `>= 2` verified downstream titles.)*
- **`v1.1.0`–`v1.4.0` $\rightarrow$ `v2.0.0` (Cross-Platform 10-Target Summit, `Metal` & First-Party Achievements):** `linux-x64`, `osx-arm64` (`Metal` / `MoltenVK`), `steamos-deck`, `linux-bionic-arm64`, `ios-arm64` Zero-RWX, `browser-wasm` OPFS, static console HALs, Quick-Resume, committed tick-end `IRecompAchievementProvider` (zero third-party network calls), Hub Pack Feed & Opt-In Discord Rich Presence.
- **`v3.0.0` (Replayability & Creator Suite):** Compact `4 KB` dirty-page XOR/LZ4 `StateRingBuffer` VBlank Rewind, GTE Photo Mode / Free-Cam, deterministic `.reTas` input movies, classic Cheats, IGT/RTA Speedrun hooks, Clip Buffer, and Host Frame Gen cues.
- **`v4.0.0` (Remix Engine):** Verified base-disc Soft Patching (`IPS`/`BPS`/`UPS`/`xdelta`) keyed by `(baseSha256, patchSha256)` AOT+JIT caches, multi-patch `AddFramePatch` / `.reMod` Hook SDK, and Native Randomizer contracts.
- **`v5.0.0` (Connected Summit):** Sub-millisecond deterministic `StateRingBuffer` snapshot/restore + desync checksums powering LAN/online Rollback Netplay and Co-Op/Multiworld hooks.

---

## 4. Completed Milestones
- [x] **`0.4.0` (`2026-11-29`):** Upgraded SDK lockstep (`Foundation v0.6.0` + `reEngine v0.7.0`), migrated `reStation.Installer` to pure Win32 (`0` Release WinForms, `-56.1%` install / `-80.4%` uninstall), shipped `PureStaticOverlayPromoter` (`--promote-profile`, `--require-pure-static`, `PsxCpu.EvaluatePureStaticReadiness()`), unlocked Port 1+2 dual-analog sticks (`0x42–0x4D`, `0x73`) & throttled `Sdl3GamepadProvider` rumble, added multi-track Redbook CD-DA + `PsxSpu.Mixer.cs` (`-91.9%` SPU enqueue / `-97.1%` CD-DA tick, `xaDrops == 0`), shipped Unified Multi-Disc Virtual Volume (`.m3u` zero-prompt switching + `"DISC"` `"RSTX"` chunk + `Disc X/N` HUD telemetry), wired `--save-dir` routing, and added `--open` / `--demo-cart` / `--audio-driver` / `--overscan` / `--fullscreen` / `F11` / `F12` parity. ([Notes](../../CHANGELOG.md#040---2026-11-29))
- [x] **`0.3.3` (`2026-11-28`):** Added UI-pumped cold archive ingestion (`< 5s` with `Esc` cancel), pre-1.0 UI version visibility, safe `.mcr` orphaned nameless block `.bak-<timestamp>` backup & reclaim, zero-alloc `ParallelBandRasterizer` spans, stream-hashed ISO-9660 extraction, `$O(1)` range-read `PlayerMediaResolver`, cached `PsxSpu` scales, stripped Release crash-dump helpers, GitHub CI/Pages/Community templates, and `CHARTER.md`. ([Notes](../../CHANGELOG.md#033---2026-11-28))
- [x] **`0.3.0`–`0.3.2` (`2026-11-18`–`2026-11-23`):** Launched `reSlate` Public Beta (`reStation.{Contracts,Core}` ABI preserved), live Tier 3 RyuJIT & Zero-RWX IR, unified `SIO0 0x81` + BIOS `A0:0x1A` `strncpy` + `libmcrd` `.mcr` persistence, `MPL-2.0` `D4_CleanSource` 6-tell/`-Wall` gate, hardware `Vulkan` (`R16UI`) + deterministic `ParallelCpu` (`100%` SHA-256 bit-exact @ `1x`), `SubTickInterpolationSdk` + `<dataDir>\hdpacks\`, `5` Aspect Modes + Overscan, `F6`/`F7` QoL, `TryWaitForVBlankCounter`, $O(1)$ `ContainerOffsetBytes`, and framework-dependent `SharedLibs` Compiler SDK. ([Notes](../../CHANGELOG.md#032---2026-11-23))
- [x] **`0.2.0`–`0.2.8` (`2026-11-15`–`2026-11-16`):** Shipped clean-room `MPL-2.0` `.decomp` (`r3000a_gte.slaspec`), player-PC `<dataDir>\cache\` AOT with `<container>#<slice>` overlays, per-user suite installer, 3-tier rebindable `Keybinds` + `ControlOptions`, unstretched Hor+ `16:9` side wings, decoupled `60 Hz` VBlank/SPU pacing, and `IRecompQuickSaveProvider`. ([Notes](../../CHANGELOG.md#028---2026-11-16))
- [x] **`0.1.0`–`0.1.5` (`2026-11-13`–`2026-11-14`):** Shipped modular `R3000A` CPU, GTE, MDEC, 2x CD-ROM, SPU/XA mixer, `OpenGL 3.3` + `Software`, ZIP `.recomp` cartridges, and 3-tier input. *(See Git `v0.1.x` tag history.)*

---

## 5. Icebox
- **Silent Generic Compatibility Interpreter Emulation (Permanent Non-Goal):** `reSlate` never executes retail games on an un-lifted compatibility interpreter (`PsxInterpreter` stays strictly quarantined behind `--execution-tier interpreterOracle`). *(Arbitrary unresearched raw-disc research boots in `v0.6.0` run strictly through native Tier 3 RyuJIT / Zero-RWX IR and fail closed under `staticAotOnly`.)*
- **Vendor BIOS ROMs:** Zero copyrighted firmware dumps (`reSlate` stays 100% clean-room HLE).
- **Niche Hardware Beyond Dual Analog Gamepads:** 8-player multitaps, lightguns, mouse peripherals, external LCD memory docks, and serial link cables stay outside `v1.0.0` (while keeping Port 1+2 analog/rumble in `v0.4.0` and host multi-port bindings compatible).
- **In-Player Library Browser:** Owned exclusively by `reEngine`; `reSlate.Player` remains a lean single-session host.
- **Standalone Native Ports:** Live outside `reSlate` and `reEngine` as completely independent native applications without `R3000A` runtime layers.
