# Development checks for 1.0.10

v1.0.10 restyles the setup program (still WinForms, `Bootstrap/`) to match the family's setups: a left brand panel (RMPCS name, "Bad Decisions. Great PC maintenance.", logo, version, "Needs administrator rights."), RMPCS's own default palette (Crimson Red on the app's dark or light surfaces, following the Windows app mode) and the bundled Barlow font, switch toggles, and four pages: Welcome, Where and how, Installing (progress bar and live log) and All set.

## What stays the same

- MSI UpgradeCode `{C19B49F3-55BC-4427-AE35-3E1E27B732A5}`, install folder and product registration (RMPCS.Packaging untouched).
- `--update` one-step path, signed `SHA256SUMS.txt` flow, offline setup and offline portable.
- "RMPCS is still open" stays on the Installing page with Retry.

## New behaviour

- Welcome says when an installed RMPCS will be updated (or repaired) and that settings are kept.
- Where and how adds "Start RMPCS in the tray when I sign in to Windows", written exactly as RMPCS Settings writes it (current user's Run value `RustysPCToolkit`), changed only when the switch is changed and never in update mode. An existing all-users entry shows as on and locked.
- Sign-in startup and temperature sensor failures are listed on All set; RMPCS stays installed. The sensor failure no longer opens a message box.

## Automated checks

- `--progress-ui-check` (setup 46, portable 37, offline setup 46, offline portable 37) now also checks every page's controls fit (including every hint variant on Where and how, whether or not PawnIO or an all-users startup entry is present), the header text fits, Cancel/Back/Next order, button labels per page, the live log, the Retry page and an optional-part problem on All set. It saves a screenshot of each page next to its report (`*-1-welcome.png`, `-2-options.png`, `-3-installing.png`, `-3b-retry.png`, `-4-done.png`).
- `Build-Release.ps1`: passed. Core tests 1,408; installer checks 80; bootstrap self-tests; all administrator UI suites.

## CI fix

- The first v1.0.10 workflow run failed at setup UI check 7: on the GitHub runner (no PawnIO) the sensor hint wrapped to two lines in a fixed one-line label. Hint labels now size to their text, the hint is shorter, and the check lays out every hint variant. No draft or release was created by the failed run.

## Real update

- Installed 1.0.9 → `RMPCS-Setup-1.0.10-x64.exe --update` (elevated): exit 0, `RMPCS.exe` 1.0.10.0, `RMPCS.Core.dll` 2.0.10.0, RMPCS reopened and responding.
- `MsiEnumRelatedProducts` route (WindowsInstaller `RelatedProducts` for the UpgradeCode) reports 1.0.10, so DegenHub still detects it.
