RMPCS v0.14.9 - System overlay page, tray order and installer sensor option

- The system overlay has its own page: Monitoring > System overlay in the menu tree. All overlay, display-style and temperature-source settings moved there unchanged. Settings keeps a "Realtime system overlay" pointer with an Open System overlay page button, and the overlay's right-click "Overlay settings…" opens the new page. Like Settings, the page is disabled while a task runs and keeps the activity log compact.
- Tray right-click menu order: Open RMPCS, Show / hide system overlay, then Check for updates.
- EXE setup: the "Review / install optional temperature sensor package" option is greyed out and reads "Temperature sensor driver already installed" when PawnIO 2.2.0 or newer is registered with Windows (the same rule RMPCS uses). In-app sensors are still set up later from Monitoring > System overlay > Temperature sources.
- Help, setup and offline-package text now point to Monitoring > System overlay.

Validation: core checks (904) passed, including page, description and menu-tree consistency. In a test session the tray (new order), monitoring, sidebar (now covering the new page), setup-wizard, drive and file-tools UI suites passed, and the new page, Settings pointer and installer options page rendered correctly; the installer showed the greyed-out option on a PC with PawnIO 2.2.0 installed. The full UI set runs with administrator rights in the release build.

Includes standard setup EXE, MSI, portable ZIP, offline setup EXE, offline-portable ZIP with Redist, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
