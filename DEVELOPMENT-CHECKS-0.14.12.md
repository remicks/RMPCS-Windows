# v0.14.12 integration checks

Upstream baseline: GitHub main `ca823f8f6fa0e217a462e4d218abf33eb4d5cfd9`, v0.14.11. Its complete source tree matches `88a89d84b97e0feb40703bf4951de4348b257f43`. A separate clean checkout is retained in `RMPCS-Windows-latest`. The unpublished gaming work was preserved before merging.

The integration retains grouped navigation/icons, tray state badges, Pause automatic care, taskbar visibility, exit confirmation and remembered window bounds. Gaming is the next patch release, v0.14.12. The friendly-label refresh now retains Gaming metrics in the display-style selector; previously that refresh removed the seventh item.

Completed in this environment:

- Clean upstream source: 950 core checks.
- Integrated source: 987 core checks and a Release app build/publish with zero warnings/errors.
- 759 synthetic UI/native checks: 9 gaming lifecycle, 265 overlay/guide, 82 presentation/font, 189 sidebar across three displays, 161 theme, 36 tray menu and 17 setup wizard checks. Live shell reservation was unavailable, so sidebar fallback/isolation checks ran instead. Real notification-area/DPI coverage is still needed.
- MSI payload verification and 80 installer version/upgrade/condition/corruption checks, without installation or repair.
- Setup and portable bootstrap checks: 33 and 32, without downloads, installation or launching the production application.
- Local setup EXE, MSI, portable ZIP and SHA-256 list generated under `artifacts/v0.14.12`.

UI checks used an isolated test host with the real embedded fonts/artwork and UI synchronization context. They did not save user preferences, run maintenance, start game capture, install drivers, inject into games or send network probes.

Still required before treating gaming capture as live-tested: actual PresentMon download/execution, ETW cleanup with a real game, GPU/display-latency coverage, anti-cheat/full-screen compatibility, network probe behavior and VM upgrade. Native downloads from github.com are unavailable in this execution environment. See GAMING-MONITORING.md for metric definitions, privacy and bounds.

Local-model offloading was requested with +local. RustyLlama's saved loopback endpoint did not respond to health checks, including an authenticated check. The user was prompted to launch it; no prompts were submitted and no local-model output was used. Credentials remained outside the repository.

This integration has not been pushed or published.
