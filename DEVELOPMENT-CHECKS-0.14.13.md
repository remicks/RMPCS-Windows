# v0.14.13 UI changes

Changes: desktop Updates/Hide to tray header shortcuts removed; bounded, remembered mouse/keyboard navigation resizing; activity-log alignment follows the navigation; Quit beneath Pause care; version at bottom right. Sidebar mode retains a Quit action. Navigation Pause/Resume care is enabled only during a care run in this window and with a known saved state. It retains scheduled-care semantics; the tray can still pause/resume while idle. No maintenance engine behavior or unsafe task interruption was added.

Verification:

- 991 core checks passed, including navigation width normalization and pause gating.
- 14 new navigation/pause UI checks passed: removed shortcuts, footer placement, three widths, keyboard resizing/alignment, unrelated-busy versus care-running states, idle handler protection, tray recovery, unknown state and sidebar fallback.
- Existing UI checks passed: 82 presentation/fonts/navigation, 189 sidebar/native-placement across three displays, 161 theme, 37 tray menu, 265 overlay/guide and nine gaming lifecycle checks. Live shell reservation was unavailable; fallback was verified.
- Release build/publish completed without warnings/errors.
- MSI payload verification and 80 installer version/upgrade/condition/corruption checks passed without installing anything. Setup/portable bootstrap checks: 33 and 32.
- Layout preview reviewed. Pause tests used synthetic state and did not run actual cleanup/repair or write preferences. Remembered-width storage is best-effort per Windows identity and does not replace Settings undo. Real user-profile persistence and VM upgrade remain candidates for supervised validation.

The user confirmed the scheduled-care behavior should be retained, with the navigation action available only during a run. It does not pause the current task. Idle tray access remains available so a paused schedule can be resumed after a run ends.

Local-model use was requested with +local. The saved RustyLlama API endpoint did not respond even after the user reported readiness, and the desktop bridge was unavailable after recovery attempts. No coding prompts were submitted and no local-model output was used. No credentials were written into the repository.

Packages are local review builds; publication was not requested in this step.
