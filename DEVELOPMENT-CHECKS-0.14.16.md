# RMPCS 0.14.16 development verification

Implemented startup-location tabs and per-location read-only/editable modes, guarded editing of Windows approvals/startup-folder state and scheduled-task enabled state, header cleanup, and a fixed Settings save footer. Not published.

Verification
- Release application build/publish: zero errors and warnings.
- Core suite: 1,035 checks passed. Includes known/unknown approval layouts, exact byte preservation, protected/forged identities, source/owner-specific backup IDs, interrupted-write recovery, exact restore to a missing Windows override, stale/outside changes and unsupported journal versions. The existing junction fixture remains blocked by this environment.
- 38 startup manager / settings footer UI checks passed: all seven tabs and independent modes; correct category filtering; guarded synthetic handlers; protected task rows; task XML fingerprint detects action changes but tolerates only the enabled-state change; DTD rejection; header removals; sidebar footer placement; visible save button at 960x620 while scrolling; appearance and general choices saved through the original handler in test mode. No live registry, shortcut or task mutations.
- Existing presentation checks: 82 passed; theme/switch checks: 161; sidebar/native placement checks: 189 across three display surfaces; tray checks: 37. Live shell reservation is unavailable in this session; its existing fallback was verified.
- New UI suite is invoked by the existing presentation UI entry point, so release CI runs it too. UI previews were generated and visually inspected with synthetic entries.
- MSI payload/version verification and 80 installer version/upgrade/native-condition/corruption regression checks passed. Normal setup and portable launcher bootstrap self-checks passed (33/32). No MSI installation, repair, removal or custom action was executed.

Implementation boundaries
- Seven tabs: current-user Run, all-user 64-bit Run, all-user 32-bit Run, user Startup folder, common Startup folder, boot/sign-in tasks, and Windows approvals. Every location starts read-only each app launch. Enabling editing does not itself mutate any startup entry.
- Existing Run-entry disable/restore service is retained. Startup changes are serialized between processes with a separate startup lease; maintenance keeps its existing independent lease.
- Approval edits are scoped to fixed Windows StartupApproved locations. The recognized 12-byte compatibility layouts use state families 2/3 and 6/7; unknown formats stay unavailable. This Windows compatibility format is not a stable documented public write API; live Windows 11 validation is essential and future format changes must fail closed. Original bytes/absence are preserved, and shortcut/Run contents are fingerprinted and rechecked. No shortcut is moved or saved, no command text is rewritten, and no target is executed by the editor.
- Task changes use IRegisteredTask.Enabled only. Definitions are fingerprinted around the write; Run, Stop, registration, triggers, actions, principals and credentials are not changed. Existing triggers may run a newly enabled task automatically. Microsoft Windows and RMPCS tasks remain protected even in editable mode.
- Protected startup journals use the existing Administrators/SYSTEM-only registry store, keyed by owner/source fingerprint. Pending state is flushed before native changes and completion recorded only after verified read-back. Conflicting outside changes are refused, with the earlier backup retained. Backup records remain on uninstall.
- Inventory reads are bounded and query the selected location only; a timed-out worker retains its gate and later results are displayed, rather than spawning more workers.
- Settings save retains appearance/general-preference semantics. Startup and schedules still require their separate Apply controls. Mandatory administrator startup guards/manifests remain intact; only redundant labels/buttons were removed. Keyboard/mouse Back history remains.

Pending live checks
- Elevated VM: disable/re-enable representative user and common folder entries and Windows approvals, confirm Task Manager/sign-in behavior, normal and conflicting backup restore, and task enabled state without invoking Run/Stop. Check real protected/locked entries and interruption recovery.
- Installed upgrade and end-user preferences write on Windows. The local build/preview tests never modify the user's startup configuration or saved settings.
- Offline distributions use the same application/setup source; pinned Redist inputs are unavailable locally, so full offline packaging remains a release CI check.

No local LLM was used for this request.

Final normal-setup progress/message regression suite: 29 checks passed. Conflict checks are best effort around Windows APIs, not an atomic transaction with Task Manager/Task Scheduler or other applications; avoid changing the same entry externally during an RMPCS change.
