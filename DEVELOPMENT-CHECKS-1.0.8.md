# RMPCS 1.0.8 development checks

Release: safety fixes and simpler settings, from the v1.0.7 +opt review (security items and high-impact items).

## Automated

- `Build-Release.ps1`: 1,390 core checks (10 new in `Version108Checks`), 0 build errors, bootstrap self-tests, offline MSI verification and 80 installer version, upgrade, native-condition and corruption-regression checks passed.
- Administrator UI suites (isolated test mode): monitor, presentation, sidebar, theme, tray menu, setup wizard, file tools (124 checks, 12 new in `VerifyVersion108Ui`), read-only health scan, and light/dark previews all passed.
- New checks cover:
  - copying old files refuses folder links, oversized files and existing copies, and deletes the old update note only through a checked handle;
  - all files RMPCS writes as administrator resolve inside `ProgramData\RMPCS\Users\<SID>`;
  - Recycle Bin parent-folder locks block renaming a parent and refuse a path through a junction;
  - schedule hour/minute pickers, Day hidden for daily, one combined confirmation, Save schedule only while on;
  - Save settings detects a changed Windows startup choice and leaves it alone when unchanged; the old Apply and reverse-link buttons are gone.

## Manual

- **Parent-folder lock:** a list-folder handle without delete sharing blocks renaming the parent, and `SHFileOperation` still moves the child to the Recycle Bin (one 1-byte temp fixture file went to the Recycle Bin during this test). The first version used an attributes-only handle, which Windows' sharing rules ignore; the UI check caught it.
- **Uninstall cleanup command:** the new `-Command` form runs the script under a `Restricted` execution policy, passes `-InstallRoot` correctly, exits 0 on success and 1 when the script throws.
- **Real upgrade on the development PC:** installed 1.0.7 → `RMPCS-Setup-1.0.8-x64.exe --update`. Setup exited 0, 1.0.8 is registered, and RMPCS reopened and responds.
  - 7 files were copied from `%LocalAppData%\RMPCS` (health history, installed-app memory, startup badges, a simulated 1.0.7 update note and 3 logs).
  - The old update note was removed; the copied note was read and cleared on launch.
  - The new folder is owned by Administrators, with SYSTEM and Administrators full control and the signed-in account read-only, and no inherited entries.

## Not verified

- The optional PawnIO driver setup now starts through the desktop shell. PawnIO is already installed here, so RMPCS skips its setup and the new launch path did not run on real hardware.
- Uninstall under an AllSigned Group Policy was not tested on a policy-managed machine.
