RMPCS v1.0.11 - Safer elevation and a steadier app

- **RMPCS carries its own .NET.** RMPCS now ships its own .NET 10 runtime in its protected install folder, so it no longer needs, checks for or installs the Microsoft .NET Desktop Runtime. Because of this, the setup and the portable ZIP grow to about 65 MB.
- **Harder to hijack while elevated.** RMPCS no longer uses a .NET runtime found through your account's settings, ignores .NET startup hooks, and refuses to keep running as administrator when .NET loader variables are set.
- **Safer setup staging.** Setup puts its installer files in a new folder only administrators can change and checks each file's hash again just before it runs.
- **Problems are recorded.** If RMPCS fails while starting, it saves a problem report instead of closing silently. Serious errors save a report and close RMPCS; smaller ones keep it running and, if an action was left holding the controls, let you release them.
- **Smoother app.** The activity log, startup list, automation status, game capture and temperature reads no longer hold up the window.
- **Sharper setup on high-DPI monitors.** Setup scales properly when it starts on, or moves to, a monitor with a different scale.
- **Smaller fixes.** Leftover checks for apps installed for one user look only in that user's folders; update and PresentMon downloads follow only GitHub's own hosts.
- **Updating** works as before: Install update in RMPCS checks the signed checksum list and updates in one step.
