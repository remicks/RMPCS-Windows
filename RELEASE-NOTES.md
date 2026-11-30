RMPCS v0.14.7 - Tray update check and launch fixes

- Add Check for updates to the tray icon's right-click menu, directly under Open RMPCS. It opens Settings > Updates and runs the same official GitHub release check as the Check for updates button. If the optional tray action "Check for RMPCS updates" was added in Settings, it is no longer listed twice.
- Fix: window placement added in v0.14.6 could crash RMPCS if Windows refused a window move or a monitor briefly reported no usable work area (for example while a display is disconnected). Placement is now best-effort and leaves the window where it is.
- Fix: declining the Windows administrator prompt when opening the portable copy showed a "RMPCS setup could not continue" error. It now simply leaves RMPCS closed, and setup shows a plain status line instead of a warning dialog.
- README download links now point to the current release (they still referenced v0.14.5).

Validation: new tray checks confirm Check for updates sits under Open RMPCS, runs the update check, and that the optional updates action is not repeated. Core checks (870) passed and the portable/setup bootstrap compiles with its .NET Framework compiler. Because RMPCS now requires administrator access, the WPF UI suites run in the elevated release build.

Includes standard setup EXE, MSI, portable ZIP, offline setup EXE, offline-portable ZIP with Redist, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
