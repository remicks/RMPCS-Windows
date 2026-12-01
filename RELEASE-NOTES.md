RMPCS v0.14.14 - Unified setup and desktop overlay

- The normal and offline Setup EXEs use a dark RMPCS wizard with installation progress in the same window. Windows Installer remains the internal engine for upgrades, repair, rollback and uninstall; the separate MSI download has been retired.
- Setup requests administrator approval at launch. The verified Microsoft runtime installs in the background after consent; optional temperature-driver review/vendor setup remains separate and opt-in.
- Added Pin to desktop to overlay Settings and the right-click menu. It keeps the overlay and detached widgets behind ordinary application windows and excludes Always on top.
- Removed overlay scale captions and the routine status footer. Scale explanations remain in hover text; stale-reading warnings remain visible.
- Moved the in-app sensor-read permission, component setup and discovery status above the sensor list. Empty lists explain the next step. Discovery validates all pinned libraries, allows 30 seconds for initialization, resets stale category filters and reports specific failures.
- Sensor setup stays available to verify the libraries even when PawnIO is already installed. Monitoring and low-level reads still require separate opt-in.

Verification and remaining live checks are recorded in DEVELOPMENT-CHECKS-0.14.14.md.
