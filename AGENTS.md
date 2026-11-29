# Project Context: reSlate (`Personal/reStation`)

- **Role:** SlateOne (`MIPS32 R3000A + GTE`) Static Recompiler & `.decomp` Lifter (`v0.4.0` Beta on `Foundation v0.6.0` + `reEngine v0.7.0`; next `v0.5.0` -> `v1.0.0` Gold -> `v2.0–v5.0`; `APP_ISOLATED_TEST=1` Release/Debug `/warnaserror`; `reSlate.*`, `engines\reSlate\v<Ver>\`, `SharedLibs\reSlate\v<Ver>\`, preserving `reStation.{Contracts,Core}` ABI).
- **Boundaries:** `Foundation\`, `reEngine\`, `_DevBible\` & `Research\*` (zero `Corpus\`) RO; `.recomp` supplies `data\rom\`; `APP_ISOLATED_TEST=1`; pure Win32 Installer & zero Release `Foundation.Automation`/`System.Windows.Forms`/`Foundation.UI` (`ExitCode=2`); `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\engines\reSlate\v<Ver>\` (+ `.ready`, `data\config\settings.json` compat exception expires `v0.5.0`, `data\hdpacks\`, `data\memcards\`).

## 1. Quartet, Security & State
- [README.md](README.md) | [FEATURES.md](FEATURES.md) | [ROADMAP.md](ROADMAP.md) | [CHANGELOG.md](CHANGELOG.md) | [SECURITY.md](SECURITY.md) | [CONTRIBUTING.md](CONTRIBUTING.md) | [active.state](active.state)

## 2. Manual Shelf (`Dev\docs\`) & Workspace
- [CHARTER.md](Dev/docs/CHARTER.md) | [ARCHITECTURE.md](Dev/docs/ARCHITECTURE.md) | [INTERFACES.md](Dev/docs/INTERFACES.md) | [USER_GUIDE.md](Dev/docs/USER_GUIDE.md) | [OPERATIONS.md](Dev/docs/OPERATIONS.md)
- **IDE, Plans/Reports & Legal:** [reStation.code-workspace](Dev/reStation.code-workspace) | `Dev\docs\{plans,reports}\` (`2` open reports) | [LICENSE](LICENSE) (`MPL-2.0`)

## 3. Governance & Notion
- **Notion:** Local IDs in gitignored `Dev\data\notion_hub.local.json`; manual-only Notion sync from a single master chat.
- **Public Gate:** Public Beta (`--prerelease`); `isPublicRepo: true`, `requireHumanReviewBeforePush: false` (`StreamItAllGit/reSlate`).
- **Release Channels:** GitHub `--prerelease` (`7-file` -> `8-file Dual-Installer` at `v0.6.0`), Discord `/post` (`active.state`), Notion (manual-only).
