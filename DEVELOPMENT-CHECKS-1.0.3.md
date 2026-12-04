# RMPCS 1.0.3 development checks

Run on 2026-12-03 on the development PC (Windows 11 Home 26300).

## What changed

One-step updates, modelled on RustyLlama's Install update.
- The app's two buttons (Download and verify setup, Run verified setup) are now one, **Install update**. It downloads and verifies the setup, re-hashes it from a held handle, writes a hand-off note, starts setup with `--update` and closes.
- Setup's `--update` mode (installer build only):
  - skips the welcome and options pages and keeps the saved desktop and Start Menu choices;
  - waits up to 60 seconds for RMPCS to close;
  - installs with its progress shown, then reopens RMPCS and closes itself;
  - on failure, stays open with the error and Retry.
- On the next launch, RMPCS reads the hand-off note once and shows "Updated from X to Y", or says that the update didn't finish.

## Checks

- `Build-Release.ps1` passed: 1,365 core checks (8 new in Version103Checks), the bootstrap self-tests (including `--update` argument parsing), the offline MSI verification and 80 installer checks.
- Elevated isolated UI suites, all passed: presentation, which now checks the single Install update button, monitor 271, sidebar 195, theme 161, tray menu 37, setup wizard 17, file tools 104, health scan, and the light and dark previews.
- Real upgrade on the dev PC, the installed 1.0.2 to a 1.0.3 build. The test started setup with `--update` while 1.0.2 was running, then closed 1.0.2:
  - setup waited and installed 1.0.3 (RMPCS.Core.dll 2.0.3.0);
  - setup reopened RMPCS 1.0.3, and RMPCS consumed the hand-off note;
  - no RMPCS runtime errors.
- Found in that test: setup reopened RMPCS but its window stayed open. `Close()` was called while setup was still marked busy, so the close guard cancelled it. It is fixed by queueing the close with `BeginInvoke`.
- The fix could not be re-run as a real upgrade on this PC. Each MSI build has a new product code, so a rebuilt 1.0.3 can't install over the earlier 1.0.3 build ("the same or a newer RMPCS version is installed"). Real updates always go to a higher version, so this doesn't affect users. The fix is first exercised end to end by the 1.0.3 to 1.0.4 update.
