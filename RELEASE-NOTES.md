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
