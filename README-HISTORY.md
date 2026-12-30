<!-- Archived original README; version-specific historical statements and old download links are retained for reference. For current downloads and release information see [README.md](README.md). -->

> **Version note:** The historical material below is preserved from the prior README. See the [current README](README.md) and latest release for current downloads and compatibility.

# RMPCS 1.0.12 - Rusty's PC Toolkit

## Quick wins v1.0.12

- **Report on GitHub:** History > Report on GitHub shows a local draft with your Windows user name, profile path and PC name replaced. It opens a blank GitHub issue so you can paste only what you want to share.
- **Estimated space:** Clean up & repair shows about how much space the selected cleanup tasks would free, before anything runs.
- **Updates started from RMPCS:** Installed apps > Updates lists each WinGet update started from RMPCS and its result, taken from the next WinGet check.
- **Settings in Help search:** searching Help also finds individual settings, and Open this setting goes straight to the right part of Settings.

## Safer elevation v1.0.11

- **Own .NET runtime:** RMPCS is published self-contained, so it no longer needs or installs the Microsoft .NET Desktop Runtime; setup and the portable ZIP grow to about 65 MB.
- **Elevation hardening:** no runtime lookup through the user's DOTNET_ROOT, .NET startup hooks off, and RMPCS refuses to run elevated with loader variables set. Setup stages its installers in an admin-only folder and re-checks their hashes before running them.
- **Steadier app:** startup failures and serious errors save a problem report; slow reads (startup list, automation status, temperatures, game capture) run off the UI thread. Setup scales per monitor.

## New setup look v1.0.10

- **Restyled setup:** the setup program matches the rest of the Degenerates Inc. family: a brand panel with the logo, version and the administrator-rights note, RMPCS's colours and Barlow font, and a dark or light look that follows Windows.
- **Four clear pages:** Welcome (says when it will update an existing install and keep your settings), Where and how (shortcuts, start in the tray at sign-in, optional temperature sensors, open when finished), Installing (progress bar and live log) and All set. Problems with optional parts are listed there without failing the install.
- **Unchanged:** install folder, Windows Installer package identity, Install update, signed checksums and the offline setup.

## Signed updates v1.0.9

- **Signed update checksums:** every release's `SHA256SUMS.txt` is now signed with a release key kept offline on the maintainer's PC, never on GitHub, and the signature is published as `SHA256SUMS.txt.sig`. Install update checks the signature before it downloads the setup, and refuses a release that isn't signed or doesn't verify. Someone who took over the GitHub account or the release workflow still couldn't push an update through RMPCS.
- **What it doesn't change:** RMPCS's programs still aren't code-signed, so Windows still shows "Unknown publisher". See [CODE-SIGNING-POLICY.md](CODE-SIGNING-POLICY.md) for how to check a download yourself.
- **Updating to 1.0.9:** works as before. From 1.0.9 on, Install update only accepts signed releases.

## Safety and simpler settings v1.0.8

- **Safer own files:** RMPCS runs as administrator, so the files it writes for itself (logs, problem reports, check history, app and startup memory, the update note) now live in `ProgramData\RMPCS\Users\<your account>`, which only administrators can change. Your files from `%LocalAppData%\RMPCS` are copied across once.
- **Normal rights for outside programs:** project links open your browser as your normal account, and the optional temperature-sensor driver setup starts as your normal account and asks for administrator rights through its own Windows prompt.
- **Safer Recycle Bin moves:** while an item is moved, its parent folders are locked and checked again, so none can be swapped for a link.
- **Updates and uninstall:** if RMPCS is still open during an update, setup now says so with a Retry button, and only the installed copy counts. Uninstall no longer fails when a Group Policy blocks PowerShell scripts or Task Scheduler can't be read.
- **One Save button:** Save settings now applies Windows startup too, and the overlay page's button is Save overlay settings. Sign-in startup is changed only in Settings; Schedules shows its status with a link.
- **Simpler schedules:** the switch turns automatic maintenance on and off; pick the hour and minute from lists, Day only shows for weekly schedules, and one confirmation covers everything. Save schedule keeps changes while it's on.

## Quick wins v1.0.7

- **Update notices:** when Check for updates when RMPCS starts finds a newer release, a tray notice says so; click it to open GitHub updates and install.
- **Blue screen explanations:** Troubleshooting > Show crash details explains what common stop codes usually point to (drivers, memory, storage, overheating) under each blue screen.
- **Clearer confirmations:** each confirmation's heading is the actual question and the button names the action (Move to Recycle Bin, Remove permanently, Start uninstaller). Permanent removals, uninstallers, restarts and running without a restore point get a warning style.
- **Duplicate finder helpers:** Check copies in Downloads, Keep the oldest and Clear checks tick rows for you to review; the kept copy is never ticked and removal is still confirmed.
- **One Save button in Settings:** Save settings now covers the sidebar and tray menu too (and Windows startup, since v1.0.8).

## Release workflow fix v1.0.6

No app changes from v1.0.5. Duplicate release workflow runs for an already published version now skip cleanly instead of failing.

## App selection and category layouts v1.0.5

Installed apps uses checkboxes, dedicated Apps / Leftovers / Updates / Details / Report tabs and fixed action buttons. Multiple selections form a queue: each external command is confirmed separately and runs as the normal desktop user, with an explicit finish/next step between apps. Updates are selected by their displayed WinGet IDs; checked-inventory filtering uses exact reported name/version matches and is not an identity guarantee.

Disk cleanup, care, drives, recovery and troubleshooting have separate tool tabs with fixed action bars. Schedule saving remains visible outside the scroll area. Every tool remains opt-in.

## Activity sidebar v1.0.4

The activity log is now on the right. Use the top-right **Activity details / Activity summary** button to switch between full technical output and readable status and care results. Progress remains visible in either view. The docked sidebar keeps Results & activity with its own toggle. This build also includes v1.0.3's update flow and safely ignores invalid update hand-off notes.

## One-step updates v1.0.3

**Settings > GitHub updates > Install update** now does the whole update in one step, like RustyLlama: download, SHA-256 check, close, install with your current shortcut choices, and reopen RMPCS. When it reopens, RMPCS shows "Updated from" the old version.

## Update fix v1.0.2

Fixes updates to v1.0.0 and v1.0.1 that left out RMPCS.Core.dll, so RMPCS wouldn't start. Installing v1.0.2 restores it.

## Repair explanations, previous Windows files and old installers v1.0.1

**Clean up & repair** now explains what the Windows repairs found in plain language (for example, "no damaged system files were found" or "DISM couldn't get the repair files it needed"), in the run summary and activity log, with the Windows log that holds the details.

**Clean up & repair > Previous Windows installation** measures Windows.old and upgrade leftovers read-only, says whether you can still go back to the previous Windows version, and opens Windows' own Storage settings to remove them safely.

**Disk cleanup > Old installers in Downloads** lists setup files over 30 days old whose app is already installed, matched by product or file name. Nothing is selected; selected installers are checked again and moved to the Recycle Bin.

## Stable release v1.0.0

RMPCS 1.0 is the first stable release. Releases are now published as stable (marked Latest on GitHub) instead of previews. Features are the same as v0.15.7. New installs check for stable releases only; turn on **Settings > Include preview releases** to be offered preview builds too. Your earlier choice is kept when you upgrade.

## Protection checks, optimization history and Wi-Fi details v0.15.7

**Check my PC** now also reports antivirus protection (Microsoft Defender or another antivirus registered with Windows Security, definition and scan age, Tamper Protection), whether the Windows drive is encrypted (and whether protection is suspended), and battery wear on laptops. Read-only: RMPCS never changes protection.

**Drive care > Optimization history** shows when Windows last trimmed or defragmented each drive, from its own log, so you don't optimize again needlessly.

**Troubleshooting > Wi-Fi connection** shows signal strength, link speed, channel and band, Wi-Fi standard and driver date for each Wi-Fi adapter, with plain advice. The network name isn't shown.

## Check history, drive trends and crash patterns v0.15.6

**Check my PC** now remembers a small snapshot of each check on this PC (free space, Windows-reported drive counters and crash counts) and shows **Since last check**: what changed compared with the check about a week earlier. Rising uncorrected drive errors, a worsening drive health status or fast wear are raised as alerts with a next-step button.

**Troubleshooting > Show crash details** now groups repeated app crashes by app and faulting module, points out modules several apps crashed in (such as a graphics driver), and gives a plain-language hint for each.
 release also tidies the interface (consistent section headings, no empty boxes before you start) and includes a code clean-up pass.

## Start times, removed-app leftovers and large files v0.15.5

**Startup apps > How long starting Windows takes** reads Windows' own start timing log (newest records, flagged when more than 30 days old): a typical start time (to the desktop, then while sign-in and startup apps settle) and the apps, drivers, services and devices Windows measured as slowing a start, with the ones in your startup list pointed out. Read-only.

**Installed apps > Leftovers after uninstall** now also covers desktop apps removed outside RMPCS: Read installed apps notices apps missing since the last complete read (upgrades excluded) and offers them in the leftover review for 30 days.

**Disk cleanup > Large files** lists the biggest files over a chosen size (100 MB to 5 GB) in your personal folders or a folder you choose. Nothing is selected; selected files are checked again and moved to the Recycle Bin.

## Next steps, run history, new startup entries and restore points v0.15.4

**Check my PC** now lists **Next steps from the last check** on the Overview page: one button per area that needs attention or is worth watching (Open drive health, Open crash details and so on). Each opens the right page and points to the tool without starting it.

**Schedules > Recent scheduled runs** shows the last five scheduled care runs from RMPCS's own logs (completed, skipped with the reason, did not finish, could not start, and space removed), opens a run's log, and explains missed starts and unexpected results reported by Task Scheduler.

