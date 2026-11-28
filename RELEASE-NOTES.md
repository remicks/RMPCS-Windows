RMPCS v0.13.13 - Minimal themes, fonts and consistency

- Add five minimal theme palettes: Mono, Ink & Paper, Sage, Clay and Lilac Haze (19 in total). Each uses low-saturation neutral surfaces with one restrained accent, in both Light and Dark, and meets the same text, border and switch contrast rules as the other coordinated palettes.
- Add five clean bundled fonts: Outfit, Sora, IBM Plex Sans, Source Sans 3 and Montserrat (13 bundled plus Windows system). Each has its own description in Settings.
- Show a one-line description under every page title, so each page explains itself. The tray behavior hint moved to the Hide to tray buttons' tooltip.

Consistency: standalone buttons now share the same full width, spacing and padding across pages and Settings, and stacked buttons no longer touch. All 40 Help topics were checked against the interface; outdated labels (for example Select all tools, Unlock widgets for repositioning, Keep result for comparison, Cancel a pending Windows restart), page names, theme/font counts, the Settings section list, the tray menu and the setup wizard were corrected.

Fonts are unmodified static Regular and SemiBold TrueType files from the official Outfit, Sora, IBM Plex, Adobe Source Sans and Montserrat repositories at pinned revisions, under the SIL Open Font License 1.1. Each file's SHA-256 matched the previously recorded provenance; Assets/Fonts/SOURCES.json and THIRD-PARTY-NOTICES.md list sources, revisions and hashes. Fonts are application resources and are not installed into Windows or downloaded at runtime.

Validation: core checks cover the new palettes' contrast in Light and Dark, font persistence and undo, page descriptions, and new guards that keep Help from drifting from the interface. WPF checks confirm every bundled family resolves its Regular and SemiBold faces from the app's resources, licenses are packaged, and all 19 palettes apply. Every page was rendered and reviewed. Core, installer, bootstrap, drive, monitoring, sidebar, theme, presentation, setup-wizard and tray-menu suites passed. Supervised High Contrast, DPI and screen-reader review remains necessary.

Includes RMPCS-Setup-0.13.13-x64.exe, standalone MSI, portable ZIP, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading.

Unsigned development prerelease.
