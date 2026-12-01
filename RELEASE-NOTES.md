RMPCS v0.14.12 - Gaming-focused system overlay

New optional metrics
- App FPS (rolling mean), mean frame time, 1% low FPS, P95 frame time, GPU busy time and CPU-frame-start-to-display latency when supported by Windows/PresentMon.
- Separate explicit ICMP latency probe: round-trip time to a chosen IP address, mean adjacent-successful-RTT jitter and no-reply rate across the last 30 attempts.
- Existing themed numbers, circles, bars, graphs and detached widgets support the gaming metrics, with an FPS visualization reference setting.

How it works
- Monitoring > System overlay > Gaming metrics. Enable the metrics, download verified optional PresentMon 2.6.0 support, refresh running apps, select the actual game process and Start frame capture. No game is launched or injected into; no new driver or service is installed.
- Captures use a unique Windows ETW session, one selected PID/process instance, input tracking off and stdout-only data. Frame history stays in memory (up to 10 seconds / 10,000 frames). Missing/stale values stay unavailable. Only the busiest fresh swap chain is used; multiple surfaces are not summed.
- 1% low requires 100 frames and uses 1000 / average of the slowest 1% of frame times. P95 requires 20 frames. GPU busy is per-frame work duration, not total GPU utilization. Display latency is not end-to-end input latency. Frame-generated/displayed FPS is not claimed.
- Start latency probe explicitly contacts the IP address in the form every 1-2 seconds. No hostnames, automatic game-server discovery or traffic interception. The destination sees the probe. ICMP blocking/rate limiting can look like loss without game packet loss.
- Capture and probes never start automatically, including when restoring settings or showing the overlay at startup. Hiding their widgets/overlay, disabling their views, Stop or exiting stops collection and clears history. Restart explicitly after hiding. Other PresentMon sessions are not stopped.
- PresentMon is downloaded from the official release with an exact size/SHA-256 pin into protected Program Files storage and reverified/held before use. Its MIT license is included. No executable is accepted through PATH or an arbitrary file picker.

Validation and limits
- Core fixture checks cover preferences, CSV validation, rolling frame statistics, stale/bounded data and ICMP statistics/address validation. Synthetic UI checks cover metric/widget controls and prevent real capture/network activity in test mode.
- This environment cannot resolve github.com for the native optional download. Real game capture, ETW cleanup, GPU/display metrics and anti-cheat compatibility need supervised Windows VM/game validation. No real game capture or public network probe was performed during development.
- Exclusive full-screen games can cover this desktop overlay; borderless/windowed mode may help. Capture and drawing can add overhead. See GAMING-MONITORING.md for exact definitions and limits.

Retained from v0.14.11
- Grouped navigation icons, tray running/review/paused badges, persistent Pause automatic care, taskbar visibility, exit confirmation and remembered window bounds remain included.

Local integration verification
- 987 core checks, 759 synthetic UI/native checks, 80 installer regression checks and setup/portable bootstrap checks passed. Release app build/publish had no warnings or errors. Live sidebar shell reservation was unavailable; fallback checks passed. VM/game validation remains pending.