**Startup apps** marks entries **New** for 14 days after RMPCS first lists them; the first visit to each tab only records a baseline. **Recovery > Existing restore points** lists the restore points Windows has kept and opens Windows' own System Restore wizard. RMPCS never restores, deletes or changes restore points.

## Delayed startup, driver backup and leftover review v0.15.3

**Startup apps > Current user** can now start an entry 30 seconds, 1 minute or 2 minutes after sign-in. RMPCS moves the Run entry into its protected startup backup and creates a Task Scheduler task that starts the same program as you, with normal rights; choose No delay to restore the original entry. All-user entries and entries started through cmd, PowerShell or other general tools are refused.

**Recovery > Driver backup** lists the third-party driver packages in the driver store (Windows' PnP Utility, read-only, with older copies labelled) and can copy them all into a new folder you choose with pnputil /export-driver. RMPCS never installs, removes or changes drivers.

**Installed apps > Leftovers after uninstall**: after an uninstaller started from RMPCS finishes, you can look for folders named exactly after the app in Program Files, ProgramData and AppData, plus its old install folder. Folders used or named by other installed apps are never listed. Nothing is selected; chosen folders are checked again and moved to the Recycle Bin. Matching registry keys are listed for review only.

## Component cleanup, broken shortcuts and empty folders v0.15.2

**Clean up & repair > Windows component cleanup** checks reclaimable space read-only (DISM /AnalyzeComponentStore, the Delivery Optimization cache size and old update downloads), then cleans only what you select: DISM /StartComponentCleanup without /ResetBase (installed updates stay removable), Windows' Delete-DeliveryOptimizationCache, and Windows Update downloads older than 10 days. It is refused while Windows is waiting for a restart, servicing is busy or those signals cannot be verified. The check is repeated before each selected cleanup operation. It never runs from presets, schedules or the tray.

**Disk cleanup > Broken shortcuts** lists Start menu and desktop shortcuts whose target is missing from a connected local drive; network, unplugged-drive, Store app and Windows Installer shortcuts are left alone. **Empty folders** lists folders that hold nothing and have not changed for 7 days in Desktop, Downloads, Pictures, Music and Videos (choose Documents or another personal folder explicitly). Nothing is preselected; each selected item is checked again and then moved to the Recycle Bin.
## Check my PC summary v0.15.1

**Overview > Check my PC** now opens with **At a glance**: one line per area, ordered Needs attention, Watch, Info and OK, and each item that is not OK names the RMPCS page to open next. It covers a pending Windows restart, the last Windows Update installation (Watch after a failure or more than 45 days), drive health as Windows reports it, low free space (under 10% or 10 GB), blue screens, unexpected shutdowns and app crashes in the last 7 days, how many apps start with Windows, and app updates from the WinGet list already checked this session. The summary is read-only and never contacts WinGet, Windows Update or the internet; an area that does not answer in time is listed as timed out instead of OK. The detailed snapshot follows below it.

## Help refresh v0.15.0

In-app Help now covers every recent feature. New articles explain **window, taskbar and tray status options** and **custom overlay metric and sensor labels**. The recent-feature guide starts with uninstall and app updates, the startup location tabs, overlay resizing, labels and window options. Help and this README use the current button names (**Save settings**, **Discard appearance preview**) and keyboard/mouse Back history instead of the removed Back buttons. No app behaviour changed.

## Uninstall and update apps v0.14.19

**System > Installed apps > Uninstall selected app** starts that app's own uninstaller after you confirm the exact command. **Update selected app** opens one interactive `winget upgrade` after **Check for app updates**. Both run as your normal Windows account through the desktop shell, never with RMPCS's administrator token, one app at a time and never from scheduled care. Silent switches, script hosts, agreement-accepting options, entries marked not removable and RMPCS itself are refused; Store apps open Windows Settings. Live uninstall/update validation in a clean VM is still pending.

## Custom overlay labels v0.14.18

**Monitoring > System overlay > Metric and sensor labels** renames system metrics, gaming metrics and discovered temperature sensors (up to 48 characters each), for example CPU to AMD 9800X3D. **Save overlay settings** saves them; an empty label or **Use original name** restores the default. Labels apply to combined overlays and separate widgets and never change which sensor is read.

## Resizable overlay layouts v0.14.17

Unlocked overlays and widgets have resize handles on the right edge, bottom edge and corner. Releasing a drag saves geometry once without resetting graph history, restarting sensors or reopening hidden widgets. Locked and click-through windows cannot be resized interactively; their settings remain available on the overlay page.

Choose Vertical for a single metric column or Horizontal for rows that wrap to the available width. Left/Center/Right aligns labels, values and gauges inside each metric cell. These controls are available on the page and right-click menu. Custom width is 180-1600 scaled pixels; height is 120-1600 or 0 for automatic content fitting. Windows fit to the selected monitor work area. Each widget can keep its own size; global size choices reset size overrides and keep saved positions/locks. Layout controls organize combined overlays; detached widgets retain individual placement.

The overlay page now has a fixed Save overlay settings bar below its scrolling content. Saving geometry does not enable monitoring or capture, and monitoring settings remain separate from general Settings.

## Startup manager and persistent Settings save v0.14.16

Startup apps now has seven location tabs with independent read-only/editable modes for the current session. Registry Run entries keep protected disable/restore backups; Windows approvals and startup-folder entries use guarded approval changes without moving shortcuts or launching commands. Scheduled tasks use the existing enabled property, without changing their definitions or invoking Run/Stop. Microsoft Windows and RMPCS tasks remain protected. Each change asks for confirmation and revalidates the source/state. Unknown approval formats and conflicting outside changes are refused.

The redundant Back buttons and administrator-session label are removed. Keyboard/mouse Back history remains. Sidebar mode now sits in the navigation footer. Settings has a fixed Save settings bar outside the scrolling content, which saves appearance and general preferences together through the existing save path. Startup and maintenance schedules retain their separate Apply controls.

Live startup changes require elevated VM validation. See DEVELOPMENT-CHECKS-0.14.16.md for the checks and limitations.

## Installer message hotfix v0.14.15

Fixed routine Windows Installer log events appearing as error dialogs in install, upgrade and repair. Actual error/warning/user-request handling is preserved, with regression checks against a 2,000-message diagnostic stream. Existing 0.14.14 installations can upgrade normally.

## Unified setup and desktop overlay v0.14.14

The normal and offline Setup EXEs now use a single dark RMPCS wizard for requirements, shortcuts, installation progress, repair/upgrade and completion. Approve the Windows administrator prompt when setup opens. Windows Installer remains the internal transaction engine for rollback and existing-version compatibility; a separate MSI wizard is no longer opened or published as a release download. Installed apps still provides normal repair/uninstall. The verified Microsoft runtime installs in the background after explicit consent. Optional temperature-driver review/vendor setup remains a separate, opt-in step.

Overlay scale captions and the routine status footer are hidden; metric explanations are available on hover. **Pin to desktop** in overlay Settings or the right-click menu keeps the overlay/widgets behind ordinary application windows and disables Always on top. Position locks and click-through remain separate controls.

Temperature discovery now shows its low-level-read permission, component setup and status above the sensor list. Turning on Display selected temperature sensors alone does not authorize low-level reads. Enable the separate permission, choose Discover, select sources and Apply. Discovery verifies all pinned libraries, permits a 30-second initial scan, clears a stale category filter and shows specific errors/empty states. Sensor hardware availability still requires a live elevated check. Separately, **Share CPU / GPU temperatures with local apps** opts in to a bounded fixed-schema snapshot readable by this Windows account, administrators and SYSTEM only. Exactly one visible sensor per category is required; it uses existing displayed readings, expires after 15 seconds and never triggers more polling. Settings backup/restore does not transfer this disclosure choice.

## Resizable navigation and window actions v0.14.13

- Removed the desktop header's Updates and Hide to tray shortcuts. Settings and the tray menu retain their existing actions.
- Resize the left navigation using its divider, or focus it and use Left/Right. Width is bounded, remembered per Windows identity, and keeps the activity log aligned.
- Quit RMPCS is beneath Pause care; the version is at the bottom right. Compact sidebar mode retains a Quit action.
- The navigation Pause/Resume care button is disabled while idle or during unrelated checks. During a care run it keeps its existing scheduled-care behavior: future scheduled runs are skipped/resumed, while the current task continues. The tray switch remains available while idle so scheduled care can always be resumed.

## Gaming overlay v0.14.12

System overlay now has a **Gaming metrics** section: app FPS, frame time, 1% lows, P95 frame time, GPU busy time, frame-to-display latency, and separate ICMP RTT/jitter/no-reply-rate options. Use the existing graph/ring/bar styles and detached widgets.

Frame capture uses an optional pinned PresentMon 2.6.0 console download and a game process you explicitly select. Latency probing uses one IP address you explicitly choose. Nothing captures or probes automatically when the overlay/app starts. Hiding the relevant metrics stops collection. No injection, input tracing, new service/driver or trace/CSV files. Display latency is not input latency; ICMP probing is not a game's internal RTT or packet-loss measurement. Desktop overlays may be covered by exclusive full-screen games. See [GAMING-MONITORING.md](GAMING-MONITORING.md) for definitions, provenance, bounds and VM validation needs.

## Navigation icons, tray status and Pause care v0.14.11

- **Navigation:** grouped like RustyLlama, with small capital group headers, an icon for every page and an accent bar on the current page. Keyboard use, Back (Alt+Left) and the sidebar page picker are unchanged.
- **Tray status icon:** a blue badge while a task runs, red when a run needs review (cleared when you open RMPCS) and grey while automatic care is paused. The tooltip names the state.
- **Pause automatic care:** in the tray menu and at the bottom of the navigation. While paused, scheduled maintenance is skipped and logged as "No maintenance started"; manual tools keep working. If the setting cannot be read, scheduled runs skip rather than run. The pause and authorized start window are checked again after the workload checks and read-only baseline snapshot. A short shared admission lock orders the pause change against a new run; a pause never stops work already admitted.
- **Window options** (Settings > Window, notifications & defaults): show RMPCS on the taskbar (on; when off, minimizing goes to the tray), ask before exiting (off) and remember window size and position (on; placed back on a visible monitor, not used in sidebar mode).

RustyLlama's Restore previous version is not included: RMPCS updates through Windows Installer, which blocks downgrades by design.

## App inventory and clearer maintenance previews v0.14.10

- **System > Installed apps:** searchable, sortable desktop and current-user packaged-app inventory. Review versions, reported publishers, scope, size estimates, install dates and recorded locations; reading runs no uninstallers or MSI repair queries. **Uninstall selected app** shows the exact command, then starts that app's own uninstaller as your normal Windows account (never with RMPCS's administrator token). Windows Installer apps use `msiexec /x`; script hosts, silent switches, non-removable entries and RMPCS itself are refused, and Store apps open Windows Settings.
- **Disk cleanup > Disk space breakdown:** sortable numeric size tables, folder drill-down, parent navigation and path copying. Partial results and skipped coverage stay explicit; this tool never deletes anything.
- **Startup apps:** select an inventory entry to explain its trigger, state and command. Inspect a direct local EXE's reported company and Windows signature status without launching it. Unknown entries are not automatically disabled.
- **Cache previews:** category effects and eligible file paths (first 500 with a truncation notice), plus fixed Brave stable and VS Code Insiders cache layouts. The existing age, closed-app, path and deletion safeguards remain in force.
- **Available app updates:** explicit WinGet check with an embedded report and cancellation; checking installs nothing. Select a listed app and choose **Update selected app** to open one interactive `winget upgrade` in a console as your normal Windows account. WinGet checks the installer hash; you answer any agreement prompts yourself. RMPCS self-updates remain separate.

