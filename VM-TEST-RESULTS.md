# RMPCS v0.14.5 VM test results

## v0.14.6 local fix follow-up

Implemented the main-window work-area fit before initial show, tray restore and display/DPI changes; corrected wizard startup guidance; made elevation mandatory in the native manifest and managed startup guard. Added a narrowly scoped sign-in launcher using normal Windows UAC, exact-command startup migration, installer/Help updates and removal of optional administrator mode from the interface. Portable launch also requests elevation explicitly.

Local validation: application publish and packaging build succeeded with no warnings/errors; 866 core checks passed; MSI payload verification and 80 installer regression checks passed; setup/portable bootstrap self-checks passed (33/32 respectively), as did both sets of 14 progress UI checks. Embedded native manifests were read from the produced binaries and confirmed requireAdministrator for RMPCS.exe and asInvoker for its UAC launcher. Invalid launcher arguments returned rejection without launching the app. No host installation, elevation prompt acceptance, startup registration or maintenance was performed by these automated checks.

The v0.14.6 setup EXE, MSI, portable ZIP, checksums and read-only VM test ISO were prepared under artifacts/v0.14.6. The initial retest was blocked by a minimized VM window; the subsequent supervised test completed the upgrade, UAC cancellation and retry, corrected initial window placement, saved-theme retention, corrected wizard step 3 and read-only diagnostics. The app reported version 0.14.6 and Administrator session. The original startup scope and launch-to-tray choices remained enabled after the upgrade.

The assistant stopped at the guest sign-in screen at the user's request. The user subsequently reported completing startup verification and explicitly approved publication. Record this as user-verified startup behavior, separate from the assistant-observed upgrade and UI checks. No password is included in the report.

Test session: November 29, 2026 (user-facing date).

## Environment and scope

- VirtualBox VM: `RMPCS-Windows11-Test`, Windows 11, 4 logical processors, 8 GB RAM.
- Guest display: 1024 x 768 at 100% scaling; Windows Display settings offered no resolution change in this session.
- Baseline snapshot: `Clean Windows - before RMPCS`. The snapshot was not restored during this test round.
- Package: `RMPCS-Setup-0.14.5-x64.exe`, copied from read-only `RMPCS_TESTS` DVD into guest Downloads.
- Source baseline for future edits: GitHub main revision `84756feec4a236e30818979a47446dd8ba025e3c`, imported as a verified source snapshot into this checkout. This session did not build a replacement binary.
- Tests used native UI inside the guest. No maintenance, file cleanup, driver installation, or physical drive operation was run.

## Observed results

| Check | Result | Evidence / limits |
|---|---|---|
| Missing-runtime detection | Pass | Normal setup detected missing Microsoft .NET 10 Desktop Runtime. |
| Runtime download and visible setup | Pass | Download progress displayed; verified Microsoft Windows Desktop Runtime 10.0.15 x64 setup opened. User accepted Microsoft's terms and completed its installation. |
| RMPCS installation | Pass | Installer continued after runtime setup and UAC approval, then displayed successful completion. Desktop shortcut visible; installer reported Start Menu entry created (not independently opened). |
| Optional sensors default | Pass for installer UI | Sensor package review/install option was unchecked and left unchecked. No driver-backed monitoring test performed. |
| Installer Finish / first launch | Pass with UI timing caveat | Finish eventually closed setup and launched RMPCS through UAC. Several attempts and Enter were used, so initial delayed response is not classified as a confirmed application bug. |
| First-run wizard | Pass for completed route | All six pages displayed, Dark preview updated immediately, review showed exactly one theme change, Save and finish succeeded. Later/Skip/cancel rollback routes remain untested. |
| Activity log | Pass for basic display | Save result and diagnostic output displayed; expand/collapse worked. Export, selection and long-output behavior remain untested. |
| Tray hide / restore | Pass | Hide to tray hid the app. One tray-icon left-click restored it; next left-click hid it. Right-click Open RMPCS restored it. |
| Sidebar / full-window switch | Pass | Both directions worked; switching also recovered an initially clipped full window. |
| Read-only PC check, administrator session | Pass | CPU, RAM and uptime output appeared; completion reported no settings changed. |
| Current-user startup registration | Pass for UI application | Settings > Installation & automation: enabled startup for This Windows user and Launch closed to the system tray, then Apply Windows startup reported saved/on. |
| Sign-in startup follow-up | Consistent with expected behavior | After sign-out and user-assisted password recovery/sign-in, RMPCS was present in tray. Opening it showed Standard session, retained Dark theme and no repeated wizard. The user's manual recovery/sign-in interval was not directly observed, so uninterrupted unattended startup and absence of every possible UAC prompt are not independently proven. |
| Read-only PC check, standard session | Pass | CPU, RAM and uptime output appeared without requesting elevation during this observed operation. |

## Reproducible findings

### Full window initially extends outside the guest work area

On first launch and again after sign-in, the main window's left navigation and native title bar extended off-screen at 1024 x 768 / 100% scaling. The first-run wizard remained usable. Switching to Sidebar and then Full window recovered the main window with its title bar and navigation inside the guest work area. This recovery did not prevent recurrence on the next session.

Investigate initial sizing/centering and work-area clamping, including the path used by tray startup. No source fix has been applied yet.

### Wizard startup guidance points to Schedules

Wizard step 3 says Windows sign-in startup is a separate opt-in under Schedules. The dedicated current control is in Settings > Installation & automation. Verify whether Schedules provides an equivalent route, then update the wording to direct users clearly to the dedicated control.

## Current guest state

- RMPCS 0.14.5 and Microsoft Desktop Runtime installed.
- Dark theme saved; first-run wizard completed.
- Current-user Windows startup enabled with launch to tray for this test.
- Installer's Always request administrator access preference retained; observed sign-in instance correctly identified itself as Standard session.
- App left open on Overview, with Activity log collapsed and full window recovered into the guest work area.
- The user changed the guest account password during recovery; no credential is recorded in this report. The baseline snapshot predates that change.

## Remaining validation

- Independent sign-out/in or reboot with the new credential to directly observe unattended startup.
- Current-user visible startup, all-user startup across a second account, disable/remove startup, Explorer restart.
- Offline setup with network disconnected and trust-check failure handling.
- Portable and offline-portable launches, missing-runtime cancellation and failures.
- Standalone MSI prerequisites, repair and uninstall.
- 0.14.4 to 0.14.5 upgrade, settings retention and shortcut handling.
- Settings backup/restore round-trip, cancellation and malformed input.
- Duplicate/cache cleanup using only synthetic disposable guest fixtures.
- Broader keyboard, DPI, High Contrast, multi-monitor and accessibility checks.
- Real hardware sensor and drive compatibility require separate supervised tests; this VM cannot establish them.
