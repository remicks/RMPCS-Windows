RMPCS v0.14.4 - Transparent overlay right-click fix

- Fix: with Fully transparent background on, right-clicking the overlay or a widget only worked directly on metric text, so the options menu was hard to reach. Windows passes clicks through fully transparent pixels of layered windows; the background now keeps an invisible trace of opacity (alpha 3 of 255) that still receives clicks at every opacity setting, so the right-click menu and dragging work across the whole overlay. The overlay looks the same. Click-through remains the only setting that passes clicks to windows underneath.

Validation: a new native check confirms Windows routes a click on an empty area of a transparent overlay to the overlay itself, locked and unlocked, at the lowest 50% opacity. The check fails with the previous fully transparent background and passes with the fix. Core, installer, bootstrap, drive, monitoring, sidebar, theme, presentation, setup-wizard, tray-menu and file-tools suites passed.

Includes standard setup EXE, MSI, portable ZIP, offline setup EXE, offline-portable ZIP with Redist, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
