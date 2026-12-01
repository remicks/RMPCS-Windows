RMPCS v0.14.11 - Navigation icons, tray status and Pause care

New
- Navigation: the left navigation now matches RustyLlama. Groups are small capital headers, every page has its own icon, and the current page is marked with an accent bar. All pages fit at the default window size; keyboard use, Back (Alt+Left) and the sidebar page picker work as before.
- Tray status icon: the tray icon shows a blue badge while a task runs, a red badge when a run needs review (cleared when you open RMPCS) and a grey pause badge while automatic care is paused. The tooltip names the state.
- Pause automatic care: a persistent switch in the tray menu and at the bottom of the navigation. While paused, scheduled maintenance is skipped and logged as "No maintenance started"; manual tools keep working. If the pause setting cannot be read, scheduled runs skip rather than run. Pausing sends no notifications.
- Window options (Settings > Window, notifications & defaults): Show RMPCS on the taskbar (on; when off, minimizing goes to the tray, and the button stays if the tray icon is unavailable), Ask before exiting RMPCS (off) and Remember window size and position (on; placed back on a visible monitor, not used in sidebar mode).
- Navigation footer: Pause care and the app version.

Notes
- Window position and the pause state are stored for the current Windows account beside the preferences, so changing them does not replace the one-step Settings undo.
- Restore previous version (from RustyLlama) is not included: RMPCS updates through Windows Installer, which blocks downgrades by design.
- Mandatory administrator launch remains enabled.

Validation
- Release app build: zero warnings/errors.
- 955 core checks, including tray-state precedence, pause-value handling, window-bounds parsing and preference compatibility with earlier versions.
- 756 admin UI checks across monitor (265), presentation (82), sidebar on three displays (195), theme (161), tray menu (36, including the pause item, drawn status icons and the navigation footer) and setup wizard (17). Light and dark navigation previews reviewed.
- Not yet covered: VM upgrade from v0.14.10, a live scheduled run while paused, and the status badges in a real notification area at each DPI.
