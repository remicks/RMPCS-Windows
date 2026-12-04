# RMPCS 1.0.5 UI sanity review

Reviewed the current source and rendered all 13 categories: Overview, Installed apps, System overlay, Clean up & repair, Drive care, Disk cleanup, Startup apps, Schedules, Troubleshooting, Recovery, History, Settings and Help. Existing context menus, tray and theme behavior were covered by their regression checks. Local source began clean at the published v1.0.4 tree.

Important findings and fixes
- Installed apps mixed inventory, leftovers and update reporting in one long scroll. Checkboxes now select by stable registration identity, persist through searches, and support checking all shown / clearing checks. Row focus only inspects details. Apps, Leftovers, Updates, Details and Report are separate tabs; action buttons stay outside their content scroll. The inventory header is compact, Stop reads is disabled when idle, report prose does not hide update rows, and the checkbox column remains available while scrolling horizontally.
- Multiple checked apps form a review queue. The next external program never starts automatically: each command is confirmed, launched through the existing unelevated desktop-shell boundary, and followed by an explicit finish/next confirmation. A stopped queue removes pending items only; the active external app remains tracked until the user confirms it is finished. No silent flags, accepted agreements, elevated fallback, automatic removal, process termination or scheduled execution were added.
- Available updates retain explicit WinGet IDs. Checked-inventory filtering uses exact reported names and installed versions only; it does not prove package identity or complete update coverage. Nothing is selected for installation automatically. Every ID and command remains visible at confirmation. Stale reports are refused by the existing policy; fresh/empty reports clear old checks.
- Disk cleanup's seven tools, care's three tools, Drive care, Recovery and Troubleshooting now use task tabs with fixed action bars. Schedule saving is outside its main scroll. Settings and overlay fixed save actions remain intact. History/Help retain their bounded read-only outputs and adjacent actions; Startup retains its editable-location safeguards and a more compact delay row.
- Overview next-step navigation now selects the nested tab that owns its target. Footer actions such as the app-update check have explicit tab routing. Activity summaries follow the selected tool, and the external-uninstall watcher reports inaccessible registration checks instead of leaving an unobserved task exception.
- Shortened crowded button labels with explanatory tooltips, kept search/label inputs compact, removed the empty duplicate-folder box and retained dynamic theme colors and focus styles for task tabs.

Validation
- Release build/publish: zero warnings/errors. The UI harness references the published installer payload.
- Core suite: 1,363 checks passed. The existing junction fixture remains unavailable in this environment.
- New UI sanity suite: 116 checks and 76 actual WPF renders across all categories and tool tabs at 1320x820 and 960x620. Covers rendered checkbox toggling through two-way binding, stable selections during filtering, checked update rows, exact-match filtering, disabled/empty states, queue exclusion/cancellation guards, fixed footer positions, list visibility and overview routes. All renders were reviewed as sheets, with individual inspection of app and minimum-size layouts.
- Existing feature UI: 105 checks; read-only reader fixtures: 6; presentation: 82; startup/save: 38; navigation/pause: 14; themes: 161; tray: 37; monitoring/native-window: 271 (plus its nested overlay/gaming checks). Earlier assumptions that all subtools were simultaneously visible were replaced with explicit navigation to their tool tabs.
- Installer verification/regression: 80; setup launcher: 34; portable launcher: 33. No actual installation or upgrade ran during these checks.

Limits
Synthetic UI mode launches no uninstallers/installers, performs no real inventory scans, deletion, repairs, WinGet query, driver work or saved preference writes. Real external app uninstall/update workflows, source availability/matching, mixed-DPI transitions, assistive technology and installed upgrade still need hands-on validation. The queue deliberately requires the user to confirm that all separate windows are finished because a desktop-shell launch does not reliably expose a process lifetime. Normal and minimum-size client renders do not replace physical interaction checks.

Official WinGet list behavior consulted: https://learn.microsoft.com/windows/package-manager/winget/list
Version: 1.0.5. Local changes do not replace the user's installed copy.
