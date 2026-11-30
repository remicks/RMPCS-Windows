# Settings backup and disk cleanup policies (v0.14.0)

These tools are manual only. They are not added to one-click maintenance, startup or schedules. No files or apps are selected automatically. Cleanup is permanent and bypasses the Recycle Bin; keep backups. RMPCS never terminates apps to clean them.

## Settings portability

Settings > Settings backup & restore exports saved per-Windows-user preferences to a new local JSON file. Both installed and portable RMPCS use the same format and settings store. This is preference migration, not a full system or application backup. Logs, startup registrations, schedules, administrator mode, optional drivers and setup completion are excluded. Export never overwrites an existing file. Linked/network paths are rejected; choose a local or removable drive. Drive-root filenames are allowed for backup files, unlike recursive cleanup targets.

The schema is versioned, bounded to 256 KiB and uses a SHA-256 checksum to detect accidental damage. The checksum is not authentication and the file is not encrypted. Only restore trusted backups. Custom command paths/arguments are private and omitted by default; export and import each require explicit inclusion. Restore displays a review before saving, forces confirmation for power actions, and disables automatic update checks, overlay auto-show/hotkeys, temperature reads and sidebar docking. Imported commands are never executed. Normalization restricts values to supported options. Preference undo remains available. A different administrator identity has a different settings store.

## Duplicate personal files

Choose a personal-data folder, not a whole drive. System, Program Files, ProgramData, current-user AppData and RMPCS folders are rejected. Recursive inventory skips protected/hidden files, cloud placeholders, reparse paths, recognized game/project directories, dot directories, and directories with common project/program markers. This cannot recognize every application layout. Never target software/game assets simply because they have a supported extension: an app may require the same content in multiple locations.

Supported extensions: jpg/jpeg/png/gif/webp/bmp/tif/tiff/heic, mp3/wav/flac/aac/m4a/ogg, mp4/mkv/mov/avi, pdf/txt/csv/docx/xlsx/pptx/odt/ods, zip/7z/rar. Programs, databases and settings formats are excluded. Empty files are skipped. Inventory is bounded to 20,000 files, 50,000 entries and two minutes; hashing to 256 MiB per file, 2 GiB per scan and 2,000 extra copies. Partial results are labeled. This is intentionally a limited first release; type/size filter controls can be added later.

Size and SHA-256 identify candidates. One retained copy per group is fixed; only extra copies can be checked. Before removal, final handle paths, volume/file identities, size, creation/write times, attributes and single-link count must still match. Files with additional NTFS data streams are rejected. Retained and candidate handles deny ordinary writes, renames and deletion while fresh hashes and a byte-for-byte comparison run. Deletion uses the validated candidate handle. Changed or in-use files are skipped. No directories are deleted. Content equality says nothing about whether either path is needed; metadata and location are not interchangeable. Logical size is not a guarantee of physical disk space reclaimed. Privileged/kernel or pre-existing mapped writes are outside ordinary file-sharing guarantees.

Cancel is observed between files/read blocks. Completed removals remain permanent. A new scan is required after removal, cancellation or failure. Preview IDs are held in memory and cannot authorize unrelated paths.

## Reviewed app cache targets

Checkboxes cover these standard stable Windows layouts for the identity running RMPCS:

| App | Base | Allowed cache folders |
| --- | --- | --- |
| Chrome | LocalAppData/Google/Chrome/User Data/Default or Profile N | Cache/Cache_Data, Code Cache, GPUCache |
| Edge | LocalAppData/Microsoft/Edge/User Data/Default or Profile N | Cache/Cache_Data, Code Cache, GPUCache |
| Firefox | LocalAppData/Mozilla/Firefox/Profiles/profile | cache2/entries |
| Discord | AppData/discord | Cache/Cache_Data, Code Cache, GPUCache |
| VS Code | AppData/Code | Cache/Cache_Data, Code Cache, GPUCache |

No profile root, broad AppData reset, cookies, saved logins, history, extensions, settings, downloads, saved work or databases are targeted. Unsupported/portable/custom app layouts are skipped rather than guessed. This restriction concerns the apps being cleaned; RMPCS itself can be portable. Redirected roots outside the current profile and linked ancestors are rejected. A maximum of 64 profile directories is examined per app; at most 10,000 eligible files are previewed, with bounded per-root inventories. Missing cache folders produce an empty result.

Both creation and write timestamps must be older than seven days. Before scan, after scan and before each removal, the known app process names must be absent; detection errors fail closed. This is conservative across sessions. RMPCS never kills a process. Another process may start after a check: keep apps fully closed until cleanup finishes. Handle-based deletion rechecks age, containment, links and protected attributes; locked/recent files are skipped. No directories are deleted. Cache removal can discard offline cached content and make subsequent loads slower; do not treat caches as backups. Timestamp-preserving external changes and app-specific behavior cannot be universally detected. Policies should be reviewed as upstream apps change.

Primary references for cache boundaries:

- [Electron app paths and sessionData](https://www.electronjs.org/docs/latest/api/app): user/session data contains important profiles, cookies and state; only specific cache subdirectories are eligible.
- [Chromium user-data directories](https://chromium.googlesource.com/chromium/src/+/HEAD/docs/user_data_dir.md).
- [Firefox HTTP cache](https://firefox-source-docs.mozilla.org/networking/cache2/doc.html) and [Firefox profile paths](https://firefox-source-docs.mozilla.org/toolkit/profile/).
- [Discord official troubleshooting](https://support.discord.com/hc/en-us/articles/115004307527--Windows-Corrupt-Installation).
- [VS Code FAQ](https://code.visualstudio.com/docs/supporting/faq) discusses rebuilding GPUCache.

Validation uses isolated local fixtures and synthetic UI state. It does not reset real app profiles, clean real user files, install drivers or prove every third-party version/layout. Supervised disposable-profile, upgrade, accessibility and hardware testing remains necessary.

## v0.14.10 cache review additions

Fixed stable Brave Browser profiles and standard Code Insiders use the same narrow Chromium/Electron subfolder allowlists. No whole-profile, Local Storage, IndexedDB, Service Worker, extension, session or settings cleanup is introduced. Both timestamps must be older than seven days and the app must be closed. The path preview shows up to 500 eligible paths and explicitly identifies truncation, skipped entries and partial scans. Preview totals are logical sizes, not a promise of recovered disk space. Category descriptions explain rebuilding cost and possible offline-cache loss. Nothing is selected automatically.
