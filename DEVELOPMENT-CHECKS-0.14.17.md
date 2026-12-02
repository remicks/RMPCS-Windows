# RMPCS 0.14.17 overlay verification

Implemented width/height drag handles, wrapping horizontal / single-column vertical metrics, Left/Center/Right labels/values/gauges, independent widget sizes, and a fixed overlay-page save footer. Not published.

Checks
- Release application publish succeeded without warnings/errors.
- Core suite: 1,053 checks passed. Includes legacy preference migration, custom size bounds, invalid layout/alignment values, preference/undo compatibility, widget dimension round trips, and global-size reset preserving widget position and locks. Existing junction fixture remains unavailable.
- New resize/layout/fixed-footer UI suite: 26 checks passed. Covers horizontal rows and wrapping, rounding slack, all three alignments and gauge geometry, vertical layout, context menu routing, one geometry save on release, unchanged graph history and sensor restart count, cancelled/locked/click-through resizes, huge resize monitor containment, desktop pin and non-activating tool-window styles, individual widget dimensions without reopening hidden widgets, fixed footer at 960x620, save validation, and geometry-only saving that preserves other monitoring choices and draft controls.
- Existing overlay/guide/native-window suite: 271 checks passed, plus gaming 9 and navigation 14. Presentation: 82; sidebar: 189 across three display surfaces. Sidebar shell reservation is unavailable here; fallback remains covered.
- MSI payload/version verification and 80 installer upgrade/native-condition/corruption regression checks passed. Setup/portable bootstrap checks: 33/32. No live installation, repair, removal or custom action ran.

Behavior and boundaries
- Resize uses WPF Thumb drag events. Right/bottom/corner handles appear only when unlocked and not click-through. Geometry is stored once at the end of a successful drag; cancellation restores the previous geometry. Saving geometry neither reconfigures collection nor saves unrelated draft choices, and preserves hidden widget visibility.
- Vertical mode uses one complete metric cell per row. Horizontal mode wraps full cells into rows as available width changes; system, temperature and gaming displays share the same panel. Labels, numbers and gauge groups align within each metric cell. Font/gauge size remains controlled by existing font/text/view choices.
- Width range: 180-1600 scaled pixels; height: 120-1600 or 0 for content fitting. The monitor work area provides an additional cap, including at different DPI. Individual widget layouts now include optional dimensions; old layouts inherit global size. Global size controls clear size overrides while keeping positions and locks.
- Overlay Apply saves separately from general Settings and stays below the scroll viewport. Test-mode saves only change isolated in-memory preferences. No actual saved user preferences, live monitoring, sensor reads, game capture/probes or system settings were changed by tests.
- The new UI suite is part of the existing monitoring UI entry point, so release CI includes it. Synthetic previews were generated and inspected.

Remaining live validation: actual mouse/touch capture and edge/corner interaction, user preference persistence after restart, mixed-DPI display moves/disconnects and display scaling, and normal installed upgrade on the user's PC. Synthetic event tests are not a substitute for physical-pointer validation. Offline packaging shares this source but requires the pinned Redist inputs available to release CI.

No local LLM was used.
