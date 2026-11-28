RMPCS v0.13.12 - Tray menu actions

- Add Windows tools, settings pages, folders, power options, quick actions and RMPCS pages to the tray icon's right-click menu. Settings > Tray menu actions offers 90 built-in actions in eight categories, including Task Manager, Device Manager, Services, Event Viewer, Control Panel pages, Windows Settings pages, Downloads and Startup folders, Lock, Sleep, Sign out, Restart, Shut down, Empty Recycle Bin, Clear clipboard and Mute.
- Add up to 16 custom commands: a name plus a local program, file or folder (or an https:// link) with optional arguments.
- Group items into nested submenus by giving them the same submenu name, or file each action under its category automatically. Reorder, remove and regroup items, then Apply. A recommended starter menu with Windows tools, Quick actions and Power & session submenus is included and can be restored at any time.

Safety: Windows tools and custom commands always run as your normal Windows account. When RMPCS runs as administrator they are handed to the Windows desktop shell rather than inheriting administrator rights, and if that isn't possible the action is not run. Built-in programs resolve only inside the Windows folder with fixed arguments; missing tools appear dimmed. Custom commands reject network, relative and extended paths, quotes and control characters. Sleep, hibernate, sign out, restart and shut down ask first unless you turn that off; Empty Recycle Bin always asks with Cancel as the default. The tray menu is stored with your preferences, so Save, Reset and Recovery undo include it.

Validation: new core checks cover the action catalog, custom-command validation, menu limits, submenu layout, confirmations, preference round-trips and undo at maximum size. A new tray-menu UI self-check exercises adding, grouping, reordering, custom commands, deleting, applying and building the nested menu in an isolated session. The unelevated desktop-shell hand-off was verified on Windows 11 (the launched process's parent is Explorer), and the themed nested menu was rendered on screen. No tray action was run by the automated checks. Running as administrator with the hand-off, and each action on clean Windows editions, still need supervised validation.

Includes RMPCS-Setup-0.13.12-x64.exe, standalone MSI, portable ZIP, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading.

Unsigned development prerelease.
