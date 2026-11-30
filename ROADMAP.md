# RMPCS roadmap

Current build: v0.14.7 adds Check for updates to the tray menu and fixes launcher cancellation and window-placement crash risks. v0.14.6 fixed the 1024 x 768 window placement and wizard startup guidance found during VM testing, and requires administrator access on every launch. Sign-in startup requests approval through a dedicated launcher. The supervised VM upgrade, small-screen placement, wizard guidance and UAC cancellation/retry checks passed; startup verification was completed by the user. Broader all-user/portable startup and multi-monitor/high-DPI coverage remain follow-ups. See VM-TEST-RESULTS.md for validation scope.

Current build: v0.14.5 stops overlay setting changes from restarting hardware temperature sensors, limits sensor polling to selected hardware, and speeds up temp-file, personal-file, duplicate and app-cache scans without relaxing their safety checks. v0.14.4 fixed right-click and drag on a fully transparent overlay. v0.14.3 added a right-click options menu on the overlay and widgets, a full-height navigation layout with the activity log beneath the page, and fixes the Windows startup status error when no older sign-in task exists. v0.14.2 added Windows startup controls, tray click toggling and the embedded activity log. v0.14.1 added separate offline setup and offline-portable distributions with bundled prerequisites on every release. Supervised clean-machine offline installation/upgrade/reboot testing, including Windows trust-cache availability, remains necessary. v0.14.0 adds portable-compatible preference backup/restore, guarded duplicate personal-file cleanup and reviewed app-cache checkboxes. Future cleanup extensions can add file-type/size filters and additional reviewed cache policies; never expand to whole-profile resets or automatic duplicate removal. v0.13.13 adds five minimal theme palettes and five minimal bundled fonts, per-page descriptions, consistent button layout and corrected Help topics. v0.13.12 added configurable tray menu actions: 90 built-in Windows tools, settings pages, folders, power and quick actions, RMPCS pages and up to 16 custom commands, with optional submenus; programs and custom commands run unelevated via the desktop shell. v0.13.11 added the first test build of the first-run setup wizard. v0.13.10 fixed split repair-tool log lines and hardens the maintenance lock, runtime download TLS and sensor-component folder checks, with faster cleanup previews. v0.13.9 added labeled drive names, beginner-friendly controls and opt-in technical names/details. v0.13.8 added shared optional sensor setup from EXE/MSI/Settings and expanded offline setup/troubleshooting Help, on top of v0.13.7: selectable local temperature providers, reviewed opt-in sensor-driver setup, transparent backgrounds, independent metric widgets and categorized function trees. Independent numbers, circles, value circles, bars and graphs remain available. The v0.13.5 monitoring safeguards, manual setup-guide preview, guarded drive optimization and previous fixes remain available.

## First-run guide follow-up

v0.13.11 test build: versioned per-Windows-identity completion record; new identities are offered the wizard once while existing users are not interrupted; an interface draft (appearance, tray, start page, updates, technical names, notices, pre-repair restore point) with live appearance preview, a review screen and save-before-marker ordering; Later, Skip and rerun from Settings. Save failure preserves previous preferences and does not mark setup complete. No elevation, sign-in task registration, cleanup, driver downloads, monitoring or drive optimization.

Remaining wizard validation: overlay/monitoring choices in the draft, sidebar choices, a real first-run pass on clean Windows accounts (portable and installed, standard and administrator sessions), screen-reader and keyboard-only review, and High Contrast/DPI checks of the wizard window.

Overlay follow-up validation: physical input pass-through, global-hotkey conflicts, monitor disconnect/DPI changes, long-session overhead and accessibility. Driver-backed temperatures also need supervised disposable-machine installation/reboot/uninstall, representative hardware and anti-cheat compatibility checks. No automatic latest-driver downloads or Windows security bypasses. FPS and broader GPU metrics remain deferred.

Existing diagnostics, verified restore-point requests, preference undo, guarded scheduling, reports, archives and update checks remain available. See README and release notes for scope and validation limits.

## Next priorities

1. Supervised clean-machine, runtime, upgrade and uninstall testing.
   Drive optimization also needs supervised real HDD/SSD, error, concurrent Windows optimizer and power-transition tests on disposable storage. Do not broaden storage support without native topology validation.
2. Native startup/task switch behavior, system-theme and High Contrast transitions, keyboard/assistive-technology use and multi-monitor/DPI validation.
3. Restore-point availability/frequency-limit testing and real workload/scheduling scenarios.
4. Broader native integration coverage for recovery, reports and scheduled notifications.
5. Drive-health/filesystem checks and supported Windows component cleanup.
6. Broader startup coverage with explicit Windows approval/startup-folder handling.
7. Optional Degenerates Inc. artwork that preserves a clean, readable UI.

Automated checks do not replace live Windows validation. No performance or repair-success guarantee is made.
