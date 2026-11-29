# reSlate — User Guide

> **Release Status:** **Beta (Pre-1.0 — `v0.4.0` `reSlate` Public Beta)**. All `0.x` releases are Beta pre-releases (`--prerelease`) until `v1.0.0` Desktop General Availability. Pre-1.0 builds display their active `v<Version>` string in the `F1` Settings header, the `F3` HUD, and an unobtrusive main-UI indicator.

> **Note:** Clean-room SlateOne (`MIPS32 R3000A`) runtime, local Ahead-of-Time (AOT) compiler, and static recompilation engine (**never an emulator**). Users provide their own legally owned disc media or executables. Zero copyrighted vendor BIOS files, retail ROMs, disc images, save states, or pre-generated game binaries are bundled or distributed.

---

## 1. What `reSlate` Is & Who It Is For

`reSlate` (formerly `reStation`) is the `SlateOne` (`R3000A` + `GTE`) static recompilation engine inside the `reEngine` desktop suite. It lets players run verified `.recomp` game packages on Windows using an automatic local AOT compiler (`data\cache\`) with pure-static overlay promotion (`PureStaticOverlayPromoter`), live Tier 3 native RyuJIT / Zero-RWX Shared-IR dispatch for unlifted code (`PsxInterpreter` is strictly quarantined to `--execution-tier interpreterOracle`), **four live swappable render backends** (`OpenGL 3.3`, hardware `Vulkan`, deterministic `Parallel CPU`, and `Software CPU`), **Port 1+2 dual-analog sticks and haptic rumble**, **multi-track Redbook CD-DA audio** with lockstep SPU mixing, **Unified Multi-Disc Virtual Volumes** (`.m3u` zero-prompt disc switching), `--save-dir` routing, `> 60 Hz` sub-tick enhancement hooks, clean-room `<dataDir>\hdpacks\` PNG texture overrides, Aspect Ratio modes & Overscan cropping, **Fast-Forward (`F6`)**, **Cutscene Skip (`F7`)**, **Fullscreen (`F11`/`Alt+Enter`)**, **PNG Screenshots (`F12`)**, and instant `F5`/`F9` save states — while giving reverse-engineering teams an offline clean-room `.decomp` pipeline (`reSlate.Decomp.dll`).

---

## 2. Install, Upgrade & Uninstall

### Canonical Install Layout
`reSlate v0.4.0` installs per-user under `reEngine` via a pure Win32 setup wizard (requiring **no administrator elevation**, including the required `.ready` discovery marker and `suiteId: "reEngine"` v2 manifest, and never auto-starting in the background):

- **Engine Binary Root:** `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\engines\reSlate\v0.4.0\` (`reSlate.exe`, `.ready`, `engine.manifest.json`, `settings.example.json`)
- **Application Binaries (`app\`):** `reSlate.Player.exe`, `reSlate.Compiler.exe`, `reSlate.Decomp.dll`, `reStation.Contracts.dll`, `reStation.Core.dll`, `reEngine.Core.dll`, `reEngine.Host.dll`, `SDL3.dll`, `7z.exe`, `7z.dll`, `LICENSE`, `LICENSE-7ZIP.txt`
- **User Data & Local AOT Cache (`data\`):** `rom\`, `cache\`, `gamedata\` (`disc_volume.json` + `disc_<idx>\` for multi-disc sets), `hdpacks\` (clean-room PNG overrides), `saves\` (`.rst1` quick-saves), `memcards\` (Slot 1+2 `.mcr` cards), `screenshots\` (`F12` PNGs), `config\settings.json`, `settings.controls.json`
- **Logs (`logs\`):** `runtime.log`, `installer.log`, `crashes\`

### Installation Profiles (`--profile`)
- **Lightweight (Default for Players):** Installs the slim `reSlate` player, local AOT compilation runtime, and `reEngine` launcher integration. Does not require an offline decompiler toolchain.
- **Full (Developers & `.decomp` Creators):** Includes `Lightweight` capabilities plus integration for an offline Ghidra + OpenJDK toolchain placed alongside `reEngine` (`toolchain\`).

### Installer & Portable Options
- **Signed Setup EXE (`reSlate-Setup-v0.4.0-win-x64.exe`):** Pure Win32 interactive wizard or silent CLI installer (`--install-dir <path>`, `--reengine-dir <path>`, `--profile Lightweight|Full`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--uninstall`). Automatically detects existing `reSlate`/`reEngine`/`reStation` install folders and saved `installProfile` preferences on upgrade without double-nesting `\StreamItAll\` or mistaking a populated `reEngine` folder for a direct engine leaf.
- **Portable Bundle (`reSlate-v0.4.0-win-x64-Portable.zip`):** Self-contained portable archive (staged binaries, `.ready`, licenses, and sanitized documentation — zero setup EXE inside) for side-by-side manual extraction. Requires the .NET 8.0 Desktop Runtime on the host PC.

---

## 3. First-Run Media Gate, Multi-Disc Volumes & Local AOT

1. **Choose `reEngine` Location & Profile:** Confirm your prefilled existing `reEngine` / `reSlate` install folders and saved profile (or pick `Lightweight` / `Full` and a custom target folder) in the setup wizard.
2. **Legacy Upgrade & Settings Migration:** Existing `0.1.x`–`0.4.x` modules (`reStation`) remain compatible via bidirectional `reSlate` / `reStation` alias resolution and preserved `reStation.{Contracts,Core}` ABI. When loading an older configuration, `<dataDir>\settings.json` migrates non-destructively to `<dataDir>\config\settings.json` (retaining `.bak`), legacy `isWidescreen16By9: true` upgrades automatically to `aspectRatioMode: "horPlus16By9"`, and legacy `<dataDir>\saves\memcard_*.mcr` files copy non-destructively into `<dataDir>\memcards\`.
3. **Media Gate, `.m3u` Multi-Disc Volumes & Cold AOT (`data\cache\`):** Place your verified `SlateOne` disc image (`.bin`/`.cue`/`.chd`/`.iso`/`.m3u`/`.7z`/`.zip`) inside `<InstallDir>\data\rom\`, pass it with `--open <path>` / `--disc <path>`, or try `--demo-cart` for a clean-room synthetic bring-up test. For multi-disc titles, supply an `.m3u` playlist listing your disc sheets in order: `reSlate` pre-indexes all discs into `<dataDir>\gamedata\disc_<idx>\` (`disc_volume.json`) and switches discs automatically during gameplay with zero swap prompts while storing the active disc in `"DISC"` quick-save chunks. Interactive launches pump live progress in the Media Gate (`Esc` or window close cancels cleanly) while `reSlate.Compiler.exe` builds `<Game>.Generated.dll` locally under `<InstallDir>\data\cache\`.
4. **Pure-Static Promotion (`reSlate.Compiler`):** Module authors can pass `--promote-profile <bringup.profile.json>` and `--require-pure-static` to `reSlate.Compiler.exe` to fold discovered bring-up traces and indirect jumps into epoch/hash-guarded static overlay chunks certified via `staticAotOnly`.

---

## 4. Screen-by-Screen & In-Game Drawer Tour

Press **`F1`** (or pass `--open-settings` / click **Settings (F1)** in the top-right corner) at any time during play to open the slide-over configuration drawer without losing your session:

### Video Tab
- **Render Backend (`OpenGL 3.3` / `Vulkan` / `Parallel CPU` / `Software CPU`):** Switch renderers live at frame boundaries with full `1x` VRAM preservation:
  - **`OpenGL 3.3`:** Default hardware GPU pipeline with pooled command queues and inter-VBlank presentation.
  - **`Vulkan`:** Hardware Vulkan `R16_UINT` `1024x512` VRAM pipeline (`VulkanPresenter` swapchain compositing) with `1x`–`8x` PGXP and automatic driver fallback banner if no Vulkan ICD is present.
  - **`Parallel CPU`:** Multi-core `16px`-band deterministic CPU rasterizer (`100%` SHA-256 bit-exact with `Software CPU` at `1x` while scaling across CPU cores).
  - **`Software CPU`:** Single-threaded reference software rasterizer and safe automatic fallback.
- **Render Scale (`1x` / `2x` / `4x` / `8x`):** Adjust internal rendering resolution across all four backends.
- **Framerate Mode & Target FPS (`Original (60/30)` / `Enhanced FPS` · `30`, `60`, `120`, `144`, `240`, `Max`):** Hardware VBlank and SPU/CD-DA audio remain locked at `60.0 Hz` (`44.1 kHz`) so music and voice audio never drift or stutter, while the **`F3`** HUD displays your actual presented swap rate. `Original (60/30)` + `Target FPS: 30` decimates display swaps cleanly to `~30.0 FPS`; choosing `Enhanced FPS` (`120`–`Max`) with **`VSync (Caps to Monitor Hz)`** off activates smooth inter-VBlank presentation and `ISubTickFrameHook` sub-tick interpolation when supported by the module.
- **HD Texture Packs (`On / Off`):** Loads clean-room PNG replacements from `<InstallDir>\data\hdpacks\` without modifying canonical `1x` VRAM (`GP0(C0h)` readbacks and QuickSaves stay portable). Place PNG files either directly as `<clutSha256Hex>_<rectSha256Hex>.png` or declared inside `<InstallDir>\data\hdpacks\hdpack.manifest.json`. Relative paths must stay strictly inside `hdpacks\` (`..` traversal, rooted paths, or junctions fail closed with `ExitCode = 3`).
- **Aspect Mode (`Native PAR` / `4:3` / `Square Int` / `Native Fit` / `16:9 Hor+`):** Left-click cycles through all five display framing modes; right-click resets to **`Native PAR`**. **`16:9 Hor+`** renders unstretched side wings in supported `3D` scenes while keeping `2D` HUD overlays and `24-bit` FMV cutscenes centered `4:3`.
- **Overscan Crop (`0px` / `8px` / `16px`):** Left-click cycles `0px -> 8px -> 16px` symmetric border trim (`--overscan <px|t,b,l,r>` overrides at launch; right-click resets to `0px`).
- **Toggles (`VSync (Caps to Monitor Hz)`, `PGXP Precision`, `Fullscreen`, `FPS Overlay (F3)`):** Toggle monitor-rate swap lock, PGXP sub-pixel vertex precision, borderless fullscreen (`F11` / `Alt+Enter`), and the top-edge telemetry strip (`F3`).

### Controls & Keybinds Tabs (`F1 -> Controls` / `F1 -> Keybinds`)
- **Modern WASD + Mouse & Port 1+2 Dual-Analog + Rumble:** Toggle Modern PC WASD + Mouse Look (`0.2`–`4.0` sensitivity), configure Port 1+2 controller modes (`none`, `digital`, `analogDualStick` via `--pad1-type` / `--pad2-type` or `data\config\settings.json`), and toggle dual-motor haptic rumble (`--rumble` / `--no-rumble` or `isRumbleEnabled`, muting cleanly when paused or unfocused).
- **3-Tier Rebinding (`Global 1:1`, `Game 1:1`, `Game Modern PC`):** Full Keyboard/Mouse (including Numpad, `Ins`, `Home`, `End`, `RAlt`, `WheelUp`/`WheelDown`) and Controller button/`LT`/`RT` trigger capture (`2001`–`2032`, `0` clearable via Right-Click / `Delete` / `Backspace`). Held keys ignore OS auto-repeat.

### System & Disc Tabs (`F1 -> System` / `F1 -> Disc`)
- **Audio & CD-DA Mixing:** Adjust Master Volume (`0–100%`) and Redbook CD-DA Volume (`--cdda-volume <0..1>` / `cddaVolume` in `data\config\settings.json`). Both XA-ADPCM and multi-track `.cue` Redbook CD-DA mix in lockstep ahead of Fast-Forward decimation (`xaDrops == 0`).
- **Fast-Forward (`F6`), Cutscene Skip (`F7`) & Quick Saves (`F5` / `F9`):** Toggle `2x`/`3x`/`4x` speed (`Tab` hold engages only when unbound across all active profiles), trigger opt-in `ISkipCutsceneHook` skips, or save/load `"RST1"`/`"RSTX"` slots (preserving `"MCD2"` memory cards and `"DISC"` multi-disc state).
- **Disc & Multi-Disc Telemetry (`F1 -> Disc`):** Displays the loaded module, serial, active disc label (including `Disc X/N` for multi-disc volumes), and `Change Disc Image...` / `Load .recomp Module...` pickers.

---

## 5. Everyday Hotkeys & Useful CLI Flags

| Shortcut | Action |
| :--- | :--- |
| **`F1`** | Open / close the Slide-Over Settings Drawer |
| **`F3`** | Toggle the top-edge FPS, Fast-Forward, Disc & renderer telemetry strip |
| **`F5`** | Queue Quick-Save at the next VBlank edge (`saves\`, including `"MCD2"` + `"DISC"` state) |
| **`F6`** | Toggle audio-safe Fast-Forward (`2x`/`3x`/`4x`; `Tab` hold works only when unbound in all active profiles) |
| **`F7`** | Request opt-in Cutscene Skip (when supported by the loaded module) |
| **`F9`** | Queue Quick-Load at VBlank (automatically restoring active multi-disc selection without prompting) |
| **`F11` / `Alt + Enter`** | Toggle borderless fullscreen |
| **`F12`** | Capture a PNG screenshot into `<dataDir>\screenshots\` |
| **`Esc`** | Close active capture/drawer/game menu, cancel cold archive unpack, or release captured mouse cursor |

### Useful CLI Options (`reSlate.exe`)
- `<path>` / `--open <path>` / `--module <path>` / `--disc <path>` / `--rom <path>` / `--demo-cart` — Open a `.recomp` module, disc image, `.m3u` multi-disc playlist, or the clean-room synthetic demo cart.
- `--backend <opengl|vulkan|parallelCpu|software>` & `--require-backend [<id>]` — Choose active renderer or require initialization without fallback (`ExitCode = 6`).
- `--scale <1|2|4|8>`, `--aspect-mode <mode>`, `--overscan <px|t,b,l,r>`, `--fullscreen` / `--window` — Override video scale, aspect framing, overscan trim, and initial window state.
- `--hd-packs [on|off]`, `--fast-forward [on|off]`, `--fps-mode <original|enhanced>`, `--target-fps <n|unlocked>`, `--vsync [on|off]` / `--no-vsync` — Configure HD overrides, Fast-Forward, and pacing.
- `--audio-driver <auto|sdl3|null>`, `--cdda-volume <0..1>`, `--rumble [on|off]` / `--no-rumble`, `--pad1-type <mode>`, `--pad2-type <mode>` — Select audio driver (`null` for headless runs), CD-DA mixing volume, Port 1+2 controller types, and rumble haptics.
- `--save-dir <dir>` / `--data-dir <dir>` / `--config <path>` / `--log-dir <dir>` — Redirect writable saves/`.mcr` cards, data cache, config, and logs under strict path containment.
- `--doctor` — Print active paths, execution tier, runtime tools, and live probe status for all GPU/CPU backends.

### Memory Cards (`memcards\` & `--save-dir`)
- In-game saves made through hardware `SIO0` or BIOS memory-card calls persist automatically to per-module 128 KB `.mcr` files for **Slot 1** and **Slot 2** under `<saveDir>\memcards\` (or `<dataDir>\memcards\` when `--save-dir` is omitted). Handheld dock probes (`0x58..0x5F`) receive an explicit NACK so save screens complete immediately.
- When mounting an existing `.mcr`, `reSlate` scans directory blocks `1..15` for strictly orphaned nameless block chains, writes an atomic `<mcrPath>.bak-<timestamp>` backup before reclaiming orphaned blocks, and recovers free save slots safely.

---

## 6. Troubleshooting & FAQ

- **Run Self-Diagnostics (`--doctor`):** Run `reSlate.exe --doctor` from a terminal to print active paths (`data\config\settings.json`, `logs\`), execution tier, `SDL3.dll` / `7z.exe` / compiler availability, and live `OpenGL`, `Vulkan`, `DirectX12`, `ParallelCpu`, and `Software` probe diagnostics.
- **"`--require-backend` could not initialize" (`ExitCode = 6`):** Either your GPU driver/ICD does not support the requested backend, `--backend` conflicts with `--require-backend`, or you passed `--tray-only` alongside a windowed backend (`opengl`, `vulkan`, or `parallelCpu`).
- **"Fail-Closed Path Containment Violation" (`ExitCode = 3`):** A path inside `--data-dir`, `--save-dir`, `--config`, `--log-dir`, `.m3u` media ingestion, or `<dataDir>\hdpacks\hdpack.manifest.json` attempted `..` traversal, pointed outside its root, or used a directory junction/reparse point.
- **"Automation loopback (`--automation-port`) is disabled in Release builds" (`ExitCode = 2`):** Public `Release` binaries exclude automation hooks completely by design.
- **Cache rebuild after engine update:** Each `<Game>.Generated.dll` under `data\cache\` is keyed by module ID, media SHA-256, and engine version (`v0.4.0`), so stale caches from older versions rebuild cleanly.

---

## 7. Releases, Community Channels & Glossary

- **Beta Release Distribution (`v0.4.0` Public Beta):**
  - **GitHub Releases (`--prerelease` Beta):** Official 7-file package containing signed pure Win32 `reSlate-Setup-v0.4.0-win-x64.exe`, standalone `reSlate-v0.4.0-win-x64-Portable.zip`, `.7z` archive, `SHA256SUMS.txt`, and sanitized docs ([GitHub Releases](https://github.com/StreamItAllGit/reSlate/releases)).
  - **Discord Dev Updates:** Automated release announcements and community build notes.
- **Clean-Room `.decomp` Package:** Shareable clean-room decompilation metadata, offline Ghidra recipe scripts, and C/asset normalization descriptors containing zero copyrighted retail game media.
- **Local AOT Cache (`data\cache\`):** Player-PC generated native assembly synthesized strictly locally from your own verified `data\rom\` media and clean-room recipe.

---

## 8. License & Legal

- **Project License:** `reSlate` source code and shipped assemblies are licensed under the **Mozilla Public License 2.0 (`MPL-2.0`)** (`app\LICENSE`). Embedded container extraction helpers (`7z.exe` / `7z.dll`) are licensed under `LGPL-2.1+` (`LICENSE-7ZIP.txt`).
- **Clean-Room & Non-Affiliation Disclaimer:** `reSlate` distributes zero copyrighted game assets, PlayStation (`PS1`) BIOS ROMs, or Sony proprietary code. End users provide their own legally obtained disc media for use with clean-room `.recomp` modules. *PlayStation*, *PS1*, *DualShock*, and *PocketStation* are registered trademarks of Sony Interactive Entertainment Inc.; `reSlate` is an independent clean-room project with zero affiliation or endorsement.
