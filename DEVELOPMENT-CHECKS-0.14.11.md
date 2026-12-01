# v0.14.11 development checks

Base source: GitHub main `dea39c4b41ad7e3e60ff91bb4941fd0bc6c561bc` (v0.14.10).

Ported from RustyLlama: grouped navigation with icons, a tray icon that shows status, Pause automatic care (RustyLlama's Gaming mode, for PC care), taskbar-button / exit-confirmation / window-memory options and a navigation footer. RustyLlama's Restore previous version was not ported: RMPCS updates through Windows Installer, which blocks downgrades, and the portable build has no in-place updater.

Completed locally:

- Release app build without warnings or errors.
- 955 core checks. New: every page has a distinct Fluent/MDL2 icon and groups are icon-free headers; tray look precedence (running, needs review, paused, ready) and tooltips; only NeedsReview marks the icon; pause values (missing/0/1 known, anything else unknown so scheduled care skips); window-bounds round-trip and rejection of corrupt or impossible values; new preference defaults and compatibility with preferences saved by earlier versions.
- Admin UI checks (run elevated with `dotnet RMPCS.dll`): monitor 265, presentation 82, sidebar 195 across three displays with live shell reservation, theme 161, tray menu 36 and setup wizard 17. Tray menu checks cover the pause item order, toggle, Resume label and disabled unknown state; drawn Busy/Attention/Paused icons at 32 and 16 pixels; the tray look switching; and the navigation footer toggle and version. Test sessions write no preferences, pause state or window position.
- Light and dark previews: all 13 pages and the one-row footer fit at the default window size.

Still required on a VM or test PC:

- Upgrade from v0.14.10 with preserved preferences; first launch opens centered, later launches at the remembered position, including after a monitor is disconnected.
- A scheduled run while paused (expect a "No maintenance started" log and no notice) and after resuming.
- Red badge after a scheduled run that needs review, cleared when RMPCS is opened; badges at 100-200% scaling in light and dark taskbars.
- Taskbar button off with minimize/close behavior, and Ask before exiting from the tray, Quit RMPCS and the title-bar close.
