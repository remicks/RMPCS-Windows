RMPCS v0.14.10 - App inventory and clearer maintenance previews

New
- System > Installed apps: read-only, searchable and sortable inventory of desktop registrations (current Windows identity/all users, 32/64-bit) and this identity's packaged apps. Select an entry for version, reported publisher, scope, source, install date/location and size estimate. Missing, stale and duplicate registrations are possible; portable apps may not be registered. No Win32_Product queries, uninstallers or repair operations are used.
- Disk cleanup > Disk space breakdown: sortable numeric sizes, folder/file-type/largest-file rows, folder drill-down, parent navigation and path copying. Each navigation runs a new cancellable read with the existing two-million-entry/three-minute limit. Partial results and skipped coverage are explicit. Categories overlap, and logical file lengths are not reclaimable disk space. No deletion or external file launch is offered.
- Startup apps: select a read-only inventory entry for its command, trigger/state and consequences of disabling startup. Optional inspection of an explicit local EXE shows reported company/version and Windows Authenticode status without launching that program. Relative, network and ambiguous commands are not guessed. Signature verification can contact Windows trust/revocation services; a trusted signature is not a malware or necessity assessment.
- Cache cleanup: category effects and eligible path review (first 500 paths with an explicit truncation notice), age/partial/skip information, plus fixed Brave stable and Visual Studio Code Insiders cache layouts. Only the existing narrow Chromium/Electron cache folders qualify. Both timestamps must be older than seven days, apps must be closed, and deletion safeguards remain in force. No cache targets are preselected or added to scheduled/one-click maintenance.
- Available app updates: an explicit report-only WinGet check with embedded output, exit code and stop control. It runs only the protected Microsoft App Installer copy, with fixed list arguments and the configured winget source. Source queries can disclose connection/package metadata and refresh WinGet metadata/logs. No app installers run, agreements are not automatically accepted, and an empty/failed report does not mean every app is current. Install reviewed updates through each app or Microsoft Store. RMPCS self-updates remain separate.

Reliability and versioning
- New process-backed reads have output/time bounds, cancellation and child-process termination before the UI can start another read.
- Future release updates increment only the third version component (0.14.10 -> 0.14.11), unless explicitly requested otherwise. This policy is recorded in AGENTS.md and README.md.
- Mandatory administrator launch remains enabled.

Validation
- Release app build: zero warnings/errors.
- 936 core checks; 21 synthetic app/cleanup/startup/disk UI checks; six reader checks including real cancellation, deadline termination and output overflow.
- These checks do not replace Windows VM upgrade, real WinGet availability/source setup, signed/unsigned startup-file inspection and real-app cache validation. No personal caches were cleaned and no third-party apps were updated during development checks.
