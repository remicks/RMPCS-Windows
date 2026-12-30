<p align="center"><img src="docs/media/cover.png" alt="RMPCS — Rusty's PC Toolkit. PC maintenance, minus the drama." width="100%"></p>

<p align="center">
  <a href="https://github.com/remicks/RMPCS-Windows/releases/latest"><strong>Download latest</strong></a> ·
  <a href="#what-it-does">Features</a> ·
  <a href="#safe-by-design">Safety</a> ·
  <a href="RELEASE-NOTES.md">Changelog</a> ·
  <a href="https://github.com/remicks/DegenHub">DegenHub</a>
</p>
<p align="center">
  <a href="https://github.com/remicks/RMPCS-Windows/actions/workflows/build.yml"><img src="https://github.com/remicks/RMPCS-Windows/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="LICENSE">GPL-3.0</a> · Windows x64 · Self-contained .NET
</p>

# Rusty's PC Toolkit

**A maintenance toolkit for people who want to know what their PC is doing, before asking it to do anything.** Inspect system health, review cleanup and repair options, tune startup apps, and keep useful performance information visible without living in five different utilities.

## Download

Current release: **[v2.0.9](https://github.com/remicks/RMPCS-Windows/releases/tag/v2.0.9)**.

| Pick your package | What you get |
| --- | --- |
| [Setup EXE](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/RMPCS-Setup-2.0.9-x64.exe) | Recommended installed edition; optional sensor setup |
| [Portable ZIP](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/RMPCS-v2.0.9-win-x64-portable.zip) | Extract the complete folder and run Launch-RMPCS.exe |
| [Offline Setup EXE](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/RMPCS-Offline-Setup-2.0.9-x64.exe) | Offline distribution |
| [Offline Portable ZIP](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/RMPCS-v2.0.9-win-x64-offline-portable.zip) | Offline distribution, portable |

RMPCS requires administrator access for Windows maintenance. It ships its own .NET runtime; no shared .NET Desktop Runtime installation is required. Optional sensor packages have separate requirements and licenses. See [runtime requirements](RUNTIMES.md), the [signed checksum file](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/SHA256SUMS.txt) and [signature](https://github.com/remicks/RMPCS-Windows/releases/download/v2.0.9/SHA256SUMS.txt.sig) before using a download. The executable itself is not Authenticode-signed; Windows may show Unknown publisher. Do not treat a ZIP or executable as trusted solely because it came from a release page.

For **v2.0.9 use ordinary Setup**; do not infer a new quiet-update compatibility pair. [Installation and quiet-update details](Installer/QUIET-UPDATE.md).

## What it does

| Toolkit area | Useful controls |
| --- | --- |
| **Check my PC** | Read-only health overview, drive indicators, crash details, startup and protection information |
| **Clean up & repair** | Review estimated reclaimable space and selected maintenance; Windows servicing checks before DISM/SFC |
| **Startup & installed apps** | Review startup entries, app uninstall and WinGet update queues; explicit confirmation |
| **Drive care & recovery** | Drive history and optimization tools, restore-point review and driver backup |
| **System overlay** | Custom metrics, labels, arrangement and themes; optional local temperature sharing |
| **Schedules & history** | Optional scheduled care, reviewable results, pause control and local activity |
| **Appearance** | App-suite themes, custom accents, fonts, sidebar and tray behavior |


## Appearance in practice

Actual Appearance settings, cropped from synthetic v2.0.9 UI test renders. The crop focuses on the settings pane, not live device readings.

| Grandaddy Purple · Dark | Arctic Day · Light |
| --- | --- |
| ![Dark appearance fixture](docs/media/RMPCS-Grandaddy-Purple-Dark-Inter.png) | ![Light appearance fixture](docs/media/RMPCS-Arctic-Day-Light-Inter.png) |

## What's new in v2.0.9

- Saved overlay starts when RMPCS launches hidden to the tray. Restoring the main window does not create duplicates or undo an explicit hide.
- Scheduled care rechecks workload freshness, selected idle/AC conditions and the original deferral deadline immediately before admission.
- Existing settings, opt-in local temperature sharing and feed protections are unchanged. Re-save a legacy schedule to record app-level idle/AC recheck flags.
- Signed release metadata and ordinary Setup are still required; no new quiet-upgrade compatibility pair is implied.

[Read the full release notes](https://github.com/remicks/RMPCS-Windows/releases/tag/v2.0.9).

## Safe by design

- Health scans and previews explain what was found before maintenance runs. Review selected operations, their prerequisites and consequences; an opt-in schedule is distinct from a manual run.
- Cleanup and repair checks fail closed when servicing or update state is unavailable, busy or requires a restart. No automatic restart is requested by the prerequisite launcher.
- Temperature sharing uses existing selected readings only, is local and off by default, and is never enabled from an imported settings backup. Stale or ambiguous readings remain unavailable.
- The signed release-checksum policy authenticates supported updates. It is not executable code signing, a hardware-repair guarantee or a promise of increased FPS.

Read [file cleanup security](FILE-CLEANUP-SECURITY.md), [sensor security](SENSOR-SECURITY.md), [gaming monitoring](GAMING-MONITORING.md), [installer audit](Installer/AUDIT.md), the [code-signing policy](CODE-SIGNING-POLICY.md) and [third-party notices](THIRD-PARTY-NOTICES.md).

## Learn more & build

- [Detailed historical README and feature guide](README-HISTORY.md) (retained verbatim after an archive note; old version-specific links are historical)
- [Release notes](RELEASE-NOTES.md) · [Roadmap](ROADMAP.md) · [VM test results](VM-TEST-RESULTS.md)
- [Runtime requirements](RUNTIMES.md) · [Bootstrap build script](Bootstrap/Build.ps1)
- [Release presentation template](docs/RELEASE-PRESENTATION.md)

See the build instructions in the historical guide and the current repository build/release workflows. Run test fixtures before packaging; keep app payload and launcher manifests matched.

## License

Copyright © 2026 remicks (Degenerates Inc.). Licensed under the [GNU GPL v3.0](LICENSE), without warranty. Distributed modifications must make their corresponding source available under GPL-3.0. Bundled fonts, LibreHardwareMonitor and PawnIO retain their separate licenses; see [third-party notices](THIRD-PARTY-NOTICES.md). The license covers code, not the app names and artwork.
