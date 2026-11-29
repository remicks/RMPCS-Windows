RMPCS v0.14.3 - Overlay right-click options and layout fixes

- Right-click the system overlay or any separate widget for quick options: lock, always on top, transparent background, separate widgets, click-through, metrics, display style (applied to every visible metric), update interval, text size, width, opacity, font, network scale, position and display, plus Overlay settings… and Hide. Choices apply and save immediately through the same path as Apply overlay settings; dragged positions and widget locks are kept, and automatic display on launch is unchanged. The menu is unavailable while click-through is on; turn it off in Settings.
- The left navigation now runs the full window height; the activity log sits only beneath the page and lines up with its edge.
- Saving the setup wizard, or any message logged on Settings or Help, no longer expands the activity log over the page.
- Fix "Startup status unavailable: The system cannot find the file specified (0x80070002)" in Settings > Installation & automation when no older sign-in task exists. Removing a missing task is handled the same way.
- Themed menus show a check mark beside the current choice.

Validation: new checks cover every overlay menu group, current-value marks, single-setting changes, display-style rules, widget-mode choices, menus and submenus opening, menu changes reaching Settings, the wizard save keeping the log compact, and the navigation/log layout. Core, installer, bootstrap, drive, monitoring, sidebar, theme, presentation, setup-wizard, tray-menu and file-tools suites passed. Right-click behavior on a live non-activating overlay and the startup panel in a real administrator session still need supervised confirmation.

Includes standard setup EXE, MSI, portable ZIP, offline setup EXE, offline-portable ZIP with Redist, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
