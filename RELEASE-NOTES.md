RMPCS v0.14.0 - Settings backup and safer disk cleanup

- Back up and restore saved RMPCS settings from installed or portable copies, with a review, damage checks and optional custom-command transfer. Imported automatic monitoring, docking and update checks stay off until explicitly enabled again.
- Find duplicate personal files by content in a selected local folder. Nothing is preselected; individual extra copies require permanent-removal confirmation, a protected retained copy, fresh hashes and a byte-for-byte comparison before deletion.
- Preview and clean reviewed older caches for Chrome, Edge, Firefox, Discord and VS Code using app checkboxes. Apps must be closed; profile settings, logins, history, extensions and personal files are outside the cache targets.

Disk cleanup is a separate manual page under PC care, also available as a tray navigation action. Duplicate removal and cache cleanup are not added to startup, scheduling or one-click maintenance. Cancel stops at safe boundaries; completed deletions remain permanent and bypass the Recycle Bin. Back up important files first. Identical content does not establish that a file is unnecessary in both locations.

Settings backups are versioned, bounded, unencrypted JSON. Checksums detect accidental damage, not authenticity. Custom commands are omitted by default and never run during restore. Windows startup registrations, schedules, administrator preferences, drivers, logs and wizard completion are not transferred. Preference undo remains available.

This first duplicate scanner supports common document/media/archive formats with conservative exclusions and bounded scans: 20,000 files, 50,000 entries, 256 MiB per file, 2 GiB hashed and 2,000 extra copies. Extra data streams, hard links, cloud/reparse paths, protected and changed files are skipped. Recognized program/project/game directories are excluded, but choose personal folders only. Type/size controls and additional reviewed cache policies are future extensions. Cache candidates must have creation and write times older than seven days; unsupported/portable app layouts are skipped rather than guessed. Caches rebuild, first loads can be slower and offline cache content can be lost.

Help includes backup/restore and both cleanup walkthroughs. FILE-CLEANUP-SECURITY.md documents exact targets, limits, source references and residual risks, and accompanies every app payload. Existing drive, monitoring, setup, theme, tray and installer functionality remains available.

Validation uses isolated fixtures and synthetic UI state, including changed/locked copies, additional streams, hard links, retained-copy protection, cancellation, malformed backups and adjacent profile-setting preservation. Core, installer, bootstrap and WPF self-checks run during packaging. Real personal files and app caches are not cleaned during tests. Supervised disposable-profile, clean-machine, accessibility and upgrade validation remains necessary; no guarantee of universal third-party app compatibility.

Includes RMPCS-Setup-0.14.0-x64.exe, standalone MSI, portable ZIP, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
