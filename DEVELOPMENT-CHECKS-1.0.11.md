# Development checks for 1.0.11

v1.0.11 releases the code-review fixes merged in remicks/RMPCS-Windows#6: RMPCS is published self-contained with its own .NET 10 runtime (startup hooks off, no runtime lookup through the user's DOTNET_ROOT, refuses to run elevated with loader variables set), setup stages its installers in an admin-only folder and re-hashes them before running, startup and serious errors save problem reports, slow reads run off the UI thread, and setup scales per monitor.

## Automated checks

- `Build-Release.ps1`: passed. Core tests 1,420; installer checks 77; bootstrap self-tests (setup 28, portable 27, offline setup 32, offline portable 30); setup progress UI 45 (setup and offline setup) and 36 (portable launchers); all administrator UI suites (theme 161, sidebar 195, monitor 271, file tools 124, presentation 83, tray menu 37, setup wizard 17, drive 13).
- MSI UpgradeCode `{C19B49F3-55BC-4427-AE35-3E1E27B732A5}` unchanged, so DegenHub still finds RMPCS.

## Sizes

- `RMPCS-Setup-1.0.11-x64.exe` 63.1 MB, portable ZIP 65.1 MB, offline setup 79.5 MB, offline portable ZIP 81.3 MB (the app now carries its own .NET runtime).

## Not covered

- No real 1.0.10 → 1.0.11 update was run on the maintainer's PC, because RMPCS was open there and wasn't closed for the test.
