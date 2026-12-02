# RMPCS 0.14.19 uninstall and app update verification

Added Uninstall selected app and Update selected app on System > Installed apps. Both start one app's own program after the user confirms the exact command, as the signed-in desktop user through the Windows shell. RMPCS's administrator token is never passed to third-party uninstallers or installers, and a failed shell hand-off starts nothing. AGENTS.md now records this rule.

Validation:
- Release build succeeded with zero warnings and errors.
- Core suite: 1,112 checks passed, including uninstall planning (System32 msiexec /x for Windows Installer products, conversion of registered msiexec /I commands, quoted and unquoted paths with spaces, shortest existing .exe prefix, refusal of script hosts, silent switches, missing/relative/network/non-canonical paths, control characters, oversized commands, NoRemove, packaged apps and RMPCS itself) and WinGet parsing (progress characters, column alignment, truncated identifiers, summary lines, explicit-targeting tables, identifier injection and exact interactive upgrade arguments without agreement-accepting or silent options).
- Real-data dry runs on the developer PC, read-only: 254 registered uninstall commands planned (34 through msiexec) and 5 refused for the documented reasons; all 11 rows of a live `winget list --upgrade-available` report parsed with nothing skipped. Nothing was uninstalled or updated.
- Installed apps UI checks (part of the file-tools suite, 27 checks): the uninstall button stays disabled until an app is selected, isolated mode never starts an uninstaller, WinGet or a registry watch, readable rows populate the update list, and empty reports clear it.
- Existing admin UI suites: monitoring/native windows 271, overlay layout 35, gaming 9, navigation/pause 14, presentation 82, startup tabs 38, sidebar 195 across 3 displays, theme 161, tray menu 37, setup wizard 17; light and dark previews rendered.

Remaining hands-on validation: live uninstalls (MSI, Inno Setup and NSIS sample apps) and a live WinGet update in the VM, including UAC prompts from the shell-launched processes, the registry watch noticing removal, and a standard-user session with separate administrator credentials.
