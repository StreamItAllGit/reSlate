# reSlate — Operations & Verification Runbook

- **Synced Version:** `0.4.0` (`2026-11-29` · Public Beta · `appId: "reslate"` · `engineId: "reSlate"` · Track `0.4.x`, Alias-Compatible with `0.3.x` / `0.2.x` / `0.1.x`) | **Next Target:** `v0.5.0` *(Native 3D DX12 + GPU Vulkan Parity + `reEngine.Host` Cutover + Domain Settings)* $\rightarrow$ `v0.6.0`–`v0.7.0` $\rightarrow$ `v1.0.0` Gold $\rightarrow$ `v2.0–v5.0` Horizon
- **Scope:** Install Topology, CLI Flags, `--doctor` Diagnostics, Settings & `--save-dir` Routing, Pure Win32 Installer Purity, Framework-Dependent `SharedLibs`, Two-Tier Logs & Stage 2 Sandbox E2E
- **Canonical Production Boundary:** Zero automated edits or unconfirmed writes to `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\` or any live installation during tests, builds, or audits.

---

## 1. Install Topology (`AllowAutoStart = false`)

Starting in **`v0.3.0`** and updated in **`v0.4.0`**, `reSlate` installs per-user via a pure Win32 setup wizard (`InstallerWizardForm.RunDialog()`, zero Release WinForms/`Foundation.UI`) under `engines\reSlate\v0.4.0\` alongside `.ready` and `schemaVersion: 2` manifests (`suiteId: "reEngine"`, `hostProtocolVersion: "0.7.0"`, `minSuiteVersion: "0.7.0"`):

```text
%LOCALAPPDATA%\Programs\StreamItAll\reEngine\
├── toolchain\                          (Optional Full profile offline Ghidra + OpenJDK)
└── engines\reSlate\v0.4.0\             (v0.2.8 and earlier: engines\reStation\v<Ver>\)
    ├── reSlate.exe                     (Single-file launcher -> app\reSlate.Player.exe)
    ├── .ready                          (Required for reEngine engine discovery)
    ├── engine.manifest.json            (schemaVersion: 2, manifestType: "standalone-app", suiteId: "reEngine", hostProtocolVersion: "0.7.0")
    ├── settings.example.json           (Clean-room v0.4.0 config template)
    ├── app\                            (reSlate.Player.exe, reSlate.Decomp.dll, reSlate.Compiler.exe, reStation.{Contracts,Core}.dll, Foundation.*.dll v0.6.0, reEngine.{Core,Host}.dll v0.7.0, SDL3.dll, 7z.{exe,dll}, LICENSE, LICENSE-7ZIP.txt, engine.manifest.json — strictly ZERO AGENTS.md, ZERO diagnostic crash-dump helpers, ZERO System.Windows.Forms / Foundation.UI / Foundation.Automation)
    ├── data\
    │   ├── config\settings.json        (Canonical settings path; auto-migrates <dataDir>\settings.json and isWidescreen16By9)
    │   ├── rom\                        (User-owned BYO-ROM media; preserved across upgrades/uninstalls)
    │   ├── gamedata\                   (disc_manifest.json + disc_volume.json + disc_<idx>\ for .m3u virtual volumes)
    │   ├── cache\                      (Player-PC local <Game>.Generated.dll AOT cache; auto-evicts stale keys)
    │   ├── hdpacks\                    (Path-contained PNG texture override folder; ExitCode=3 on escape/junction)
    │   ├── saves\                      (Quick-save .rst1 + "RSTX" snapshots incl. "BIOS", "MCD2", "DISC", "OVLY"; overridable via --save-dir)
    │   ├── memcards\                   (Canonical Slot 1+2 .mcr files; overridable via --save-dir)
    │   ├── screenshots\                (F12 PNG frame captures)
    │   └── settings.controls.json      (Global 1:1 baseline profile)
    └── logs\                           (runtime.log, installer.log, crashes\crash_*.json)
