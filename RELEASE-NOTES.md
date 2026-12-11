RMPCS v1.0.8 - Safety fixes and simpler settings

- **Safer own files.** RMPCS runs as administrator, so the files it writes for itself now live in ProgramData\RMPCS\Users\<your account>, a folder only administrators can change. This includes logs, problem reports, check history, app and startup memory and the update note. Before, they were in your own %LocalAppData% folder, where other software running as you could have used a folder link to redirect them. Your existing files are copied across the first time 1.0.8 opens.
- **Normal rights for outside programs.**
  - Project links (GitHub, Discord) open your browser as your normal account, not as administrator.
  - The optional temperature-sensor driver setup starts as your normal account. It asks for administrator rights through its own Windows prompt.
- **Safer Recycle Bin moves.** While RMPCS moves something to the Recycle Bin, its parent folders are locked and checked again, so none of them can be swapped for a link in the meantime.
- **Update and uninstall fixes.**
  - If RMPCS is still open when an update starts, setup now explains why on the progress page and offers Retry. Before, it jumped to the options page with no message.
  - Only the installed RMPCS blocks an update now; portable copies elsewhere don't.
  - Uninstall no longer fails when a Group Policy blocks PowerShell scripts or Task Scheduler can't be read. It's still stopped while maintenance is running.
- **One Save button.**
  - Save settings now applies Windows startup too, so Apply Windows startup is gone.
  - The overlay page's button is now Save overlay settings.
  - Sign-in startup is changed only in Settings; the Schedules page shows whether it's on, with a Change in Settings link.
- **Simpler schedules.**
  - The switch turns automatic maintenance on and off.
  - Pick the hour and minute from lists instead of typing them, and Day only shows for weekly schedules.
  - One confirmation covers the schedule and any waiting rules. While the schedule is on, Save schedule keeps your changes.
- **Clearer queue dialog.** The "next app" confirmation said "Choose No", but the dialog has no No button. It now says Cancel, and the button says Start next app.