Versioning: future updates increment only the third number (0.14.10 -> 0.14.11) unless explicitly requested otherwise.

## System overlay page, restart and crash insight, disk breakdown and file check v0.14.9

- **Restart & Windows Update status** (Troubleshooting): pending restarts, queued servicing and the last Windows Update installation. RMPCS blocks DISM/SFC for a pending servicing restart, busy servicing, or unknown servicing/update signals, and rechecks before each repair.
- **Crash details** (Troubleshooting): blue screens with stop codes, unexpected shutdowns, crashing or frozen apps with the module involved, and crash dump files. Names and codes only.
- **Disk space breakdown** (Disk cleanup): largest folders, file types and files under a folder or drive. Read only; links are not followed.
- **Installed files** (Settings > Installation & automation): compare RMPCS's files with the SHA-256 list shipped in each release, and repair the installed edition through Windows Installer.
- The **system overlay** has its own page under **Monitoring > System overlay**. In the tray menu, **Check for updates** now sits below **Show / hide system overlay**, and EXE setup greys out the sensor package option when PawnIO 2.2.0+ is already installed.

## Problem reports, verified updates, drive health and startup coverage v0.14.8

- **Problem reports:** if RMPCS hits an unexpected error it saves a local report and keeps running; if the window stops responding for more than three seconds, that is recorded too. Reports (`RMPCS-problem-*.txt`) appear in History with the version, page, recent actions and error details. Nothing is uploaded.
- **One-step updates:** after Check for updates finds a newer release, **Install update** downloads its setup to a folder only administrators can change and checks it against the release's published `SHA256SUMS.txt` (a mismatch is deleted). It then closes RMPCS and runs setup in update mode, which keeps your shortcut choices, installs and reopens RMPCS. Nothing installs without your OK.
- **Drive health (Drive care):** read-only list of each physical drive with Windows' health status and, where the drive reports them, wear, temperature, read/write errors and powered-on hours.
- **Other startup locations (Startup apps):** read-only list showing whether Windows (Task Manager) has turned each Run entry off, startup-folder shortcuts, and scheduled tasks that run at sign-in or startup.
- **Before and after:** run summaries now also compare temporary-file totals and drive health before and after each manual or scheduled run.

## Tray update check and launch fixes v0.14.7

Right-click the RMPCS tray icon and choose **Check for updates** (directly under Open RMPCS) to open Settings > Updates and check official GitHub releases. If the optional tray action "Check for RMPCS updates" was added in Settings, it is no longer shown twice. Declining the Windows administrator prompt when opening the portable copy now simply leaves RMPCS closed instead of showing a setup error, and window placement can no longer crash the app if Windows refuses a move or a monitor briefly reports no usable area.

## Window fit and required administrator access v0.14.6

The main window now fits and centers inside the current monitor's work area before it appears, including at 1024 x 768. Reopening from the tray and display/DPI changes also clamp it to an available work area. The setup wizard points to **Settings > Installation & automation** for Windows startup.

Installed and portable RMPCS now require administrator access on every launch. Approve the normal Windows UAC prompt; cancelling leaves the app closed. There is no standard-session fallback or switch to disable this requirement. The adjacent **RMPCS.Startup.exe** launcher requests approval at Windows sign-in, then opens the visible or tray-only app. Keep it beside RMPCS.exe. Existing matching Run entries for this Windows identity and the machine are migrated when the updated app first opens; other users should open the updated app once or reapply startup. No credentials are saved and no Windows protection is disabled. Windows tools and custom tray commands still run through the normal desktop shell.

## Overlay sensor stutter fix and faster scans v0.14.5

Changing overlay appearance or layout (opacity, text size, font, transparency, position, display styles, widgets and similar) no longer closes and reopens the in-app hardware temperature sensors. Reopening re-probes the CPU, GPU and motherboard through the sensor driver, which could stutter the whole PC when several settings were changed in a row. Sensors now restart only when temperature sources, in-app reads or temperature display are switched. While polling, only the hardware that hosts your selected sensors is read; unselected GPU, motherboard and CPU devices are no longer re-read every five seconds. Discovery still reads everything. Gauges also skip redrawing when a value has not changed.
Faster file scans with unchanged safety checks: file listings now take sizes, dates and attributes from the directory read itself instead of asking Windows again for each file, and folder-link checks read each parent folder once instead of two or three times. On a 15,600-file test set the temporary-file preview went from 720 ms to 24 ms, the personal-file listing from 420 ms to 45 ms, and the duplicate scan from 8.1 s to 4.3 s with identical results. App-cache cleanup now confirms the app is still closed every 250 ms instead of listing every running process before each file (about 1.5 ms per check, up to 10,000 files). Every deletion still reopens the file and re-verifies its location, links, age and, for duplicates, its full hash and bytes.


## Transparent overlay right-click fix v0.14.4

With **Fully transparent background** on, the overlay and widgets can again be right-clicked (and dragged when unlocked) anywhere on their area, not only on the metric text. Windows passes clicks through fully transparent pixels of layered windows, so the background now keeps an invisible trace of opacity that still receives clicks. Click-through remains the only setting that lets clicks reach windows underneath.

## Overlay right-click options and layout fixes v0.14.3

Right-click the system overlay or any separate widget for quick options: lock, always on top, transparent background, separate widgets, click-through, metrics, display style, update interval, text size, width, opacity, font, network scale, position and display, plus **Overlay settings…** and **Hide**. Choices apply and save immediately, the same as **Save overlay settings**; dragged positions and widget locks are kept. While click-through is on the menu is unavailable; turn it off in Settings.

The left navigation now runs the full window height and the activity log sits only beneath the page, aligned with it. Saving the setup wizard (or other messages on Settings and Help) no longer expands the log over the page. Windows startup status no longer shows "The system cannot find the file specified (0x80070002)" when no older sign-in task exists.

## Windows startup, tray clicks and embedded activity log v0.14.2

Settings > Installation & automation now offers **Start Rusty's PC Toolkit with Windows**, a **This Windows user / All Windows users** scope, and **Launch closed to the system tray** directly below. Use **Save settings** to apply these Windows integration choices. User startup supports installed and portable copies; all-user startup requires administrator access and the protected installed copy. Sign-in launches request administrator approval through RMPCS.Startup.exe; cancelling leaves the app closed. Existing elevated sign-in tasks for the current user are removed when applying the new setting with administrator access. Maintenance schedules are separate. Windows can independently disable a startup entry in Task Manager; reapply after moving a portable copy. Startup registrations are excluded from settings backup/restore and interface reset.

A single left-click on the tray icon now opens a hidden/minimized main window; the next click hides it to the tray. Right-click > Open always opens it. The large right-hand results pane has been replaced by a compact, collapsible **Activity log** beneath the full-width tool page. It opens for output and keeps selectable text, scrolling, progress, manual run summaries and export. Sidebar mode retains its dedicated output page.

## Offline distributions v0.14.1

Each release now also includes an **offline-portable ZIP** with a `Redist` folder and a separate **offline setup EXE** embedding the same prerequisites. Both carry the optional PawnIO/LibreHardwareMonitor packages (RMPCS ships its own .NET runtime, so no runtime installer is needed). The portable launcher automatically uses local installers; offline setup supplies embedded packages to its optional sensor review. Consent, publisher/hash verification, progress, upgrade and shortcut choices remain in place. Missing or changed offline packages stop setup without an automatic package-download fallback. Windows certificate/revocation checks may still need internet; no security checks are bypassed. Sensors remain optional and monitoring stays off. See [offline instructions](Bootstrap/OFFLINE-README.md).

