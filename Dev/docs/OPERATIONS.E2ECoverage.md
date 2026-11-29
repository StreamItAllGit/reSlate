# reSlate — Stage 2 E2E Surface Coverage Ledger

- **Current Version:** `0.4.0` *(Dev-Binary Stage 2 confirmation pass, `2026-11-29T18:49:00Z`)*
- **Machine-Readable Ledger:** `Dev/docs/tests/e2e_coverage.json` *(gitignored)*
- **Performance History:** `Dev/docs/tests/e2e_perf_history.json` *(gitignored; `v0.3.3` baseline anchored)*
- **Execution Topology:** `3`-launch Dev-Binary Stage 2 pass + `2`-launch fix confirmation (`Release` MediaGate `--frames 5`, `Release` `reSlate.exe` + `--demo-cart --open-settings --show-fps --audio-driver null --save-dir`, `Debug -p:ReStationTestAutomation=true` Win32 `WizardControl` / `InstallerAutomationHook` dry-run with strict `SPACE` keyboard toggle)

## Summary Counts

| Total Inventoried | Verified (`v0.4.0`) | Prior `v0.3.3` (1 run stale) | Stale Diff | Failed | Last Random Seed | Overdue Perf Checks | Host Load Band |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `20` | `10` | `8` | `2` | `0` | `20261129` (`5` sampled) | `0` | `CLEAN` (`35% -> 27%` CPU, `33.6% -> 33.8%` RAM, `11% -> 13%` GPU, `6605 MB` free VRAM) |

## Surface Inventory (`v0.4.0` Dev-Binary Pass)

### Setup Wizard & 4-Drive Installer Sandbox
| Surface ID | Screen / Mode | Selector / Entrypoint | Channel | Status | Verified Version |
| :--- | :--- | :--- | :--- | :---: | :---: |
| `wizard.window_chrome` | Setup Wizard Main Window | `Wizard_PrimaryButton`, title `reSlate Setup (v0.4.0)` | `Foundation.Automation` + `read_file` PNG | `VERIFIED` | `0.4.0` |
| `wizard.profile_select` | Setup Wizard Profile Radios | `Wizard_ProfileFull`, `Wizard_ProfileLightweight` | `Foundation.Automation` pointer click | `VERIFIED` | `0.4.0` |
| `wizard.details_log` | Setup Wizard Details Log | `Wizard_DetailsToggle` (`SPACE`), `Wizard_LogTextBox` | `Foundation.Automation` keyboard + tree | `VERIFIED` | `0.4.0` |
| `wizard.install_uninstall_roundtrip` | Setup Wizard Install & Clean Uninstall | `Wizard_PrimaryButton` -> `Finish`, `--uninstall --purge-data --silent` | `Foundation.Automation` + sandbox diff | `VERIFIED` | `0.4.0` |
| `installer.sandbox_12pt` | 4-Drive Sandbox 12-Point Suite | `run_sandbox_e2e.py` (`S2-01..S2-12`) | Sandbox CLI + `Test-SandboxHostClean` | `VERIFIED` | `0.3.3` |

### First-Run Media Gate & Cold-Archive Pump
| Surface ID | Screen / Mode | Selector / Entrypoint | Channel | Status | Verified Version |
| :--- | :--- | :--- | :--- | :---: | :---: |
| `mediagate.window_and_badge` | First-Run Media Gate Window | `FirstRunMediaGateView (reSlate v0.4.0)` | Release `--frames 5 --dump-screenshot` + `read_file` PNG | `VERIFIED` | `0.4.0` |
| `mediagate.browse_and_esc` | Media Gate Browse Controls & Cancel | `Gate_BrowseDisc`, `Gate_BrowseModule`, `Esc` exit `0` | `Foundation.Automation` tree + keyboard | `VERIFIED` | `0.3.3` |

