RMPCS v2.0.10

- Scheduled care now rechecks automatic-care pause, the authorized window, workload freshness and other selected safeguards at mutation boundaries. Active Windows audio playback is detected through the correct native audio interface. An uncertain or changed condition stops new work rather than relying on a stale admission; already admitted work is not claimed to have been undone.
- Cleanup previews capture native file identity, size and creation/write timestamps. Cleanup skips items whose path, identity, age or eligibility no longer matches; it is not content hashing, so a same-size rewrite of the same file with its timestamps restored may still qualify. App-cache cleanup rechecks the chosen app's running state immediately before file disposition. Incomplete installed-app inventories no longer authorize leftover review as if they were complete.
- Name-based leftover-folder and empty-folder removal is intentionally paused because their scan results cannot prove ownership. Review remains available without recycling those folders; use Windows' own tools if you choose to remove them manually.
- Installer uninstall integration cleanup is separated from its read-only busy preflight and no longer sweeps unverified cache files. The exact machine-wide 2.0.9 → 2.0.10 quiet update path verifies the authenticated prior runtime and cleanup-script digests and preserves shortcut/admin choices; other versions should use ordinary Setup. Quiet refusal never falls through to a fresh install, repair, or uninstall.

Windows fixture QA exercised actual playback-safe scheduled composition with inert operations, paused production entry refusal, fresh installation, ordinary upgrade, missing-file repair, uninstall, post-transaction rollback, and all four quiet shortcut-choice combinations. An additional 58 native NTFS checks used the exact candidate app and core assemblies with disposable synthetic files, an inert app-process marker for cache cleanup, and an inert command for the process-start safeguard. Real cache catalog discovery and live maintenance were not run.

RMPCS v2.0.9

- Fixed startup of the saved system overlay when RMPCS starts hidden in the tray. Restoring the main window will not duplicate the overlay or undo a user's explicit hide. Failed hidden-window initialization remains retryable on main window load.
- Scheduled care now rechecks workload freshness, selected idle/AC conditions and the original deferral deadline before dispatch. Existing schedule definitions and user settings are preserved. Re-save a legacy schedule to record the app-level idle/AC recheck flags. New calls remain fail-closed on stale or unavailable evidence.
- Existing settings, opt-in temperature sharing, feed protections, and quiet-upgrade compatibility remain unchanged; use ordinary Setup.

RMPCS v2.0.7

- Added an optional local CPU/GPU overlay temperature feed from existing displayed selections only. No new sensor polling, provider or network traffic. Ambiguous/unavailable or expired readings remain unavailable. Sharing is off by default, tied to the local Windows account, and never enabled from an imported settings backup.
- Windows component cleanup and DISM/SFC repairs now refuse to start when servicing or Windows Update status is unknown, busy, or waiting for a restart. The checks are repeated immediately before relevant operations. SFC no longer follows a DISM result that requires a restart.
- Scheduled care rechecks pause and the authorized start window after workload checks and the read-only baseline snapshot. The pause setting and final run admission share a short lock, so a successful pause prevents a later scheduled admission without interrupting work already started.
- Quiet upgrade compatibility is unchanged; use ordinary Setup.

RMPCS v2.0.5

- An explicit Settings save or reset can replace corrupt preferences after keeping the original registry value as a backup. Ordinary reads and incidental saves do not overwrite corrupt settings.
- Selecting all visible installed apps or WinGet updates now refreshes the selection summary once rather than after every row.
- Update checks and downloads can be canceled before setup starts. Signed metadata has a separate 20-second deadline; release signatures and installer verification are still required.
- The app action queue distinguishes starting an uninstaller from opening Windows Settings or skipping an app. The next app still requires review.
- Preview selected maintenance explains tasks, prerequisites and skips without running work or scanning the PC.
- Added a repeatable overlay overhead measurement protocol and an offline frame-time comparison helper. No game FPS gain is claimed.
- This release does not grant a new quiet-update compatibility pair. Use ordinary Setup; the audited 2.0.3 → 2.0.4 capability stays pinned to that pair.