- [Offline setup EXE](https://github.com/remicks/RMPCS-Windows/releases/download/v0.14.9/RMPCS-Offline-Setup-0.14.9-x64.exe)
- [Offline portable ZIP](https://github.com/remicks/RMPCS-Windows/releases/download/v0.14.9/RMPCS-v0.14.9-win-x64-offline-portable.zip)

## Settings backup and disk cleanup v0.14.0

**Settings > Settings backup & restore** saves and restores saved preferences in installed and portable editions. Review before restoring; custom command transfers default off. Automatic monitoring, docking and update checks stay off after import. Windows startup tasks, schedules, drivers, logs and administrator settings are excluded. Backups are unencrypted; use trusted files.

**PC care > Disk cleanup** adds duplicate personal-file scanning and checkboxes for reviewed Chrome, Edge, Firefox, Discord and VS Code caches. Duplicate scans select nothing: review each extra/retained path, select individual extras and confirm permanent removal. Both copies are revalidated and compared byte for byte before deletion. Matching content does not mean a path is unnecessary. App cleanup targets only cache subfolders older than seven days while the selected apps are closed; profiles and settings are excluded. Caches rebuild, and cached offline content may be lost. These manual tools are not scheduled or included in one-click maintenance. Scan limits and unsupported layouts are explained in Help and [FILE-CLEANUP-SECURITY.md](FILE-CLEANUP-SECURITY.md).

## Minimal themes, fonts and consistency v0.13.13

Five minimal theme palettes, **Mono**, **Ink & Paper**, **Sage**, **Clay** and **Lilac Haze**, join the existing 14 (19 in total). Each is a low-saturation neutral palette with one restrained accent and matching Light/Dark surfaces, and meets the same contrast rules as the coordinated palettes. Five clean bundled fonts, **Outfit**, **Sora**, **IBM Plex Sans**, **Source Sans 3** and **Montserrat**, join the existing eight (13 plus Windows system). They are unmodified static Regular/SemiBold files from their official repositories at pinned revisions, with OFL licenses, recorded in Assets/Fonts/SOURCES.json and THIRD-PARTY-NOTICES.md.

Every page now shows its own one-line description under the title; the tray behavior hint moved to the Hide to tray buttons' tooltip. Standalone buttons share the same width, spacing and padding across pages and Settings. Help topics were checked against the current interface and corrected where labels, page names, counts or features had changed.

## Tray menu actions v0.13.12

Right-click the tray icon for Windows tools, settings pages, folders, power and sign-out options, quick actions (Empty Recycle Bin, lock, turn off display, clear clipboard, mute, play/pause) and RMPCS pages. **Settings → Tray menu actions** offers 90 built-in actions in eight categories plus up to 16 custom commands (a local program, file or folder, or an https:// link, with optional arguments). Order items, group them into submenus by giving them the same submenu name, or file each action under its category automatically. A recommended starter menu with three submenus is included; turning the option off leaves only Open, overlay and Quit.

Windows tools and custom commands always run as your normal Windows account. When RMPCS runs as administrator, they are handed to the Windows desktop shell instead of inheriting RMPCS's administrator rights; if that hand-off isn't possible, the action is not run. Built-in programs resolve only inside the Windows folder, and tools missing on a PC appear dimmed. Sleep, hibernate, sign out, restart and shut down ask first (optional); Empty Recycle Bin always asks.

## Setup wizard test build v0.13.11

The first time a Windows user opens RMPCS, a six-step setup wizard offers to choose the theme, accent color, font, tray behavior, start page, update checks, technical names, completion notices and an optional restore point before manual repairs. Appearance previews immediately and reverts if you leave without saving. The last step lists every change; nothing is saved until **Save and finish**. **Later** (or closing the window) asks again next launch; **Skip setup** won't ask again. Existing users upgrading from earlier versions are not interrupted. Run it any time from **Settings → Setup wizard**. The wizard never runs maintenance, elevates, enables sign-in startup or schedules, changes administrator mode, enables monitoring or installs sensor drivers. This is a test build; real first-run validation on clean Windows accounts is still needed.

## Reliability and hardening v0.13.10

Windows repair and network tool output (DISM, SFC, ipconfig) is logged as whole lines; long lines were previously split wherever an internal read buffer ended. When another Windows account or session holds the maintenance lock, RMPCS now reports that another session is running instead of a generic failure. The setup EXE's Microsoft runtime download allows TLS 1.3 with a TLS 1.2 minimum. Optional sensor-component folders are rejected if a non-administrator could delete files inside them. Cleanup previews of large folders are faster; deletion keeps every existing link, hard-link and final-path safety check.

## Simple names and expandable information v0.13.9

Drive choices now use volume labels and letters, such as **Games (D:) · SSD**, with **Local drive (D:)** as the unlabelled fallback. The letter remains visible for duplicate labels, and unverified media stays clearly marked. Labels are bounded display text only; validated volume identities still determine operation targets. Main free-space values use decimal GB; technical drive details retain GiB and the stable volume path.

Everyday wording is simpler: **Clean up & repair**, **Troubleshooting**, **Drive care**, **Refresh website address cache**, **Repair Windows components**, **Check drive**, **Optimize hard drive** and **Optimize SSD**. SSD optimization remains ReTRIM only, and HDD optimization still requires a recent successful check. Confirmations, cleanup previews and monitoring choices use matching plain-language names. Permanent deletion, disconnection, restart and other safety warnings remain visible.

In **Settings > Names & information**, independently enable **Show technical names next to simple names** and **Expand technical information automatically**, then **Save settings**. Details are available beside the related cleanup, scheduling, startup, monitoring, troubleshooting and drive controls; they can also be opened manually. Both settings default off and support preference undo. They change presentation only; selections, permissions, commands, schedules and safety gates are preserved. Native reports/logs retain full technical output. Help explains the new names and their earlier equivalents.

Installer EXEs now include their version: `RMPCS-Setup-0.13.9-x64.exe`. Release uploads, checksums and Discord links use the matching name; earlier published downloads retain their original filenames.

## Optional sensor setup and practical Help v0.13.8

The setup EXE offers a **Set up temperature sensors (optional)** switch, off by default, on its Where and how page (**Check the temperature sensor components** when PawnIO is already installed). It opens the shared review window only after RMPCS installs successfully; the installer stays visible while that window runs. The standalone MSI offers the same opt-in on its successful Finished page. Silent/basic MSI execution never downloads or installs sensors. If Windows reports a pending restart, complete the restart and use the in-app route instead.

To install later, including from a portable copy, open **Settings > Realtime system overlay > Temperature sources > Review / install optional sensor components**. Standard sessions request Windows administrator approval for this separate setup. Opening the review does not download anything; **Download & open official setup** begins verification and visible vendor setup. Cancelling or failing this optional stage keeps RMPCS installed. Installation does not enable temperature monitoring or low-level reads. Restart whenever the vendor requests it, then enable in-app reads, discover/select sources, choose their display styles, and Save overlay settings.

Both routes use the existing pinned hashes/publisher trust checks and protected component storage. Signature verification runs off the UI thread, setup windows show activity without inventing percentage progress, and a protected cross-process lease prevents simultaneous RMPCS component setup. The EXE additionally validates the installed helper files against an embedded manifest and holds them against write/delete while the helper runs. Windows security protections are never weakened; signed kernel code still has compatibility/security risks. Existing newer PawnIO registrations are retained rather than downgraded.

Help has quick links and numbered setup instructions for optional sensors, source selection, transparent widgets, overlay recovery, categorized navigation and drive optimization. Troubleshooting covers UAC, downloads/signatures, restarts, busy providers, unavailable readings, game/anti-cheat restrictions, off-screen/click-through recovery, hotkey conflicts and unsupported drives. Help is offline and searchable. Optional sensor license texts now accompany EXE/MSI/portable payloads at the app root as well as the source bundle.

## Temperatures, transparent widgets and categorized navigation v0.13.7

Main-screen sections now appear in categorized navigation trees; selecting a category never starts a maintenance action. Settings > Realtime system overlay adds a fully transparent background and separate metric widgets. Each widget can be dragged and locked independently; **Remember positions & locks**, then **Save overlay settings** persists its monitor and position. **Unlock widgets / disable click-through** provides recovery from locked transparent windows. Tray, Settings and the optional shortcut hide/show the whole session. Widgets share one sampler; hidden metrics are excluded and hiding every widget stops polling. High Contrast keeps solid readable surfaces. Desktop overlays cannot guarantee visibility over exclusive full-screen games.

Under **Temperature sources**, choose a local provider, discover its sensors, filter CPU/GPU/Storage/Motherboard/Firmware/Other, and select up to eight sources across providers. Windows firmware zones are explicitly labeled firmware rather than CPU cores. Windows storage, existing LibreHardwareMonitor/OpenHardwareMonitor WMI providers, and optional in-app hardware reads are separate choices. Temperature views support the same independent numbers/circle/value-circle/bar/graph combinations. The 0–120 °C gauge is a display reference, never a safety threshold. Missing, blocked, zero-sentinel or stale readings remain unavailable. Queries are bounded and serialized, run at most every five seconds, and save no readings. A provider can still report inaccurate or internally stale data.

**Review / install optional sensor components** is an explicit administrator-only option for Windows 11 x64. It downloads pinned official LibreHardwareMonitor 0.9.6 libraries and the PawnIO 2.2.0 setup. Downloads require fixed SHA-256 hashes; the setup also requires Windows Authenticode trust/revocation verification and the pinned namazso.eu signer. Components are staged under protected Program Files ACLs; unapproved dependencies and writable/linked component paths are rejected. Only the visible official setup is launched. Keep its administrator-only access defaults. No silent driver setup, automatic low-level enablement, fan/voltage controls or Windows security changes are performed. Secure Boot, Memory Integrity and the vulnerable-driver blocklist stay enabled as configured; if Windows blocks the driver, use the other providers.

Installation and driver-backed reads are separate opt-ins, both off by default. Signed kernel code can still have defects or firmware/anti-cheat incompatibilities; RMPCS does not guarantee universal sensor support. Stop in-app reads before gaming if required. Remove the shared PawnIO package separately through Windows Installed apps only after checking other software does not need it; RMPCS uninstall leaves it and the protected optional library directory intact. Future component updates require a reviewed RMPCS update rather than trusting a changing latest-download URL. See [SENSOR-SECURITY.md](SENSOR-SECURITY.md) and [third-party notices](THIRD-PARTY-NOTICES.md).

## Independent overlay metric views v0.13.6

In **Settings > Realtime system overlay > Metric display styles**, choose CPU, RAM, Network, system-drive space or uptime, then independently select **Standalone numeric values**, **Plain circle gauge**, **Circle with numerical value inside**, **Bar gauge**, and **History graph**. Any combination is supported, including numbers + a value circle + a bar + a graph. Plain circles and value circles are separate options and can coexist. The selected metric's on/off switch is unchanged. Switch metrics in the editor to review each one's saved view choices, then Save overlay settings.

CPU/RAM gauges show usage percentages; system-drive gauges show available space as a percentage of total capacity. Download and upload have separate displays sharing the network view choices. Their gauges/graphs use an explicit 1/10/100/1000 MiB/s reference, not link utilization; above-reference readings are labeled while standalone/inside-circle rates retain the actual value. Uptime gauges/graphs show the current 24-hour uptime cycle, with the actual elapsed duration in value circles. Unknown gauges have no filled arc/bar and are labeled unavailable rather than replaced by zero. Numeric views can remain available even when a gauge's reference is unavailable.

Hidden views trigger no extra sampling, and all view types can be off while a metric remains selected. All metrics/views off pauses the overlay timer. Graphs retain at most 60 samples per display, and the views add no animations, drivers, dependencies, privileges or network requests. Long combinations scroll within the overlay when click-through is off; the Hide control stays above the scrolling region. Existing v0.13.5 numeric/CPU-RAM graph choices migrate automatically. Metric views are persisted with the existing per-user preferences and undo safeguards. The setup-guide groundwork for v0.14.0 remains unchanged.

## Realtime system overlay v0.13.5

**Settings > Realtime system overlay** offers an optional desktop overlay for CPU usage, physical RAM, network download/upload rates, system-drive available space and Windows uptime. It is off by default. **Show / hide overlay** previews the form without saving; **Save overlay settings** saves only overlay choices. **Show overlay when RMPCS opens** displays it with the desktop app, including tray startup if that is separately enabled; it does not register Windows sign-in startup. The tray menu and optional **Ctrl+Alt+O** shortcut toggle visibility. Shortcut conflicts leave Settings and the tray available.

Choose metrics, 1/2/5-second updates (default 2), bounded CPU/RAM graphs, bundled/app font, text size, width, opacity, monitor and corner. Drag the unlocked frame, then **Use current position** and Apply to remember it. Position locking and click-through are independent options. The overlay does not activate itself, reserve desktop space or install hooks into other applications. It remains independent of the main window when that window hides to the tray, and exits with RMPCS. High Contrast overrides translucency. Missing/disconnected displays fall back to an available work area.

Sampling is sequential and runs off the UI thread. Hiding stops the timer and clears the in-memory baseline/graphs; a late sample cannot repopulate a hidden or reconfigured overlay. Graphs retain at most 60 samples, system-drive space refreshes at most every 30 seconds, and no monitoring values are saved or uploaded. CPU/rates need an initial baseline. Missing/reset counters, changed adapter sets, sleep/long sampling gaps and stalled reads show unavailable rather than invented zeros or spikes. Network rates sum active non-loopback/non-tunnel adapters; VPN/virtual adapters may overlap. CPU on systems with more than 64 logical processors is unavailable. Windows Fast Startup can preserve uptime.

No GPU/temperature/FPS/disk-activity metrics, sensor drivers, process injection, external tools, internet requests or additional administrator privileges are used. Exclusive full-screen applications and other topmost windows may cover the overlay. Automated fixtures and native-window checks cover controls, bounds, input styles, lifecycle and theme behavior; live read checks save availability counts only. Physical click-through, shortcut conflicts, display hot-plug/DPI transitions, extended-session overhead and accessibility still need supervised desktop validation.

## First-run guide groundwork for v0.14.0

Settings includes a manual **Preview setup guide** with six steps and Back/Next navigation for appearance, window behavior, monitoring and safety. The reusable `SetupGuide` catalogue/session is bounded and side-effect-free. This informational preview never applies settings, elevates, enables startup, contacts services or runs maintenance. It does not appear automatically and does not mark existing users as onboarded. Automatic first-run detection, a versioned per-user completion marker, editable draft choices with a final review/apply step, Skip/Later and replay from Settings are planned for v0.14.0. Protected startup/scheduling and maintenance will continue to require their own explicit review.

## Drive optimization v0.13.0

The new **Drives** section uses Windows' built-in `defrag.exe` for one explicitly selected volume. Refresh reads native storage descriptors. **Analyze drive** reports Windows' findings; **Defragment HDD** requires a successful analysis within 15 minutes and at least 15% free space. Verified SSDs offer **ReTRIM SSD** only (`/L`, the Windows equivalent of fstrim), never traditional defragmentation. Nothing runs on app launch or joins the cleanup queue.

This conservative first version supports accessible local NTFS volumes on a single basic ATA/SATA/NVMe data partition. Unknown or contradictory descriptors, removable media, RAID, USB, virtual/dynamic/recovery layouts, dirty and read-only volumes are blocked. Some otherwise usable hardware will be unavailable rather than guessed. Filesystem dirty-state checking is not a full drive-health diagnosis. Native descriptors depend on truthful Windows/controller reporting.

Administrator access is required. Optimization also requires confirmed AC power. RMPCS repeats identity/layout/media/space checks immediately before launching, passes a canonical volume GUID using structured arguments to the System32 executable without a shell, runs at Windows' default low priority, and uses the existing cross-session RMPCS maintenance lock. A failed operation never triggers another action. Progress output appears in Results & activity, with exit status saved in History. RMPCS waits for completion instead of forcibly killing disk work; keep the PC powered on. Windows' own optimization schedule is unchanged, and repeated manual runs are usually unnecessary.

Core policy/command tests, synthetic drive UI checks, read-only native discovery and the existing packaging/UI suites run during release builds. These checks never run a real defragmentation or ReTRIM. Supervised HDD/SSD completion, error, competing-Windows-operation, power-transition and hot-plug scenarios still need validation on disposable test storage. Keep backups; no performance gain or hardware repair is promised.

A Windows 11 x64 desktop maintenance app based on WMPCS 0.3b, with optional prerequisite setup, read-only health checks, cleanup previews, reversible Run-entry management, and scheduled care.

**This build retains the v0.3.1 permissions fix.** The initial v0.3.0 prerelease is superseded. RMPCS protects the startup-backup registry store with an explicit non-inheriting DACL granting access only to Administrators and SYSTEM. Protection is established before backup writes/restores; failure stops the change. Opening the corrected app elevated also protects an existing store. Administrator rights are needed to view disabled-entry backups as well as change them.

## Schedule recovery v0.12.2

If the RMPCS maintenance task is edited outside the app (for example in Windows Task Scheduler), Schedules now keeps the sign-in and maintenance switches usable and explains that the saved settings could not be shown. You can still turn the schedule off, or review the form and save to replace it. Saved logs record the running app version, and RMPCS.Core's version follows `release-version.txt`.

## Installer hotfix v0.12.1

The earlier v0.12.0 distribution incorrectly authored MSI ProductVersion and upgrade boundaries as **0.9.2**, so Windows could block an upgrade as a same/newer version. Its welcome text and launcher metadata were stale too. **Use the v0.12.1 MSI or setup EXE, exit RMPCS using Quit RMPCS first, and upgrade normally. An uninstall-first workaround is not required for this versioning bug.** Logs, interface preferences and disabled-startup backups are preserved; existing automatic tasks are retained during a major upgrade.

The MSI now derives its version from RMPCS.dll; independent release-version verification checks the app, MSI, upgrade boundaries, UI title, setup EXE and portable launcher. Build validation rejects deliberately corrupted copies reproducing the original mismatch. Double-clicking the same installed MSI now offers Repair or Remove; explicit removal confirms separately with Cancel as the default. Repair uses Windows Installer's standard omus mode, retaining newer files and restoring missing/older files, registered preferences and shortcuts. It is not a guaranteed replacement of every damaged equal-version file.

Post-install launch is suppressed when MSI reports pending replacement/restart flags. The setup EXE disables automatic launch after a restart-required result, including an earlier prerequisite restart requirement. Portable prerequisite setup defers opening the app if its runtime requires restart. No restart is forced.

See [Installer/AUDIT.md](Installer/AUDIT.md) for the recheck matrix and limits. Native condition tests use a restricted Windows Installer session that cannot change machine state. Actual elevated install/upgrade/uninstall, files-in-use, cancellation/rollback and restart behavior still need supervised Windows validation. MSI rollback covers its own resources; earlier prerequisite installation and uninstall task cleanup are not guaranteed to roll back. Do not uninstall just to test an upgrade when automatic tasks matter.

## New in v0.12.0 - more themes and fonts

Six new coordinated palettes are available under **Settings → Fonts & appearance → Theme palette**: **Ocean Slate**, **Nordic Frost**, **Forest Mist**, **Warm Sand**, **Rose Quartz**, and **Graphite**. Each provides distinct Light/Dark window, card, text, hover, selection and control colors. System mode follows the Windows appearance. The original eight accent presets and custom HEX/RGB option retain their existing base colors. Windows High Contrast overrides custom colors.

Five new embedded font families—**Lato, Poppins, Hind, PT Sans, and Oxygen**—bring the total to eight bundled families plus the Windows system option. Normal and emphasized faces are included; no font installation or runtime font download is required. Preview, save, discard, reset and preference undo work with the new choices. Original font files, licenses and pinned source hashes are included with the source bundle; installed/portable packages retain all copyright/license notices.

Validation covers all 14 presets in Light/Dark, body and secondary-text contrast across the new surfaces, input-border/switch visibility, accent contrast, preference round-trips, embedded font resolution and licenses, existing theme/navigation/sidebar checks, and distribution integrity. This adds appearance choices only; no maintenance or scheduling behavior changes.

## New in v0.11.0 - typography and interface refinement

The app includes **Barlow**, **Rajdhani** and **Atkinson Hyperlegible** as embedded fonts, with a **Windows system** option. Choose one in **Settings → Fonts & appearance**. Font/color changes preview immediately; **Save settings** keeps them and **Discard appearance preview** restores the saved look. Fonts work offline and are never installed into Windows. Input, help, result and confirmation text follow the selected font. Full SIL Open Font License texts and copyright notices are included with both distributions; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The source bundle includes pinned upstream paths and integrity hashes under Assets/Fonts.

**Back**, **Alt+Left** and the mouse Back button return through visited sections in both layouts, including sidebar Results & activity. They do not replay tasks, undo settings, cancel active work or exit the app. **Quit RMPCS** is a separate, clearly labeled action away from maintenance buttons. Closing/minimizing retains the configured tray behavior.

The interface now uses a consistent navigation rail, three Overview cards, grouped Settings, rounded task checkboxes/dropdowns, clearer focus states, and themed read-only text surfaces. Text selection/copy, report scrolling, keyboard controls and High Contrast color overrides remain available. Navigation selection colors are confined to the navigation headers and cannot override page content colors.

Validation includes bundled-font resolution from application resources, license-resource presence, live font preview/discard, Back history and branching, sidebar page/results routing, selectable and scrollable output, existing maintenance guards and packaging/integrity checks. Visual previews cover Light/Dark, all three bundled font families, sidebar and compact desktop layouts. Supervised Windows installation, assistive-technology/High Contrast transitions and broad beta testing remain necessary; this is an unsigned development prerelease.

## Compact sidebar

Choose **Sidebar** in the main window header for a phone-like, single-pane layout. Use the page picker for all existing tools and **Results & activity**; checks and maintenance show their output there automatically. **Full window** restores the standard layout and preserves the current session.

In **Settings → Sidebar**, choose the left/right edge, current or selected monitor, and a width of 360/400/440/480 scaled units. **Save settings** saves them with the rest of the page. Sidebar and reservation are off by default. The current monitor is captured when the sidebar opens; a missing selected display falls back to an available one with a status message. Display identifiers can change after hardware/driver changes; use **Refresh displays** to update the list.

**Reserve desktop space while visible** registers this window with the Windows appbar service, allowing maximized ordinary apps to leave room. It does not edit Windows' global work-area or taskbar settings. The sidebar stays above ordinary windows. Full-screen/exclusive apps, other always-on-top windows and Windows security UI can overlap it; reservation is not an exclusion/security boundary. Hiding to tray, minimizing, leaving sidebar mode and exiting release the reservation. Showing it again reacquires space; hidden sign-in startup reserves none. Registration failure is reported as overlay mode. Width follows Windows DPI, is capped at half the monitor, and may require scrolling on small/high-scale displays.

Existing task confirmations, administrator checks, tray preferences, themes and scheduling guards apply in both layouts. Layout changes never start maintenance. Monitor removal, DPI/work-area changes and Explorer restart trigger layout updates. Standard window bounds are restored or fitted to an available display when leaving sidebar mode.

Validation includes geometry/preference tests, WPF page routing, real positioning on three display layouts, hide/minimize/restore/disposal checks, and isolated appbar success/failure lifecycle tests. This development session has no Explorer appbar service: overlay fallback was verified, while live desktop reservation, Explorer restart, full-screen handoff and physical mixed-DPI hot-plug behavior still require supervised Windows validation.

## Downloads and first launch

- [Setup EXE with optional prerequisite installation](https://github.com/remicks/RMPCS-Windows/releases/download/v0.14.9/RMPCS-Setup-0.14.9-x64.exe)
- [Standalone MSI](https://github.com/remicks/RMPCS-Windows/releases/download/v0.14.9/RMPCS-Setup-0.14.9-x64.msi)
- [Portable ZIP with first-run launcher](https://github.com/remicks/RMPCS-Windows/releases/download/v0.14.9/RMPCS-v0.14.9-win-x64-portable.zip)
- [Runtime requirements and official Microsoft links](RUNTIMES.md)

**Installer filenames:** releases from v0.13.9 use `RMPCS-Setup-<version>-x64.exe`, matching the versioned MSI. Published v0.13.8 and earlier retain `RMPCS.Setup.exe` and their existing download links.

**Installed edition:** run the setup EXE for your downloaded version. It installs the embedded MSI; no separate .NET runtime is needed because RMPCS ships its own. The MSI installs under Program Files, offers branded desktop and Start Menu shortcuts and an uninstall entry, and leaves startup/schedules off. You can instead run the MSI directly.

**Portable edition:** extract every file and open `Launch-RMPCS.exe`. It verifies its companion app files and launches RMPCS. Use `Launch-RMPCS.exe --setup` to open the optional sensor setup screen. Keep the EXE, DLL and JSON files together. The portable app carries its own .NET runtime and installs no shared runtime.

The bootstrap launchers use the .NET Framework supplied with Windows 11 and do not require .NET 10 to show setup. The main application is published self-contained: its own .NET 10 runtime ships beside RMPCS.exe, so no shared .NET runtime is installed or used. See [Bootstrap/Build.ps1](Bootstrap/Build.ps1) for the launcher build process.


Microsoft's setup remains visible for its Windows permissions and license prompts. Cancelled or failed setup stops the chain. Restart-required results are reported; RMPCS's prerequisite launcher does not request an automatic restart. Runtime and MSI files are held against modification during verification/execution. The portable launcher similarly verifies and holds its app payload while the session runs.

## New in v0.9.2 - visible setup progress

The setup EXE has a dedicated Installation page with a larger progress bar, a current-phase message and a persistent taskbar window while it prepares files and waits for Microsoft/Windows Installer. Checksum/trust verification runs off the UI thread. Known-length downloads show download percentage; installer waiting uses an indeterminate activity indicator, with real installation progress in Windows Installer's own window. No overall percentage is fabricated.

The standalone MSI's full UI includes a modeless progress dialog before execution for installation, major upgrade, repair and removal. Its progress/status controls receive native Windows Installer events, including rollback updates. Completion, removal, cancellation and error screens remain visible for acknowledgment. Cancelling asks for confirmation and lets Windows finish rollback. The launcher cannot be closed to forcibly terminate an active child installer; cancellation during preparation is checked before the next process launch.

Windows Installed apps/basic UI uses native Windows Installer progress. Explicit silent switches remain supported. Windows owns UAC and Microsoft installer/license prompts; setup is not forced above other applications. Exit RMPCS from its tray menu before updating. Full elevated lifecycle validation is still pending; see release notes.

## New in v0.9 - simpler controls and complete app themes

Current patch: v0.11.0 includes visible setup progress and retains v0.9.1 native Windows-library loading restrictions to System32.

- **Guided Overview:** Check my PC performs a read-only health scan that opens with an At a glance summary; Review recommended care opens the maintenance selection without running it. Startup apps is a separate clear next step. The run action appears only while reviewing Maintenance. Less-used tools and raw startup-command details stay expandable. The window adapts to smaller work areas and content scrolls.
- **Startup-entry switches:** On means a common Run entry is present; Off means RMPCS has a saved disabled-entry backup. The switch does not claim Task Manager or Windows approval status. Administrator rights, confirmation, protected backups, current-value revalidation and conflicting-restore protection remain required. Loading/refreshing the list never invokes a write. Cancelled/denied changes return to the prior state; failures refresh the inventory rather than show unverified success. Stored commands are displayed only and never launched.
- **Theme-aware switches:** Window/tray, update and repair preferences, administrator prompting, sign-in startup, schedule enablement and idle/AC conditions use restrained switches. General settings still require Save settings; administrator prompting uses its separate Apply button. Startup and schedule switches apply only after confirmation, while Save & enable schedule applies the reviewed schedule form. Unknown task status disables its switches. Maintenance task selections remain checkboxes with a separate run confirmation.
- **Appearance in Settings:** System (follow Windows), Light and Dark modes; Midnight Purple, Electric Blue, Neon Cyan, Emerald Green, Crimson Red, Sunset Orange, Hot Pink and Gold accent presets; or custom HEX/RGB. Midnight Purple uses LootDrop's #D58AFF accent and a related dark palette. Save settings saves appearance and all general choices together. Preview is immediate; Discard appearance preview restores saved appearance. App-owned views, controls, dropdowns, grids, text, scrollbars, confirmations and tray menus share dynamic colors. Windows High Contrast overrides custom colors, and Windows theme changes are observed in System mode. Accent text and labels choose contrasting colors. Windows-owned file/UAC dialogs and installer surfaces retain their OS/installer styling.

Appearance preferences are bounded data stored alongside existing local preferences and covered by one-step preference undo. No theme downloads, external theme code, extra dependency, credential collection or maintenance category is introduced. Confirmation dialogs default to Cancel; Escape/window-close never approve a Yes/No action. Existing schedules and deletion/repair policies are preserved. See release notes for validation limits.

## New in v0.8

The original recommendations **6, 7, 10 and 12** are implemented:

- **Crash/stability reports (Diagnostics):** request 1/7/30 days of bounded System/Application event metadata, recurring source/ID counts and recent entries. No raw event messages, usernames or machine identifiers are collected. The report describes a sample, not a proven cause. Explicitly export the displayed report to a new local file; nothing is uploaded.
- **Restore points and undo (Protection):** request a restore point, then verify a new matching sequence/description before reporting success. Accepted-but-skipped requests are reported as unverified. Optional pre-repair creation in Settings applies only to manual DISM/SFC/Search resets; a failure requires a separate default-No confirmation to continue. No System Protection/service/frequency changes or automatic OS rollback. Restore points cannot recover permanently deleted personal files. One-step undo covers RMPCS interface/tray/update/repair preferences and the installed administrator-prompt preference, with expected-state checks; administrator undo also checks the Windows identity. Startup-entry restore remains separate. Undo does not reverse cleanup, repairs or schedules.
- **Network diagnostics (Diagnostics):** fixed Microsoft/GitHub DNS and HTTPS HEAD tests with normal TLS validation, no credentials/cookies/redirects and a 20-second overall deadline, plus five bounded pings to one OS-configured gateway. Multiple gateways are disclosed; ICMP filtering is not treated as proof of disconnection. No network resets are performed. Keep an in-memory baseline and compare the same target/gateway after a separately chosen manual repair; export explicitly to retain it. Gateway addresses may be private. Natural variation cannot establish that a repair helped.
- **Smarter scheduling (Automation):** opt-in 1/2/4-hour maintenance start windows and 15/30/60-minute maximum workload waits. Busy or unknown signals defer: CPU >=70%, RAM >=85%, aggregate network >=5 MiB/s, Windows full-screen/presentation/quiet state or active microphone sessions. No audio is recorded. Game/call/download detection is best effort, not guaranteed identification. Selected idle/AC conditions are rechecked after waiting. Skips and deferrals are logged, with existing opt-in tray notices. Guards never terminate an active repair. Existing schedules retain their behavior until explicitly changed.

Weekly windows crossing midnight belong to the scheduled start day. Windows use local wall-clock time, including timezone/DST changes; deferral budgets use elapsed time. Workload checks occur at most once per minute while waiting; an unavailable check defers and a preflight timeout skips. These are start safeguards, not continuous enforcement after maintenance begins. Only the protected installed edition can register privileged automatic tasks; portable users can run reports, restore-point requests and manual maintenance with the appropriate rights.

## New in v0.7

1. **Run summaries:** every completed manual/scheduled queue writes duration and failure/skip state, confirmed logical deletion totals, separately labelled Recycle Bin estimates, and a before/after available-space observation for the Windows OS drive. The last manual summary appears below Activity. These measurements do not prove repair success or attribute all space changes to RMPCS. Other work, compression, allocation, quotas and open handles can affect observations; failed cleanup may leave partial counters.
2. **Diagnostic archives:** History can export a selected saved run or the latest 30 RMPCS logs to a new local ZIP. The archive keeps original logs, writes a review manifest, and caps source data at 8 MiB per log / 32 MiB total. Active, linked, inaccessible and oversized logs are skipped. File handles verify final paths and single-link identity before reading; names cannot traverse ZIP paths. The chosen destination is created without overwriting and verified before log content is written. An unsuccessful export may leave an incomplete ZIP. Logs may contain private paths and command output. Review before sharing; archives are unencrypted and never uploaded by the app. No event-channel, browser, crash-dump or account data is automatically gathered.
3. **Completion notifications:** opt in under Settings and Save. A tray instance must be running in the same Windows sign-in session. Scheduled processes post only one bounded informational status code to that user's resident app; default Windows integrity isolation is preserved, and no incoming message can run maintenance or change settings. No paths, arbitrary text or credentials are sent. Notices are not authenticated evidence: check History/Activity. Delivery is best effort, rate-limited, not queued, and can be suppressed by Windows or an unavailable/closed tray. Manual runs use the same notification preference. No notification polling, service or extra task is installed.

The maintenance command set and existing deletion/repair safety rules remain unchanged. The v0.8 additions below keep privileged changes explicit; broader cleanup targets remain future work.

## New in v0.6 — Rusty's PC Toolkit

**Settings** now manages window/tray behavior, first-hide reminders, startup page, activity text size, default manual cleanup age, GitHub update preferences and the installed administrator-launch option. Save general preferences explicitly. The administrator option has its own Apply button, requires an elevated installed session and applies across Windows users. Defaults never save task selections or run maintenance. Interface reset leaves installation choices, administrator prompting, startup/schedules, disabled-entry backups and history intact.

**Updates:** Check manually in Settings, or opt into a launch check at most once per 24 hours. Automatic checks are off by default and do not run in scheduled maintenance processes. Preview releases are included by default because current RMPCS builds are previews. The checker contacts the official public GitHub API without credentials, sends no diagnostic/user data, compares semantic versions from the newest 100 releases, shows plain-text notes and opens a validated official release page on request. It never downloads or runs an installer. Responses are bounded to 2 MiB with a 20-second deadline and no redirects. Rate limits, offline conditions and missing channels are explained separately from a successful up-to-date check. Release browsing/installation remains manual.

**Help** is searchable offline and covers task risks, previews, repairs, networking, tray, automation, startup restore, updates, installation and privacy. It includes GitHub/Discord support links and a reviewable support summary containing only app/runtime/Windows version, architecture, elevation state and edition. This summary excludes usernames, paths, health data, startup commands and logs. Saved activity logs can contain private details and must be reviewed before sharing. Clear activity view preserves saved run logs.

**LootDrop:** [LootDrop for Windows](https://github.com/remicks/LootDrop-Windows) is a separate Degenerates Inc. app for discovering free-game offers and tracking a local wishlist and claimed collection. Official store links open in the browser; it does not collect store passwords or claim games automatically. Its GitHub link and description are available in Help.

Preferences are local to the running Windows identity and shared between portable/installed sessions; general preferences are stored under the current user's RMPCS registry key. Automatic-check attempt timestamps are separate from explicit preference saves. Elevating with different credentials uses that administrator's preferences/history. No GitHub authentication information is collected or saved.

## New in v0.5

The app uses a light Windows-style layout with vertical navigation, neutral surfaces, consistent fields and checkboxes, and a restrained rose accent. Additional/advanced tasks remain expandable; full-batch selection opens the advanced group for review.

The graphical setup wizard walks through requirements, a final preferences step, and successful completion. Choose whether to create desktop/Start Menu entries and whether the installed app should always request administrator access. These choices default on for a new install; saved choices are reused where available. Windows UAC still requires approval. Cancelling elevation leaves a standard session with protected actions disabled. The setting applies to the protected installed copy, across Windows users, and is stored under the machine's installation settings. Portable copies keep manual elevation.

On completion, **Run RMPCS after installation** defaults on. Click **Finish** to open the app, or uncheck it to finish without launching. Closing the completion window also finishes without launching. Failed/cancelled installation does not open the app. Opening RMPCS starts no maintenance. Startup to tray and schedules remain independently opt-in.

The standalone full-UI MSI also provides shortcut/admin choices and a completion launch checkbox. Basic/unattended MSI installs accept `CREATE_DESKTOP=0/1 CREATE_STARTMENU=0/1 ALWAYS_ADMIN=0/1`; they never launch RMPCS themselves. The EXE wizard passes these fixed properties and handles its own completion-page launch. Installer-managed shortcut components and preferences are removed on uninstall; protected disabled-startup backups remain preserved.

## New in v0.4

The app, taskbar, notification area, installer, shortcuts and Installed apps entry share a new shield/crown/pulse identity. A standalone icon pack includes a transparent PNG and an ICO with nine sizes from 16 to 256 pixels. The app has a compact header and expandable optional/advanced cleanup groups; confirmation prompts and original maintenance functions remain available.

### Tray and startup

Close or minimize the window to keep it in the system tray. Click the icon to reopen; right-click for **Open RMPCS** and **Exit RMPCS**. The app also has explicit **Hide to tray** and **Exit** buttons. Hiding does not stop an active task. Exit is blocked until that operation finishes; use **Stop after current task** to stop the remaining queue safely. A first-hide notification explains how to reopen/exit. If initial tray registration fails, the app stays visible and closing exits normally. It attempts to recreate its icon after Explorer restarts and restores the window if re-registration fails.

In **Settings > Window & tray > Windows startup**, **Start in tray** applies to normal launches and sign-in, independently of **Start Rusty's PC Toolkit with Windows**. Existing sign-in-only tray settings stay in effect for sign-in until you choose a value; normal launches stay visible by default. For a one-off tray launch, create a shortcut with target `"C:\path\to\RMPCS.exe" --tray`. RMPCS still asks for administrator permission as usual. The shortcut leaves any already-running RMPCS window alone. If the tray icon is unavailable, RMPCS opens normally.

In **Automation**, choose **Enable startup to tray** to register the protected installed app for this Windows user's sign-in. This is opt-in and starts only the desktop app, with no maintenance. Existing RMPCS startup tasks already use `--startup` and adopt tray startup after upgrading. Portable sessions support the tray but cannot register privileged startup from a writable folder. Maintenance schedules remain independently opt-in.

Reopening RMPCS signals the existing desktop session for the same Windows user, logon session and elevation level. Standard and administrator sessions are separate so an administrator relaunch can replace a standard window. No arbitrary commands or maintenance requests are accepted through the activation signal. Scheduled maintenance still uses the machine-wide operation lock.

Use **Exit** before upgrading or uninstalling: the title-bar close button now hides to tray. Tray residency runs no periodic cleanup, health scan or polling. Windows may put the icon in the notification overflow menu.

Build packages with `powershell -NoProfile -File Build-Release.ps1`. Use `-DesktopChecks` only in an interactive Windows session with Explorer. The build never installs a runtime or registers tasks. See RELEASE-NOTES.md for validation limits.

## New in v0.3

### Health snapshot

The Health tab reads a short CPU sample, RAM usage, local fixed-drive space, uptime, common pending-restart indicators, and up to ten recent matching failure events per System/Application log from the last seven days. It offers conditional advice for high resource use or low free space. It changes no settings and runs no repairs.

Unavailable checks are identified. A short high-CPU sample is not a sustained-load diagnosis, event records do not prove a cause, and this release does not assess physical drive health. Results stay in the live activity view unless you export them. A live health scan/startup-inventory test stores only a validation summary, not the underlying personal report.

### Expanded cleanup previews

Select categories and click **Preview selected file cleanup**. The table shows per-category counts, estimated MB and skipped entries; Activity shows notes and the first sixty paths per file category. Running rescans, so preview numbers can change.

New, opt-in categories:

- **Thumbnail caches:** only `thumbcache_*.db` under the current identity's Windows Explorer cache. Open/protected files are skipped; Explorer is not terminated.
- **Archived error reports:** user and machine Windows Error Reporting `ReportArchive` folders. Active `ReportQueue` folders are preserved.
- **Application crash dumps:** `.dmp` files in the current identity's CrashDumps folder. They can be valuable troubleshooting evidence.
- **Recycle Bins:** a Windows Shell query previews item count/size for the current identity across drives. Emptying permanently removes all current items regardless of the age filter. Before/after reclamation is an estimate and may be affected by concurrent changes.

New categories are excluded from Recommended care, the original full-batch preset, and scheduled profiles. Deletion is separately listed in the execution confirmation; Recycle Bin and diagnostic-data consequences are called out explicitly.

### Reversible startup-app management

The Startup tab inventories common Windows `Run` values: current-user 64-bit view and machine 32-/64-bit views. Commands are displayed as data and never executed by this manager. Administrator rights are required for changes.

**Disable selected** stores the exact string, registry type, scope and identity in a protected HKLM backup before removing the Run value. **Restore selected** restores that value and original type; it refuses a conflicting live value. Interrupted operations leave the backup available for recovery. A live value already matching its backup can be reconciled without overwriting it.

Scope is deliberately explicit: this manager does not edit Task Manager's StartupApproved state, startup-folder links, RunOnce, services, scheduled tasks or packaged startup tasks. A Run value's presence does not guarantee Windows will launch it. Use Automation for RMPCS's own sign-in task. Current programs are not stopped when a Run entry is disabled.

Disabled entries and protected backups are retained when RMPCS is uninstalled; restore entries in the app first if you want to reverse those choices. Current-user operations always apply to the Windows identity running RMPCS, including when different administrator credentials are used.

## Original maintenance functions

All WMPCS categories remain available: user/Windows temp files, `.pf` Prefetch cache files, Windows Logs, supported Windows Search catalog reset, DNS flush, DHCP release/renew, DISM image repair, SFC, and optional reboot. Prefetch layout metadata is preserved. Search reset uses the documented Windows Search API; database rebuilding continues in the background after the request succeeds.

File cleanup offers all eligible ages or older-than-one/seven/thirty-day cutoffs. Creation and modification times must both precede the cutoff. The engine rejects paths outside fixed roots, junctions/reparse points, hard-linked files, protected/read-only entries and files locked against its required access. It preserves directories and does not change ACLs, force unlocks, or disable services. Final resolved location, age and attributes are checked through the same handle used for deletion, while concurrent writing/deletion is denied. Deleted files bypass the Recycle Bin; age alone does not prove they are unused.

**Recommended care** uses seven-day temp cleanup, DNS, DISM and SFC. **Select full batch** selects the original advanced categories, all eligible ages and a restart; it does not run until you confirm the listed tasks. Prefetch clearing can slow launches temporarily, log removal deletes diagnostic history, and search rebuilding can consume resources and leave incomplete results.

Commands run sequentially using fixed Windows executable paths/arguments, without a maintenance command shell. DISM runs before SFC and may use Windows Update; a failed selected DISM repair skips SFC. Read repair output: an exit code alone does not prove every issue was fixed. DHCP release is optional and runs after repairs; renewal is attempted even if release fails or Stop is requested. It can interrupt internet, VPN and remote sessions, and reconnection is not guaranteed.

**Stop after current task** stops the remaining queue after the current operation finishes; it does not kill a repair. The window cannot close during its active operation. A machine-wide mutex blocks overlapping maintenance sessions. A selected reboot is suppressed on task failure or queue stop. Countdown choices are 10, 60 or 300 seconds. Save work before selecting reboot; Windows may force applications to close at countdown end. **Cancel restart** can also cancel a Windows shutdown scheduled outside RMPCS.

## Automation and history

Both features are opt-in and require the protected MSI-installed copy. **Enable startup** opens the GUI thirty seconds after this user signs in, with highest available rights, without running maintenance.

Daily/weekly care supports local 24-hour time, optional ten-minute idle detection, and optional AC power. The user must be signed in. Light care uses seven-day user/Windows temp cleanup plus DNS; Repair adds DISM and SFC. New cleanup categories, Prefetch/log cleanup, search reset, DHCP release and reboot are excluded. No passwords are stored.

Missed runs may start later when conditions allow. Tasks do not wake the PC or force a running repair to end on resumed activity, battery changes or a timeout. Logging out, shutting down or forcibly closing a process can still interrupt it. An overlapping scheduled run skips. Removing a task does not terminate an already-running Windows tool.

History displays the newest thirty local run logs under `%ProgramData%\RMPCS\Users\<your account>\Logs` (before 1.0.8: `%LOCALAPPDATA%\RMPCS\Logs`, copied across once). Eligible RMPCS log files older than thirty days are cleaned on a new run with the same validated engine. Each log and the live view are bounded. Logs may contain local paths and network details; nothing is uploaded by the app. Export is user-directed.

## Uninstall and release status

Close RMPCS and finish active maintenance, then uninstall through Windows Installed apps or the MSI. The uninstall action removes only matching RMPCS automatic tasks before files/shortcuts are removed. It rejects detected active RMPCS maintenance/tasks. User logs and startup-manager backups/choices are retained. Upgrades preserve task registrations targeting the installed executable.

RMPCS 1.0 is a stable release; the setup files are not yet code-signed, so Windows SmartScreen may warn before running them (the published SHA256SUMS.txt lets you verify each file). Build/GUI smoke tests, isolated workflow checks, launcher self-checks and offline MSI verification are performed. Live elevated install/uninstall, real startup-entry mutation, task execution, repairs, index reset, Recycle Bin emptying and reboot require supervised validation on a suitable test PC. No live cleanup or configuration changes are made as build tests. Junction fixture creation remains blocked by this execution environment.

## Build from source

On Windows 11 with the .NET 10 SDK, from the source root:

```powershell
dotnet run --project RMPCS.Tests/RMPCS.Tests.csproj -c Release
dotnet publish RMPCS.App/RMPCS.App.csproj -c Release -r win-x64 --self-contained true -o artifacts/App
dotnet artifacts/App/RMPCS.dll --smoke-test
dotnet run --project RMPCS.Packaging/RMPCS.Packaging.csproj -c Release -- artifacts/App Installer/TaskCleanup.ps1 artifacts/RMPCS-Setup-0.13.8-x64.msi
dotnet run --project RMPCS.Packaging/RMPCS.Packaging.csproj -c Release -- --verify artifacts/RMPCS-Setup-0.13.8-x64.msi artifacts/App Installer/TaskCleanup.ps1
./Bootstrap/Build.ps1 -AppPath artifacts/App -MsiPath artifacts/RMPCS-Setup-0.13.8-x64.msi -OutputPath "$PWD/artifacts/Bootstrap"
```

The bootstrap compiler is the Windows .NET Framework x64 C# compiler. No external MSI compiler or third-party runtime package is required. Build the MSI after publishing the app, then build the launchers so their embedded payload/manifests match that exact release. Never change app files inside a portable package without rebuilding its launcher manifest.

Author: Rusty. Support: discord.beer/thelocker. RMPCS does not guarantee higher FPS or repair hardware/driver faults.

## Discord release announcements

Release notifications use the repository Actions secret `DISCORD_WEBHOOK_URL`. The URL is never stored in source, outputs or downloadable application files. The publishing workflow calls a separate read-only notification job only after release creation and asset upload succeed. A published-release trigger also supports releases published manually in GitHub. Both preview and stable releases are supported; the expected installer, portable/source/icon archives, runtime requirements and checksum file must all be fully uploaded.

Announcements are posted by the workflow's own script (`prepare-discord-release.cjs send`), with no third-party action. Signed releases are published by hand, so the workflow runs on `release: published`; a Discord action would then post that event's full release notes instead of the summary, because `GITHUB_EVENT_PATH` cannot be overridden. The script receives the webhook secret and sanitized public release data, with no repository-write permissions or persisted checkout credentials. Announcements include download links, a preview label when applicable and three short highlights. Release-note @ characters are neutralized and the post disables all mentions. A bounded preflight checks the official webhook URL format and published release metadata without contacting Discord. Delivery waits for Discord's confirmation, never follows redirects, retries only on rate limits and reports failures without printing the webhook.

Workflow changes on main run tests and preflight only and never post to Discord. In Actions, **Announce RMPCS releases** can validate an exact existing release tag with its Send option left off, or send/retry an announcement when explicitly selected. Network delivery has no exactly-once guarantee; inspect the channel before manually retrying a notification whose result is uncertain. Retry the announcement workflow rather than rerunning the immutable release publishing job. A notification failure leaves the published release available and visible as a failed announcement job.

## License

Copyright (C) 2026 remicks (Degenerates Inc.)

RMPCS (Rusty's PC Toolkit) is free, open-source software licensed under the [GNU General Public License v3.0](LICENSE). You may use, study, change and share it. Anyone who distributes a modified version must also make its source available under GPL-3.0. RMPCS is provided without any warranty; see the license for details.

Bundled fonts and the optional LibreHardwareMonitor and PawnIO sensor packages keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [SENSOR-SECURITY.md](SENSOR-SECURITY.md). The license covers the code, not the RMPCS, Rusty's PC Toolkit or Degenerates Inc. names and artwork. How releases will be signed is described in the [code signing policy](CODE-SIGNING-POLICY.md).
