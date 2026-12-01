# Platform & SDK Design Document: reStation

- **Design Profile:** `PLATFORM_SDK_ENGINE` (`ENGINE`)
- **Current Shipped Baseline:** `v0.4.0` (`Implemented`)
- **Active Target Horizon:** `v0.5.0` (`Locked for v0.5.0`)
- **Charter & Roadmap Anchors:** [CHARTER.md](CHARTER.md) · [ROADMAP.md](../../ROADMAP.md) · [ARCHITECTURE.md](ARCHITECTURE.md)

---

## 1. Product Vision & Core Capabilities

**Clean-room SlateOne (MIPS32 R3000A) static recompilation engine and local AOT compiler — never an emulator.** It turns shareable `.recomp` cartridges and your own legally dumped disc media into locally compiled native `.NET 8.0` assemblies with hardware rendering, enhancement hooks, and persistent Slot 1+2 `.mcr` saves.

### Shipped & Scoped Capability Pillars
- **Pure-Static Overlay Promoter (`PureStaticOverlayPromoter`):** Promotes `bringup.profile.json` trace entries and indirect-jump targets into epoch/hash-guarded `IOverlayRecompModule` C# chunks (`--promote-profile <path>`, `--require-pure-static`), with `PsxCpu.EvaluatePureStaticReadiness()` certifying `isPureStaticReady` under `staticAotOnly`.
- **Port 1+2 Dual-Analog & Rumble Gamepads:** Lifts the Port 2 disconnect NACK (`padPort1Type`, `padPort2Type`), implements full `0x42–0x4D` / `0x73` dual-analog and dual-motor haptic command handling in `PsxJoypadPort`, and drives throttled Port 1+2 rumble via `Sdl3GamepadProvider` (`--rumble` / `--no-rumble`).
- **Multi-Track Redbook CD-DA & Lockstep SPU Mixer:** Parses multi-track `.cue`/`.bin`/`.chd` tables (`CueTrackTableParser`), implements `CdlPlay`, `CdlPause`, `CdlGetTN`, `CdlGetTD`, and track-relative `CdlGetlocP`, and mixes `75 Hz` PCM stereo into `PsxSpu.Mixer` (`--cdda-volume <0..1>`) ahead of Fast-Forward decimation (`xaDrops == 0`).
- **Unified Multi-Disc Virtual Volumes & `--save-dir` Routing:** Pre-indexes `.m3u` playlists and multi-disc sets into `<dataDir>\gamedata\disc_<idx>\` (`disc_volume.json`) for zero-prompt disc transitions, embeds `"DISC"` state inside `"RSTX"` quick-saves, surfaces passive `Disc X/N` HUD telemetry, and routes `.mcr` memory cards + quick-saves cleanly through `--save-dir`.
- **4 Live Render Backends (`OpenGL 3.3`, `Vulkan`, `ParallelCpu`, `Software CPU`):** Frame-boundary hot-swapping across hardware `Vulkan` (`VK_FORMAT_R16_UINT` `1024x512` `VkImage` + `VulkanPresenter`), zero-allocation deterministic `16px`-band `ParallelCpu` (`100%` SHA-256 bit-exact to `Software` at `1x`), `OpenGL 3.3 Core`, and `Software CPU`, with `GP0(E6h)` mask bits, `1x`–`8x` PGXP, `--require-backend` (`ExitCode = 6`), and `--doctor` diagnostics.
- **Enhancement SDK, QoL, CLI Parity & Pure Win32 Setup:** Supports `ISubTickFrameHook` (`> 60 Hz` / `Max`), path-contained `<dataDir>\hdpacks\` PNG overrides (`ExitCode = 3`), `5` aspect modes, `0–16px` overscan (`--overscan`), `F6` Fast-Forward, `F7` Cutscene Skip, `--open` / `--demo-cart` / `--audio-driver` / `--fullscreen` / `--window`, `F11`/`Alt+Enter` fullscreen, `F12` PNG screenshots, responsive UI-pumped cold archive ingestion (`< 5s` with `Esc` cancel), safe orphaned `.mcr` block reclaim, and a pure Win32 Setup Wizard with zero Release WinForms or automation code (`ExitCode = 2`).

---

## 2. Consumer Mental Model, Public Seams & Compatibility

- **Thin Host + Composable Contracts:** Exposes cohesive, strongly typed interfaces and shared runtime primitives so downstream applications avoid duplicating logging, persistence, UI shell, or installer plumbing.
- **Backward-Compatible Evolution:** Additive non-breaking minor/patch releases publish immutable versioned drops under `_SharedLibs/` while keeping consumer tests deterministic.
- **Containment by Construction:** Enforces explicit `--data-dir`, `--config`, `--log-dir`, and sandbox environment overrides across every consumer boundary.

---

## 3. Data, Configuration & Failure-Mode Contracts

- **Configuration Precedence:** Explicit CLI flags (`--data-dir`, `--config`, `--log-dir`, `--port`) override environment variables, which override local workspace defaults—ensuring automated tests never touch live production state.
- **Graceful Degradation:** Missing optional inputs, offline endpoints, or corrupted local cache files surface clear recovery guidance rather than silent data loss or unhandled crashes.

---

## 4. Design Change Log

- **`2026-11-30` (`v0.4.0` -> `v0.5.0`):** Synthesized baseline living design specification from shipped architecture, feature registry, and roadmap horizons.
