# RMPCS 0.14.14 development verification

Implemented unified dark setup, desktop-pinned overlay and sensor discovery feedback. Not published.

- Release app build/publish: zero errors and warnings.
- Core suite: 993 checks passed. Junction fixture remains blocked by this environment.
- Overlay/guide UI and native-window suite: 271 checks passed, plus 9 gaming and 14 navigation checks. Synthetic metrics; no capture, networking, preferences saved or maintenance.
- A normal overlapping window covers the pinned overlay even after overlay reconfiguration. Native topmost style is cleared. Pin preference serialization and mutual exclusion with Always on top verified.
- Sensor empty category state and existing cross-provider selection retention verified. Discovery controls/status now precede the list; permission remains explicit. Hardware initialization was not performed by synthetic UI checks.
- MSI payload verification and 80 version/upgrade/native-condition/corruption regression checks passed without installation or custom actions.
- Normal setup and portable launcher: 33/32 bootstrap self-checks; 20 progress UI checks each, including forward/reverse progress, added ticks, repair properties and a one-time cancellation signal that lets rollback proceed.
- Setup option/progress previews generated and inspected. Mandatory administrator indicator remains disabled with a separate readable themed label.
- Windows Installer external UI follows Microsoft's MsiSetExternalUI contract with internal UI disabled; cancellation delegates to the engine. Existing MSI upgrade code/transaction logic and installed repair/uninstall registration remain intact.
- Release workflow and checksum list now publish the normal/offline EXEs, portable formats and companion files, without a standalone MSI. The MSI is still built/verified and embedded inside Setup.

Local read-only inspection found PawnIO 2.2.0.0 and all eight sensor library files. This does not verify hardware readings, protected component integrity or the user's current read-permission setting. Access to saved user preferences was blocked, so their current state was not inferred or changed.

Pending live validation: administrator/UAC flow, fresh install and upgrade from 0.14.13, same-version repair, cancellation/rollback, Installed apps uninstall, missing-runtime background install and restart handling; actual temperature discovery with the user's explicit low-level-read permission. Offline distributions use the same compiled setup source but were not rebuilt locally because pinned Redist inputs were unavailable. Full packaging remains covered by the release workflow.

No local model was used for this request.
