# RMPCS 1.0.7 development checks

Run on 2026-12-04 on the development PC (Windows 11 Home 26300), Release build.

## Scope

Five quick wins from the +sug review:
- A tray notice when an automatic update check finds a release (clicking it opens GitHub updates).
- Plain-English meanings for 18 common blue screen stop codes in crash details.
- Confirmations whose heading is the question and whose button names the action, with a warning style for permanent removals, uninstallers, cancelling a restart, running without a restore point, and runs that restart or release DHCP.
- Duplicate finder keep-rule helpers (Check copies in Downloads, Keep the oldest, Clear checks).
- One Save settings button that also covers the sidebar and tray menu.

The "progress bar hidden in the collapsed log" finding was already fixed in v1.0.4: the progress bar sits below the activity panel, outside the log.

## Checks

- `Build-Release.ps1` passed: 1,380 core checks (15 new in Version107Checks), the bootstrap self-tests, the offline MSI verification and 80 installer checks.
- Elevated isolated UI suites, all passed: file tools 112 (including the new VerifyVersion107Ui checks), monitor 271, presentation 82, sidebar 195, theme 161, tray menu 37, setup wizard 17, navigation 14, health scan, and the light and dark previews.
- The new UI checks cover:
  - keep-rules tick only matching rows, add to existing ticks, and clear;
  - Keep the oldest leaves rows unticked when file times can't be read;
  - rules need a scan first;
  - Settings has no separate sidebar or tray Apply buttons, and Windows startup keeps its own;
  - isolated mode never shows an update notice.
- Not covered by automation: what the tray notice and the new confirmation dialogs look like. Both use existing tray and dialog code paths.
