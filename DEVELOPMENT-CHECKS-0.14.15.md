# RMPCS 0.14.15 installer hotfix verification

Root cause: the new external Windows Installer handler classified native INFO (0x04000000) as a modal error and classified WARNING as an error, while missing ERROR (0x01000000). Routine Logging started and Action ended diagnostics therefore produced repeated error boxes. The fix uses named native constants and routes INFO directly to a handled response without a dialog or failure-state mutation.

Verified Microsoft definitions: https://source.dot.net/Microsoft.Win32.Msi/InstallMessage.cs.html and https://learn.microsoft.com/en-us/windows/win32/msi/parsing-windows-installer-messages .

- Release app publish succeeded without warnings/errors; version 0.14.15.
- MSI payload/version verification and all 80 installer version, upgrade/native-condition and corruption-regression checks passed. No install, repair, removal or custom action ran.
- Setup/portable bootstrap self-checks passed (33/32).
- Setup/portable progress and callback regression suites passed (29 each). Includes Logging started, 2,000 Action ended INFO callbacks, true error/warning/fatal/user/disk-space messages, preservation of an earlier failure, native source delegation, forward/reverse progress, one-time cancellation, and restart/finish protections. Dialog categories used a recording delegate; no errors were hidden or real MSI transactions executed.
- Read-only inspection of the user's installed copy found EXE/DLL version 0.14.14, 29/29 matching installed manifest entries, and no msiexec processes at that time. This establishes payload consistency; it does not prove full MSI transaction/registration completion. No registry edits, uninstall, live repair or settings changes were made.

The new 0.14.15 setup can perform the normal upgrade from 0.14.14. Live elevated upgrade/repair must still be checked. Offline distributions share this setup source and are built in release CI; no local Redist inputs were available. Not published by this fix task.
