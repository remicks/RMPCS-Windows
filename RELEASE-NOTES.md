RMPCS v0.14.6 - Window placement and required administrator access

- Keep the main window inside the monitor work area on first launch, tray restore and display/DPI changes. Fix the clipped title bar and navigation reproduced at 1024 x 768.
- Correct setup wizard step 3 to point to Settings > Installation & automation for Windows startup.
- Require administrator access for installed and portable copies. Windows UAC remains active; cancelling stops launch, with no standard-session fallback. Administrator mode can no longer be disabled or undone.
- Include RMPCS.Startup.exe so sign-in startup requests UAC approval before opening the visible or tray-only app. Matching current-user and machine Run entries migrate on first launch; other users should open the updated app once or reapply startup. Keep the launcher beside RMPCS.exe.
- Update setup, Help and uninstall handling. Windows tools and custom tray commands retain their normal desktop-shell handoff.

Validation: 866 core checks, MSI payload verification, 80 installer regression checks, setup/portable bootstrap checks, progress UI checks, embedded manifest verification and invalid-launcher-argument checks passed. Supervised Windows 11 VM tests passed the 0.14.5-to-0.14.6 upgrade, saved-theme retention, corrected initial placement, corrected wizard guidance, UAC cancellation/retry and read-only diagnostics. The user separately completed startup verification and approved publication. See VM-TEST-RESULTS.md for scope and broader follow-ups.

Unsigned development prerelease. Optional sensors remain opt-in. UAC approval is required at sign-in even with launch-to-tray selected. No credentials are stored and no Windows protection is disabled.
