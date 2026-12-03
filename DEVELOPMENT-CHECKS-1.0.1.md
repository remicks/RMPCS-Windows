# RMPCS 1.0.1 development checks

Run on 2026-12-03 on the development PC (Windows 11 Home 26300), Release build.

## Automated checks

- Core tests: 1,357 checks passed, including 17 new v1.0.1 checks. They cover DISM and SFC result explanations, repair notes in the maintenance runner and run summary, measuring previous Windows folders and the go-back window, old-installer name keys and matching, the scan rules, and re-checking files before removal.
- Elevated isolated UI suites, all passed: file tools 104 (6 new v1.0.1 UI checks), monitor 271, presentation 82, sidebar 195, theme 161, tray menu 37, setup wizard 17, health scan, and the light/dark page previews.
- The v1.0.1 UI checks confirm the following:
  - The new sections appear on Clean up & repair and Disk cleanup.
  - In test mode, the handlers never measure folders, open Settings, read Downloads or recycle files.
  - Installer rows start unselected and say how they matched.
  - Clearing finder results also clears old installers.

## Real-data dry runs (read-only)

- Old installers in Downloads: 949 installers over 30 days old in the top level of Downloads, and 192 match an installed app. A first version gave 245 matches, including false positives such as 7-Zip SFX wrappers, PalworldSaveTools matching "Palworld" and a vague "epic". Those were fixed by:
  - rejecting generic and archive product names;
  - allowing only digits or setup words after an app's name;
  - requiring file-name matches to fit a single app.
- Previous Windows files: C:\Windows.old, C:\$WINDOWS.~BT and C:\$Windows.~WS are not present on this PC, so the "nothing found" summary was shown. Measuring was covered by the fixture tests.
- No files were removed in the real-data runs.
