# Development checks for 1.0.12

v1.0.12 adds four quick wins: Report on GitHub for saved problem reports (History), an estimated-space line for the selected cleanup tasks (Clean up & repair), a list of WinGet updates started from RMPCS with results taken from the next WinGet check (Installed apps > Updates), and individual settings in Help search with Open this setting.

## Automated checks

All UI suites ran on a separate hidden Windows desktop, so no test window appeared on the maintainer's screen.

- `Build-Release.ps1` (elevated, hidden desktop): passed. Core tests 1,442 (22 new in `Version1012Checks`); installer checks 77; bootstrap self-tests (setup 28, portable 27, offline setup 32, offline portable 30); setup progress UI 45 (setup and offline setup) and 36 (portable launchers); administrator UI suites: theme 161, sidebar 189, monitor 271 (+ gaming 9, layout 35, navigation 14), file tools 163 (39 new in `VerifyVersion1012Ui`), presentation 83 (+ startup 38), tray menu 37, setup wizard 17, drive 13; read checks (diagnostics, drives, monitoring) and offline sensor package checks.
- The sidebar suite ran 189 of its 195 checks: a hidden desktop has no Explorer taskbar, so the live desktop-space reservation checks were skipped and the overlay fallback was verified instead ("Live shell reservation: unavailable in this session").
- `RMPCS.Core.dll` file version 2.0.12.0, above every earlier release.

## Sizes

- `RMPCS-Setup-1.0.12-x64.exe` 63.1 MB, offline setup 79.6 MB.

## Not covered

- Report on GitHub was not clicked through to a real browser: isolated checks stop before reading the report or opening a link. The link format, redaction and length limit are covered by core tests.
- The cleanup estimate was not measured on this PC in the checks; isolated checks never scan.
- No real 1.0.11 → 1.0.12 update was run, because it would open setup and RMPCS on the maintainer's screen.
