# Integration Specification Report: `reSlate` (`v0.5.0`–`v0.7.0`), `HMBackToNature-Recomp` & `KingsFieldRecomp` — NeuroPlay `v0.5.0` PS1 Bridge

- **Report ID / Filename:** `0.3.1.2026-11-21_0518.-.neuroplay-0.5-reslate-ps1-and-input-parity.md`
- **Target Project:** `reSlate` (`D:\Projects\Personal\reStation\`)
- **Detected in Build Version:** `v0.3.1` (`active.state` `version: "0.3.1"`, `activeMilestone: "0.4.0"`)
- **Created / Detected At (`createdAtUtc`):** `2026-11-21T10:18:00.000Z`
- **Locked / Planned At (`lockedAtUtc`):** `Pending — Unplanned`
- **Implemented / Verified At (`implementedAtUtc`):** `Pending`
- **Author:** `@tessa` (synthesizing `@dean`, `@pland`, & `@inspecter` cross-project audit)
- **Severity:** `P2 Moderate` *(Downstream Integration & Empirical Caveats for `reSlate v0.5.0–v0.7.0` + Active PS1 Recomps)*
- **Status:** `Open — Handed to @pland`
- **Linked Implementation Plan:** `Pending` *(Targets `reSlate v0.5.0` Host Cutover, `v0.6.0` Raw-Media JIT, & `v0.7.0` Runtime API)*

---

## 1. Executive Summary

**NeuroPlay (`v0.5.0`)** integrates `ps1` (`reSlate`) alongside `HMBackToNature-Recomp` (`v0.3.3`) and `KingsFieldRecomp` (`v0.2.0-hf.5`), plus future `v0.6.0+` Standalone Raw-Media Tier 3 JIT PS1 sessions. Auditing `reStation v0.3.1` and `KingsFieldRecomp` revealed specific frame-capture, audio-decimation, and 3D input-mode traps that affect both immediate Track A capture (`WGC + per-PID WASAPI`) and upcoming Track B integration (`reEngine.Host` `v0.11.0` + `reSlate v0.7.0` `HostRuntimeApiServer`).

---

## 2. Empirical Codebase Findings & Integration Requirements

1. **Canonical `platformId = "ps1"` (`"psx"` Normalized Alias Only):**
   - Per Standard 18 and `SeriesMap.json`, use canonical `"ps1"` across all `NPSB v1` capability payloads and NeuroPlay storage (`platforms/ps1/`), normalizing `"psx"` strictly as a legacy alias.
2. **Backend Parity & OpenGL Live Frame Publishing (`v0.3.1` -> `v0.5.0`):**
   - Verified in `reStation v0.3.1`: `HostVideoSurface.NormalizeBackendId` falls back silently to `OpenGl` on `"directx"` until `v0.5.0` adds native 3D DX12; `VulkanRenderBackend.EndFrameAndPresent` still uploads CPU-rendered buffers (`_wideRenderer.Render`) until `v0.5.0` GPU rasterization parity; and `Program.FrameLoop.cs:78-81,304-320` skips `bridge.PublishFramebufferRgba` on live `OpenGL` runs unless `shotPath != null` or `captureBridgeFrames`.
   - **Requirement (`v0.5.0` Cutover + `v0.7.0` Runtime API):** When retiring `reSlate`'s interim frame loop onto `reEngine.Host` (`v0.5.0`) and exposing `HostRuntimeApiServer` (`v0.7.0`), route `sensoryOnlyBot` frames cleanly via owner-thread double-buffered readback on GPU backends (never blocking `WaitForGpuIdle`/`gl.Finish` per tick) and normalize top-to-bottom RGBA orientation (`Gl33Presenter` swapchain blit Y-flip hazard).
3. **Fast-Forward Audio Aliasing & Drops (`Program.FrameLoop.QoL.cs:117-236`):**
   - Verified in `reSlate v0.3.1`: Fast-Forward executes `TrimSpuRingHead` + `SDL_ClearAudioStream` + un-filtered stride decimation (`src += stride * 2`), which pitch-shifts and aliases SPU/CD-DA audio `2x–4x`, while focus-loss/FF mute clamps zero out PCM.
   - **Requirement:** In `v0.5.0` (`reEngine.Host` cutover) and `v0.7.0` (`Runtime API`), tap raw un-decimated, pre-mute SPU+CD-DA audio into `NPSB v1` before speaker decimation. For Track A fallback against current builds, NeuroPlay detects/warns if `shouldMuteOnFocusLoss` or `fastForwardAudioMode="muted"` is enabled.
4. **`KingsFieldRecomp` (`SLUS-00158`) `ModernWasdMouse` vs. `ClassicTank` Action Spaces:**
   - Verified in `Slus00158NativeActionHook.cs:118-154`: `ModernWasdMouse` writes direct camera look deltas into RAM via `Slus00158ModernInputHook.ApplyNativeLookToRam`, while `ClassicTank` uses discrete pad masks with `2`-VBlank (`30 Hz`) menu/action pad latching (`_latchedActionPadTicks = 2`). Additionally, `SyncMouseCaptureState` (`Program.FrameLoop.cs:359-388`) invokes `SDL_SetWindowRelativeMouseMode(true)` when focused.
   - **Requirement:** Expose `controlMode` (`"modernWasdMouse" | "classicTank"`) inside `GET /api/runtime/v1/sensory/capabilities` so NeuroPlay selects the matching `ps1-modern-look` vs `ps1-classic-tank` `HybridActionSpec`, and route bot `mouseDeltaX` / `mouseDeltaY` + `mouseButtons` (`HostInputFrame`) through `reEngine.Host` without hijacking the host desktop cursor.
5. **`BootCrashSentinel` Safe-Mode Hygiene & Raw-Media JIT (`v0.6.0`–`v0.7.0`):**
   - Pre-frame-0 exits leave `booting.sentinel`, silently booting the next run in Safe Mode (`isSafeModeActive`), which disables `.re*`/HD visuals; support clean sentinel reset on explicit bot launches and enforce **`403 Forbidden`** on all `ResearchInspector` (`RAM/Hex`, `VRAM/CLUT`, `SPU Solo`, `Profiler`) routes under `sensoryOnlyBot` tokens.
