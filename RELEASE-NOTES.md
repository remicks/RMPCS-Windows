RMPCS v0.14.17 - Resizable overlay layouts

- Added drag handles for overlay width, height and the bottom-right corner. Size and position save on release; graph history and sensor sessions stay intact. Position/size locks and click-through disable interactive resizing.
- Added horizontal and vertical metric arrangements. Horizontal cells wrap into rows as the window changes size, with the same layout for system, temperature and gaming metrics.
- Added Left, Center and Right alignment for metric labels, numbers and gauge groups, available on the overlay page and right-click menu.
- Width and height accept custom scaled sizes; height 0 fits the content. Individual widgets remember their own dimensions. Global size choices reset individual size overrides while retaining positions and locks.
- Added a fixed Apply overlay settings bar outside the overlay page's scroll area.
- Kept desktop pinning, non-activating window behavior, monitor fitting, sampling limits and opt-in monitoring/capture behavior.

Local build and synthetic checks are recorded in DEVELOPMENT-CHECKS-0.14.17.md. Actual pointer resizing and mixed-DPI monitor transitions still require hands-on validation.
