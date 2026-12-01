RMPCS v0.14.16 - Startup manager tabs and interface cleanup

- Startup apps now separates current-user Run, all-user Run, 32-bit Run, both startup folders, scheduled tasks and Windows approvals into selectable tabs.
- Each location starts read-only and has its own session-only Editable switch. Every startup change asks for confirmation and checks that the source/state still matches.
- Startup-folder and Windows approval changes preserve the original approval bytes and leave shortcuts/commands in place. Unknown approval formats remain locked. Scheduled-task changes only set enabled state; protected Windows and RMPCS tasks remain view-only.
- Removed redundant Back buttons and the administrator-session label. Keyboard and mouse Back history remain available. Sidebar mode moved into the navigation footer.
- Added a fixed Settings save bar outside the scroll area, saving appearance and general preferences through the existing save handler.
- Isolated tests do not change actual startup entries, task states or user preferences. Live elevated startup mutation still requires VM validation before relying on the new editing paths.
