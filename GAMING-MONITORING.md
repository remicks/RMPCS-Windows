# Gaming overlay (v0.14.12)

Monitoring > System overlay > Gaming metrics adds optional app FPS, mean frame time, 1% low FPS, P95 frame time, GPU busy time, frame-to-display latency, ICMP round-trip time, jitter and no-reply rate. Each can use the existing themed numbers/rings/bars/graphs and detached widgets. Gaming is off by default.

## Explicit capture only

Select metrics, download optional frame capture support, refresh running apps, select the actual game process, then Start frame capture. Choosing options or displaying the overlay does not start capture. A PID and process start time identify the selected instance; an exited/reused PID is rejected. Game executables/arguments are never launched. PresentMon's standalone console uses Windows ETW, a unique RMPCS session, one process ID, stdout-only CSV, v2 metrics, input tracking disabled and terminate-on-process-exit. No game injection, service installation, new kernel driver, input recording or compatibility bypass is requested. No ETL/CSV files are saved.

Capture stops on exit, manual Stop, hiding the overlay/all frame widgets, or disabling its last visible frame metric/view. It does not resume automatically. Cleanup stops only the unique ETW session owned by this instance, terminates the helper when necessary, and clears readings. Other PresentMon sessions are not stopped. Appearance/layout changes do not intentionally restart capture. Capturing and drawing can add overhead. Some games, protected processes or anti-cheat configurations may reject capture. Desktop windows can be hidden by exclusive full-screen games; borderless/windowed mode may help.

## Capture component and provenance

- Official source: https://github.com/GameTechDev/PresentMon/tree/v2.6.0
- Download: https://github.com/GameTechDev/PresentMon/releases/download/v2.6.0/PresentMon-2.6.0-x64.exe
- Size: 980,320 bytes.
- SHA-256: `b2a706bc6ad475749e3b7e3409263aa1e6906d45bdcf993f6dbc0f660188f1af` (official release asset digest).
- License: MIT; `PresentMon-LICENSE.txt` is distributed with RMPCS.

Downloads are on request, limited to HTTPS GitHub/release-asset hosts, bounded to the exact size and two minutes, hashed before promotion, and staged in an administrator-protected Program Files directory. The exact hash and protected storage are checked again before capture; a read handle prevents ordinary replacement while running. A hash pin verifies reviewed bytes; it is not an independent security audit or guarantee of anti-cheat compatibility. PATH, user aliases and arbitrary selected executables are not used for the helper. No runtime auto-update is performed. The optional component directory is independent of the main installer and contains no installed service/driver.

## Metric definitions and bounds

- In-memory frame history: up to ten seconds / 10,000 valid frames, filtered to the requested PID. The busiest fresh swap chain is used, never a sum of several surfaces. No new frames for three seconds means unavailable. Missing optional ETW fields stay unavailable.
- App FPS: `1000 / mean(FrameTime)`; application frame pacing, not the desktop overlay refresh rate, generated-frame count or measured displayed FPS.
- Mean frame time: average v2 `FrameTime`, in milliseconds.
- 1% low: `1000 / mean(slowest ceil(N * .01) frame times)`, requiring at least 100 frames. Other tools may use different definitions/windows.
- P95: nearest-rank 95th-percentile frame time, requiring 20 frames. This is not a maximum or a full per-frame timeline.
- GPU busy: average of available v2 `GPUBusy` samples; not system GPU utilization.
- Frame-to-display latency: average available v2 `DisplayLatency`, from CPU frame start to display; not click-to-photon/end-to-end input latency.
- Graphs keep at most 60 overlay refresh samples; they show rolling aggregate metrics, not every individual frame. Gauge references are display scales, not health/temperature limits.
- Widget layout storage remains bounded: at most 23 placements (15 fixed system/gaming metrics plus eight selected temperatures), at most 8 KiB layout JSON; preferences retain their existing 64 KiB overall bound.

## Explicit latency probe only

Choose a literal unicast IPv4/IPv6 address and Start latency probe. The address is for the current session and is not saved. No DNS lookup, hostname discovery, game traffic interception or automatic server selection is used. One 32-byte ICMP request is sent every 1-2 seconds, including a reply wait capped at one second. The destination sees the probe's network connection.

Statistics retain at most 30 recent attempts. RTT is the most recent successful reply, or unavailable if the latest attempt failed. Jitter is the mean absolute RTT difference between adjacent successful attempts; gaps are not bridged. No-reply rate counts failed ICMP attempts, not measured UDP/TCP/game packet loss. Firewalls, rate limiting and ICMP deprioritization can prevent replies while a game works normally. The endpoint may be a router or public host and need not represent the game's own server RTT. No probes run until Start; hiding/disabling their metrics, Stop or exiting cancels them. Stale probe data is cleared.

## Development validation limits

Core fixtures exercise parser rejection, calculation definitions, stale/partial data, history bounds, address validation and preferences. Synthetic UI checks exercise controls, graph/widget integration and the prohibition on real capture/network work in test mode. This environment cannot resolve github.com for native downloads, so real PresentMon execution, ETW cleanup under a game, anti-cheat behavior and GPU/display-latency coverage require Windows VM/game validation. No real game capture or public latency probing was performed during development.

### Reproduce an overlay overhead comparison

This is a manual test, not a performance claim. Keep one external frame-time measurement tool running the same way in all three cases; otherwise hiding RMPCS's overlay also stops its own frame capture and the control has no comparable data. Use a supported read-only tool and distinct capture sessions. If the platform refuses concurrent capture, stop the run rather than changing the measurement method or trying to bypass the restriction.

Use the same locally launched game, executable/process, route, resolution, settings, output display mode, FPS limit, drivers, warmed caches, and background activity. Keep RMPCS and its monitoring settings otherwise unchanged. Compare: **overlay hidden**, **overlay visible with RMPCS frame capture stopped**, and **overlay visible with RMPCS frame capture active**. Warm each configuration before recording, measure the same segment, repeat at least three times, and rotate the scenario order between repeats. If capture or any scenario changes the active process or settings, discard that set. Retain local CSVs with one process and one frame-time column in milliseconds; don't upload them or mix engine/capture modes or different units.

For each set, manually export the same frame-time metric to three CSVs (exclude warm-up and non-frame rows), then run:
```text
python Tools/overlay-overhead.py hidden.csv overlay.csv overlay-capture.csv --column FrameTime --hitch-ms 25
```
The script reads only the three named files. Compare repeat-to-repeat variation first, then p95/p99 frame time and hitch rates along with FPS. Report capture failures and scene variance instead of inferring an improvement from a single run. No live game measurements were taken for this change.