### Live SDL3 Player, Demo Cart, F1 Settings Drawer & F3 Telemetry HUD
| Surface ID | Screen / Mode | Selector / Entrypoint | Channel | Status | Verified Version |
| :--- | :--- | :--- | :--- | :---: | :---: |
| `player.demo_cart_launch` | Clean-Room `--demo-cart` Launch | `reSlate.exe --demo-cart --frames 5 --dump-screenshot` | Release Launcher + `read_file` PNG | `VERIFIED` | `0.4.0` |
| `player.cli_save_dir_and_null_audio` | `--audio-driver null` & `--save-dir` | `--audio-driver null --save-dir <dir>` | Release CLI + `.mcr` disk verification | `VERIFIED` | `0.4.0` |
| `player.live_window_and_close` | Live SDL3 Player RunHostLoop | `reSlate.Player.exe --module ...`, `WM_CLOSE`, `settings.json` | SDL3 window + disk settings assertion | `STALE_DIFF` | `0.3.3` |
| `player.f1_drawer_shell` | F1 Slide-Over Drawer Shell | `Drawer_TogglePill`, `Drawer_CloseButton`, `Settings v0.4.0` | Release `--open-settings` + `read_file` PNG | `VERIFIED` | `0.4.0` |
| `player.f3_telemetry_hud` | F3 Telemetry HUD Overlay | `F3` / `--show-fps` (`v0.4.0 \| [ENH] FPS 0 \| opengl 4x...`) | Release `--show-fps` + `read_file` PNG | `VERIFIED` | `0.4.0` |
| `player.video_4backends` | F1 > Video > 4 Render Backends | `Video_BackendOpenGl`, `Video_BackendVulkan`, `Video_BackendParallelCpu`, `Video_BackendSoftware` | `Foundation.Automation` pointer click | `VERIFIED` | `0.3.3` |
| `player.video_enhancement_controls` | F1 > Video > Enhancements | `Video_Scale2x`, `Video_TogglePgxp`, `Video_ToggleHdPacks`, `Video_AspectRatio`, `Video_ToggleOverscan` | `Foundation.Automation` + `settings.json` | `VERIFIED` | `0.3.3` |
| `player.tab_controls` | F1 > Controls Tab | `Tab_Controls`, `Controls_SensPlus` | `Foundation.Automation` + `settings.json` | `VERIFIED` | `0.3.3` |
| `player.tab_keybinds` | F1 > Keybinds Tab | `Tab_Keybinds` | `Foundation.Automation` pointer click | `VERIFIED` | `0.3.3` |
| `player.tab_system_qol` | F1 > System Tab & QoL | `Tab_System`, `System_ToggleFastForward`, `System_FastForward3x`, `System_SkipCutscene` | `Foundation.Automation` + `settings.json` | `STALE_DIFF` | `0.3.3` |
| `player.tab_disc_media` | F1 > Disc Tab | `Tab_DiscMedia`, `Disc_ChangeDisc` | `Foundation.Automation` pointer click | `VERIFIED` | `0.3.3` |

### SharedLibs SDK & Pure Release Security Gates
| Surface ID | Screen / Mode | Selector / Entrypoint | Channel | Status | Verified Version |
| :--- | :--- | :--- | :--- | :---: | :---: |
| `sdk.sharedlibs_compiler_smoke` | SharedLibs Compiler CLI | `reSlate.Compiler.exe --help`, `dotnet reSlate.Compiler.dll --help` | CLI probe | `VERIFIED` | `0.3.3` |
| `release.fail_closed_automation_gate` | Pure Release Automation Guard | `reSlate.Player.exe --automation-port 5199` | CLI `ExitCode = 2` | `VERIFIED` | `0.4.0` |

## Cross-Run Performance vs. Base (`v0.3.3` -> `v0.4.0` Confirmation Pass)

| Metric | Direction | Base (`0.3.3` `CLEAN`) | Current (`0.4.0` `CLEAN`) | Delta | % Change | Verdict |
| :--- | :--- | ---: | ---: | ---: | ---: | :--- |
| Wizard Install Phase (`s202InstallMs`) | lower is better | `2482.0` ms | `1089.1` ms | `-1392.9` ms | `-56.1%` | `GAIN` |
| Silent Uninstall + Purge (`s210UninstallMs`) | lower is better | `2760.0` ms | `540.8` ms | `-2219.2` ms | `-80.4%` | `GAIN` |
| Installed `reSlate.exe --version` (`s204CliVersionBootMs`) | lower is better | `275.0` ms | `253.5` ms | `-21.5` ms | `-7.8%` | `GAIN` |
| MediaGate 5-Frame Boot + PNG (`mediaGate5FramesMs`) | lower is better | `—` | `2332.5` ms | `—` | `—` | `BASELINE (0.4.0)` |
| Launcher + `--demo-cart` F1+F3 5-Frame (`launcherDemoCartF1F3Ms`) | lower is better | `—` | `2500.3` ms | `—` | `—` | `BASELINE (0.4.0)` |
| Total Consolidated GUI Launches (Confirm Pass) | target `1–3` | `3` | `2` | `-1` | `-33.3%` | `PASS` |
