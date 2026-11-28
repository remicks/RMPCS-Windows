RMPCS v0.13.11 - First-run setup wizard (test build)

- New Windows users now see a short six-step setup wizard the first time they open RMPCS: theme, accent color and font (with live preview), tray behavior and start page, update checks and technical names, and an optional restore point before manual repairs.
- Nothing is saved until the final review step, which lists every change. Later asks again next launch, Skip setup won't ask again, and existing users upgrading from earlier versions are not interrupted.
- Run the wizard any time from Settings > Setup wizard. It replaces the informational guide preview from v0.13.5.

Safety: the wizard only saves interface preferences, after the review step. It never runs maintenance, elevates, enables sign-in startup or schedules, changes administrator mode, enables monitoring or installs sensor drivers. Preferences are saved before the completion marker, so a failed save keeps the previous preferences and offers setup again. Recovery > Undo last interface preference change reverses a saved wizard result.

Validation: new core checks cover the first-run policy (new vs existing users, Later, Skip, Completed), completion-record parsing limits, draft application that preserves unrelated settings, review lines and undo. A new setup-wizard UI self-check exercises navigation, live preview, revert on Later, review and save in an isolated test session, and renders each step. Core, installer, bootstrap, drive, monitoring, sidebar, theme and presentation suites passed. This is a test build: a real first run on clean Windows accounts (portable and installed, standard and administrator sessions), keyboard-only and screen-reader use, and High Contrast/DPI behavior of the wizard still need supervised validation.

Includes RMPCS-Setup-0.13.11-x64.exe, standalone MSI, portable ZIP, source bundle, icons, runtime links and SHA256SUMS.txt. Quit RMPCS before upgrading.

Unsigned development prerelease.
