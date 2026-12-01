RMPCS v0.14.13 - Resizable navigation and relocated window actions

- Removed Updates and Hide to tray shortcuts from the desktop header. Update and tray capabilities remain available through Settings and the existing tray menu.
- Added a mouse/keyboard navigation divider with a 160-360 layout-pixel width range. The activity log stays aligned with the tool pane. Width is stored per Windows identity separately from Settings undo.
- Moved Quit RMPCS directly beneath Pause care in the navigation footer and the version label to the bottom right. Compact sidebar mode retains its Quit action and version label.
- The navigation Pause/Resume care switch is enabled only during a care run in this window, with a known saved pause state. Health checks, previews and other busy work do not enable it; its handler also rejects idle activation.
- As requested, Pause care retains scheduled-care semantics: it changes future scheduled runs, not the current task. The tray switch remains available while idle, including to resume scheduled care after a run ends.
- Existing exit confirmation, task-running exit protection, sidebar mode, update settings, mandatory administrator launch, and gaming monitoring are retained.

Verification
- Core/UI/build/package results are recorded in DEVELOPMENT-CHECKS-0.14.13.md. No actual maintenance was run to test pause state.
- Native local-model and desktop bridge connections were unavailable in this session, so no local-model output was used despite the requested +local review.
