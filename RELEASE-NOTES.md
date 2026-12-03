RMPCS v0.15.3 - Delayed startup, driver backup and leftover review

- **Startup apps > Current user** can now delay an app until 30 seconds, 1 minute or 2 minutes after you sign in, so Windows settles first. Select the entry, pick a delay and choose **Apply delay**.
  - RMPCS keeps the original startup entry in its protected backup and creates a Task Scheduler task that starts the same program, as you, with normal (not administrator) rights.
  - Choose **No delay** to delete the task and put the original entry back.
  - Only your own entries that start a program directly can be delayed. Entries that start through cmd, PowerShell or similar tools are refused.
- **Recovery > Driver backup**:
  - **List installed drivers** shows the third-party drivers in the Windows driver store, with provider, version and date. Older copies that Windows keeps for rollback are labelled and left alone.
  - **Back up drivers to a folder** copies them all into a new folder you choose, using Windows' own PnP Utility. Handy before reinstalling Windows or trying a new graphics driver. Reinstall from it in Device Manager.
  - RMPCS never installs, removes or changes a driver.
- **Installed apps > Leftovers after uninstall**: when an uninstaller you started from RMPCS finishes, **Look for leftovers** checks Program Files, ProgramData and AppData for folders named exactly after the app, plus its old install folder.
  - Folders that belong to, or are named after, another installed app are never listed.
  - Nothing is selected for you. Chosen folders are checked again and moved to the Recycle Bin. Check them first: saves or settings you want may be inside.
  - Matching registry keys are listed for review only. RMPCS doesn't delete them.
- New Help articles: **Delay startup apps after sign-in**, **Back up drivers** and **Review leftovers after uninstalling an app**.