```

- **No Background Daemons:** `AllowAutoStart = false` is enforced in [`ReStationInstallerTheme.cs`](../src/reStation.Installer/ReStationInstallerTheme.cs), [`installer.manifest.json`](../src/reStation.Installer/installer.manifest.json), and [`LauncherArgsHelper.cs`](../src/reStation.Launcher/LauncherArgsHelper.cs); `--autostart` / `--auto-start` flags are stripped/rejected.

---

## 2. CLI Flags, `--doctor` Diagnostics & Exit Codes

### Player (`reSlate.exe` / `app\reSlate.Player.exe`) & Launcher ([`CliOptions.cs`](../src/reStation.Core/Core/CliOptions.cs), [`LauncherArgsHelper.cs`](../src/reStation.Launcher/LauncherArgsHelper.cs))
- **Media & Execution:** `<path>`, `--open <path>`, `--module <path>`, `--disc <path>`, `--rom <path>`, `--preload-media <path>`, `--demo-cart`, `--execution-tier staticAotOnly|aotWithJitFallback|aotWithThreadedIr|jitBringup|interpreterOracle` (`PsxInterpreter` quarantined strictly to `interpreterOracle`), `--jit-bringup`, `--force-zero-rwx`, `--frames <n>`.
- **Video & Enhancement Flags:** `--backend opengl|vulkan|parallelCpu|software`, `--require-backend [<id>]`, `--scale 1|2|4|8`, `--aspect-mode <nativePar|fourByThree|squareInteger|nativeFit|horPlus16By9>`, `--overscan <px|t,b,l,r>`, `--fullscreen`, `--window`, `--hd-packs [on|off]`, `--fast-forward [on|off]`, `--fps-mode original|enhanced`, `--target-fps <30..500|unlocked>`, `--vsync [on|off]`, `--no-vsync`.
  - *Note on `--tray-only` + `--require-backend`:* `--tray-only` (or `UiPresentationMode.TrayOrBackground`) always initializes an offscreen `software` surface (`HostVideoSurface.CreateOffscreen`); pairing `--tray-only` with `--require-backend opengl`, `vulkan`, or `parallelCpu` fails closed with **`ExitCode = 6`** (only `--require-backend software` succeeds under `--tray-only`). Conflicting `--backend` vs `--require-backend` values also fail closed with **`ExitCode = 6`**.
- **Audio, Gamepad & Rumble Flags:** `--audio-driver <auto|sdl3|null>`, `--cdda-volume <0..1>`, `--rumble [on|off]`, `--no-rumble`, `--pad1-type <none|digital|analogDualStick>`, `--pad2-type <none|digital|analogDualStick>`.
- **Overrides & Diagnostics:** `--data-dir <dir>`, `--config <file>` (default `config/settings.json`), `--log-dir <dir>`, `--save-dir <dir>` (contained routing for `memcards\` and `.rst1` quick-saves), `--fixture <path>`, `--port <1..65535>`, `--reengine-dir <dir>`, `--suite-dir <dir>`, `--profile <json>`, `--dump-screenshot <png>`, `--dump-audio <wav>`, `--tray-only`, `--dry-run`, `--verify`, `--open-settings`, `--enable-logs`, `--show-fps`, `--doctor`, `--wait`, `--version`, `--help`.
- **Debug/Test-Only Automation:** `--automation-port <0..65535>` / `--automation-token <tok>` (`#if DEBUG || RESTATION_TEST_AUTOMATION` only; pure `Release` builds omit `Foundation.Automation`/`Foundation.UI`/`System.Windows.Forms` and exit **`2`** immediately).
- **`--doctor` Diagnostics Output ([`Program.MediaGate.cs`](../src/reStation.Player/Program.MediaGate.cs#L199-L242)):** Emits structured line-by-line plain-text diagnostic records (`reSlate Doctor v0.4.0`, `Containment`, `Paths`, `Execution`, `Host`, and `BackendProbe [<Kind> (<id>)]: available=<bool> diag="<msg>"` via `HostBackendProbe.ProbeAll()`).

### Compiler (`reSlate.Compiler.exe` / `dotnet reSlate.Compiler.dll`)
- `--disc`, `--gamedata-dir`, `--exe-path`, `--decomp-dir`, `--functions-json`, `--out-dir`, `--module-id`, `--serial`, `--title`, `--version`, `--aot-recipe`, `--promote-profile <bringup.profile.json>`, `--require-pure-static [on|off]` (enforces `staticAotOnly` and rejects tripped spin watchdogs or empty profiles), `--execution-tier`, `--emit-clean-room`, `--out-package`, `--compile-dll`, `--compile-generated-dll`, `--data-dir`, `--thin-shell`, `--version`, `--help`.

### Installer (`reSlate-Setup-v0.4.0-win-x64.exe`)
- Pure Win32 `InstallerWizardForm.RunDialog()` with `--profile Lightweight|Full`, `--reengine-dir <dir>`, `--suite-dir <dir>`, `--install-dir <dir>`, `--target-dir <dir>`, `--payload <zip>`, `--data-dir <dir>`, `--config <file>`, `--log-dir <dir>`, `--automation-port <n>`, `--automation-token <tok>` (`ExitCode = 2` in `Release`), `--migrate-legacy`, `--confirm-legacy-cleanup`, `--uninstall`, `--purge-data`, `--silent`/`--quiet`, `--dry-run`, `--verify`, `--tray-only`, `--no-launch`, `--help`.

### Exit Codes ([`Program.cs`](../src/reStation.Player/Program.cs), [`CliOptions.cs`](../src/reStation.Core/Core/CliOptions.cs))
`0` Success · `1` Fatal runtime error / `--verify` failed · `2` CLI usage error or disallowed Release `--automation-port` · `3` Fail-closed path containment or reparse-point violation (`--data-dir`/`--save-dir`/`--config`/`--log-dir`, `.m3u` media extraction, or `<dataDir>\hdpacks\`) · `4` Missing disc/media or SHA-256 mismatch · `5` `--jit-bringup` spin watchdog · `6` Unavailable, conflicting, or `--tray-only`-incompatible `--require-backend` · `130` `SIGINT`.

---

## 3. Config, Migration & Containment

Bundled [`Dev/data/settings.example.json`](../data/settings.example.json) provides the clean-room template under the temporary single-file `settings.json` compatibility exception documented in [`ARCHITECTURE.md`](ARCHITECTURE.md#L140) (**expiring at `v0.5.0`** upon `reEngine.Host` domain-split migration into `settings.video.json` and `settings.audio.json`):
- **`RecompSettings` (`37` Properties):** Includes `v0.4.0` keys `cddaVolume` (`1.0`, clamped `0.0..1.0`), `isRumbleEnabled` (`true`), `padPort1Type` (`"analogDualStick"`), and `padPort2Type` (`"none"`), alongside `backendId`, `aspectRatioMode` (auto-migrating `isWidescreen16By9`), `overscanCropPx` (`0..32px`), `isHdTexturePackEnabled`, `isFastForwardEnabled`, and `fastForwardMultiplier` (`2.0..4.0`).
- **Clean-Room `<dataDir>\hdpacks\` & `--save-dir` Containment (`ExitCode = 3`):** `AppEnvironment.AssertPathContained` validates `--save-dir` (`MemCardMcrStore.ResolveSaveBaseDir` + `QuickSaveManager`), `.m3u` playlist disc paths (`MultiDiscVolumeManager`), and `<dataDir>\hdpacks\` PNG manifests (`HdTexturePackStore`), blocking `..`, rooted escapes, and directory junctions.

---

## 4. Ports, Locks & Two-Tier Logs

- **Zero Network Ports & Pure Win32 Release Purity:** Pure `Release` Player, Compiler, Installer, and `SharedLibs` binaries strip `Foundation.Automation`, `System.Windows.Forms`, and `Foundation.UI` completely (`Assert-BinaryPurity` & `Assert-InstallerPurity` verify zero PE/deps tokens + `ExitCode = 2` on `--automation-port`); `--wait` binds a `KILL_ON_JOB_CLOSE` Windows Job Object.
- **Two-Tier Log Audit:** Sweep (1) Production `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\engines\reSlate\v0.4.0\logs\` (**read-only** during audits) and (2) Development `Dev\logs\` (`runtime.log` `<= 15s` heartbeats, `[VK_FALLBACK]` / `GL_FALLBACK` / `CONTAINMENT` / `[MEMCARD]`, and `crashes\crash_*.json` with preceding 20–50 lines).

---

## 5. Build, Framework-Dependent `SharedLibs`, Stage 2 Sandbox E2E & CI

1. **Dual-Config Zero-Warning Unit Suite (`APP_ISOLATED_TEST=1`):**
   ```powershell
   $env:APP_ISOLATED_TEST = "1"
   dotnet test Dev\src\reStation.slnx -c Release -p:TreatWarningsAsErrors=true --disable-build-servers -p:UseSharedCompilation=false
   dotnet test Dev\src\reStation.slnx -c Debug -p:TreatWarningsAsErrors=true --disable-build-servers -p:UseSharedCompilation=false
   ```
2. **Single-Pass Release Packaging, Minimization & Framework-Dependent `SharedLibs\reSlate\v0.4.0\` ([`build_release.ps1`](../scripts/build_release.ps1), [`package_helpers.ps1`](../scripts/package_helpers.ps1)):**
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File Dev\scripts\build_release.ps1 -Version 0.4.0
   ```
   - Enforces the `<= 400` code-only SLOC gate (`Dev\src\` non-test + `Dev\scripts\`), builds & tests `Release`, strips diagnostic crash-dump helpers (`createdump*`, `mscordaccore*`, `mscordbi*`, `Microsoft.DiaSymReader*`), verifies zero `Foundation.Automation`/`System.Windows.Forms`/`Foundation.UI` in both Player and pure Win32 Setup EXEs, stages `Builds\v0.4.0\` and 7-file NTFS-hardlinked `Releases\v0.4.0\` + `Latest\` + `-Portable.zip`, runs `audit_installer.ps1`, snapshots `Archive\reSlate-v0.4.0-src.7z`, and executes `Publish-SharedLibsSdk` (`net8.0` `--no-self-contained` `reSlate.Compiler` + `reSlate.Player` smoke tests).
3. **4-Drive Stage 2 Sandbox E2E ([`run_stage2_sandbox_e2e.ps1`](../scripts/run_stage2_sandbox_e2e.ps1)):**
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File Dev\scripts\run_stage2_sandbox_e2e.ps1 -Version 0.4.0 -EvidenceDir <temp_dir>
   ```
   - Runs `Foundation\Dev\tools\run_sandbox_e2e.py` (`hostDiffCount == 0`), rebuilds `-p:ReStationTestAutomation=true` Setup/Player test binaries (`-t:Rebuild,Publish`), drives pure Win32 Setup Wizard (`Wizard_DetailsToggle` `SPACE` + pointer + `Finish` + `--uninstall --purge-data --silent`), Media Gate (`--frames 5`, `Esc` cancel), `--demo-cart` (`F1`/`F3` + `--save-dir` + `--audio-driver null`), 4-backend live swap + `settings.json` persistence, `SharedLibs` Compiler smoke, and Release `ExitCode = 2`.
4. **GitHub CI, Pages & Release Workflows (`.github/workflows/{ci,pages,release}.yml`):**
   - `ci.yml` runs isolated Release + Debug `/warnaserror` tests on `windows-latest`; `pages.yml` publishes `Dev/docs/` HTML docs on public repositories; `release.yml` builds unsigned artifacts on `v*` tag pushes and submits Setup EXEs for SignPath signing when configured. Upcoming milestones:
   - **`v0.5.0`:** Native GPU `DirectX 12` + `Vulkan` 3D parity, `reEngine.Host` cutover, `SDL_GetAudioStreamQueued` `audioFillPct > 0` fix, domain-split settings migration, and Safe Mode sentinel recovery.
   - **`v0.6.0`–`v1.0.0`:** Standalone Raw-Media JIT boot, 10-Rail UX, 1-Step Quick-Save Undo, 8-file Dual-Installer (`audit_installer.ps1 -ReleaseLayoutMode DualSetup8 -RequireDualInstaller`), Release-clean `ResearchInspector` + opt-in loopback API, and Symmetric `2+` Gold parity (`CrownDepths-ForsakenIsle-SlateOne-02-Recomp` & `MeadowValley-BackToEarth-SlateOne-04-Recomp`).

---

## 6. Incident Playbooks

| Symptom | Root Diagnosis | Resolution |
| :--- | :--- | :--- |
| **`ExitCode = 6` on `--require-backend`** | Requested GPU/Vulkan ICD unavailable, `--backend` conflicts with `--require-backend`, or `--tray-only` combined with `opengl`/`vulkan`/`parallelCpu` | Run `reSlate.exe --doctor` to inspect `BackendProbe`; remove `--tray-only` for GPU backends or use `--require-backend software` offscreen |
| **`ExitCode = 3` (`Containment Violation`)** | Path in CLI flags (`--save-dir`/`--data-dir`), `.m3u` playlist, or `<dataDir>\hdpacks\hdpack.manifest.json` escaped allowed root or hit a junction | Replace `..`/rooted paths with contained relative paths and remove directory junctions |
| **`0x80008083` (`hostpolicy.dll` missing) in `SharedLibs`** | Stale single-file or self-contained `.runtimeconfig.json` staged beside `reSlate.Compiler.dll` | Re-run `build_release.ps1 -Version 0.4.0` (`Publish-SharedLibsSdk` enforces `--no-self-contained` + EXE/DLL smoke check) |
| **`ExitCode = 2` on `--automation-port`** | Pure `Release` binaries strip `Foundation.Automation` / `Foundation.UI` and fail closed by design | Use a `-c Debug` or `-p:ReStationTestAutomation=true` build (`-t:Rebuild,Publish`) for UI automation |
| **`[VK_FALLBACK]` / `GL_FALLBACK` banner on launch** | Host GPU driver/ICD lacks Vulkan or OpenGL 3.3 Core support | `HostVideoSurface` safely falls back to `Software CPU`; switch to `Parallel CPU` or update GPU drivers |
| **`PSX_D4_CRAFTSMANSHIP_FAILED` on `.decomp` export** | Exported C files tripped one of the 6 decompiler-tell checks, `_01.._NN.c` fragments, `-Wno-everything`, or `-Wall -Wextra -Wno-unused-parameter` warnings | Coalesce logical modules cleanly, replace decompiler patterns, and clear all compiler warnings |
| **Exit code `5` during `--jit-bringup`** | `JitBringupRecorder` hit `MaxStalledCyclesWithoutVBlank` spin threshold | Inspect emitted bringup profile JSON (`isPureStaticReady: false`) under `<dataDir>\logs\` or promote via `--promote-profile` |
