# RMPCS 1.0.2 development checks

Run on 2026-12-03 on the development PC (Windows 11 Home 26300).

## The problem

After updating to v1.0.1 with the installer, RMPCS crashed at startup with `FileNotFoundException: RMPCS.Core, Version=1.0.0.0`. RMPCS.Core.dll was missing from `C:\Program Files\Degenerates Inc\RMPCS`, even though it was listed in RMPCS.files.txt.

## The cause

RMPCS.Core.dll's file version went down at v1.0.0: 0.15.7 shipped 1.0.15.7, 1.0.0 shipped 1.0.0.0 and 1.0.1 shipped 1.0.0.1. The MSI runs RemoveExistingProducts after costing. Windows Installer therefore decided to keep the installed copy, which looked newer, and then removed that copy along with the previous product. No other payload file's version went down: every versioned file in the 0.15.7 and 1.0.1 portable zips was compared.

## The fix

- RMPCS.Core FileVersion is now `<major+1>.<minor>.<patch>.0`, so 1.0.2 is 2.0.2.0, above every earlier release.
- The MSI verification now fails if RMPCS.Core.dll's version isn't above 1.0.15.7.

## Checks

- `Build-Release.ps1` passed, including the core tests, the offline MSI verification (with the new version check) and 80 installer checks.
- A real upgrade on the dev PC: the broken 1.0.1 install was upgraded with the 1.0.2 MSI (msiexec exit 0). RMPCS.Core.dll 2.0.2.0 is present, and RMPCS.exe 1.0.2.0 starts and keeps running with no .NET runtime errors.
