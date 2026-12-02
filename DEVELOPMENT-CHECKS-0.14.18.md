# RMPCS 0.14.18 overlay label verification

Added a Metric and sensor labels editor on the System overlay page, saved by the existing fixed Apply overlay settings button. System metrics, gaming metrics and discovered temperature sensors support optional custom names. Empty labels restore the original names; changes apply to both combined overlays and separate widgets.

Validation:
- Release build and publish succeeded with zero warnings and errors.
- Core suite: 1,066 checks passed, including label persistence, old preference defaults, invalid JSON, unknown keys, blank/reset behavior, bounded Unicode names, and independent identifiers for matching display names. The existing junction fixture remains unavailable in this environment.
- Overlay resize/layout/save/label UI suite: 35 checks passed, including switching between draft names, sensor catalog refresh, multiple-label saves, reload/reset, separate widgets, unchanged source identities, no provider restart on rename, and draft preservation during geometry saves.
- Existing monitoring/native-window suite: 271 checks passed; gaming lifecycle: 9; navigation/pause: 14. Synthetic metrics only; no live hardware reads, game capture, probes or user preference writes.
- Installer regression suite: 80 checks passed. Setup bootstrap: 33; portable bootstrap: 32. No installation or upgrade executed.

Labels are plain text, limited to 48 characters, stripped of control/format characters, and stored by stable metric/sensor key independently of source names, units, readings and widget placements. Up to 64 overrides are retained; unselected sensors keep their custom names for later use.

Remaining hands-on validation: real sensor discovery and label presentation on the user's hardware, and installed upgrade/restart persistence. Offline packaging requires the pinned runtime inputs available in release CI.
