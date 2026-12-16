RMPCS v2.0.2

- **Signed installed-file inventory.** The release includes the exact inventory shipped inside both Setup variants. Verified launchers can check the installed files against the signed release without downloading either Setup executable.
- **Update history stays accurate.** "Updates started from RMPCS" changes only after WinGet finishes its report. A failed, refused or unreadable check no longer marks waiting apps as Updated, and apps WinGet lists only for explicit targeting stay pending.
- **Start in tray shows your previous setting.** If you used the older sign-in-only tray option, the switch shows a dash and says so.
- **Screen readers hear the cleanup estimate** and are told when it's ready.
- **Problem drafts redact more.** Account SIDs, your domain name and other users' folders are replaced too. The draft window has Copy draft.
- **Fewer leftover setup files.** RMPCS tidies verified update setups at each start, keeping the running version's, any newer one and the newest older one. Uninstalling removes `%ProgramFiles%\RMPCS-Updates`.
- Several Settings labels now name the right section of the unified Settings.
- **Updating:** Settings > Updates verifies the signed checksum list before installing.
