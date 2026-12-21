RMPCS v2.0.5

- An explicit Settings save or reset can replace corrupt preferences after keeping the original registry value as a backup. Ordinary reads and incidental saves do not overwrite corrupt settings.
- Selecting all visible installed apps or WinGet updates now refreshes the selection summary once rather than after every row.
- Update checks and downloads can be canceled before setup starts. Signed metadata has a separate 20-second deadline; release signatures and installer verification are still required.
- The app action queue distinguishes starting an uninstaller from opening Windows Settings or skipping an app. The next app still requires review.
- Preview selected maintenance explains tasks, prerequisites and skips without running work or scanning the PC.
- Added a repeatable overlay overhead measurement protocol and an offline frame-time comparison helper. No game FPS gain is claimed.
- This release does not grant a new quiet-update compatibility pair. Use ordinary Setup; the audited 2.0.3 → 2.0.4 capability stays pinned to that pair.
