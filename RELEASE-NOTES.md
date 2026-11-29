RMPCS v0.14.5 - Overlay sensor stutter fix

- Fix PC-wide stutter and unresponsiveness when adjusting overlay settings with in-app hardware temperatures in use. Every overlay change (opacity, text size, font, transparency, position, display styles, widgets and others) closed the LibreHardwareMonitor sensor library and reopened it on the next reading, re-probing the CPU, GPU and motherboard through the PawnIO driver each time. Sensors now stay open across appearance and layout changes and restart only when temperature sources, in-app reads or temperature display change, or when the overlay is hidden.
- Sensor polling now updates only the hardware that hosts the selected temperature sensors, after one full pass when the library opens. Unselected GPU, motherboard and CPU devices are no longer re-read through the driver every five seconds. Discovery still reads all hardware.
- Overlay gauges skip redrawing when a value has not changed.

Measurements on the development PC (Ryzen 7 9800X3D, 32 GB): overlay changes from Settings, Apply, Show/hide and the right-click menu completed in 1-85 ms with no UI stall over 100 ms; real mouse right-click menus and drags stayed responsive; no handle growth over repeated changes; live sampling takes about 6 ms per read on a background thread with 30 network adapters; the idle overlay uses about 2-12% of one CPU core. The sensor-library restart could not be timed here because it requires an administrator session with the optional components.

Validation: a new check confirms appearance, layout and display-style changes keep sensors open while source, in-app read and enablement changes restart them; it fails with the previous behavior. Core, installer, bootstrap, drive, monitoring, sidebar, theme, presentation, setup-wizard, tray-menu and file-tools suites passed.

Includes standard setup EXE, MSI, portable ZIP, offline setup EXE, offline-portable ZIP with Redist, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading. Unsigned development prerelease.
