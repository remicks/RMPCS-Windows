RMPCS v0.15.5 - Start times, removed-app leftovers and large files

- **Startup apps > How long starting Windows takes**: **Check start times** reads Windows' own most recent start timing records, and tells you if they're more than 30 days old.
  - You see a typical start time, split into the time to reach the desktop and the time sign-in and startup apps take to settle.
  - It lists the apps, drivers, services and devices Windows measured as slowing a start, biggest impact first. Apps in your startup list are marked, so you know which ones you could delay or turn off.
  - Read-only: nothing is changed.
- **Installed apps > Leftovers after uninstall** now works for apps you removed elsewhere too (in Windows Settings or with another uninstaller). When you choose **Read installed apps**, RMPCS notices desktop apps that have disappeared since last time and offers them in the leftover review for 30 days. App upgrades aren't mistaken for removals.
- **Disk cleanup > Large files** lists the biggest files in Desktop, Downloads, Documents, Pictures, Music and Videos, or a folder you choose. Pick 100 MB, 500 MB, 1 GB or 5 GB.
  - Nothing is selected for you. Files you pick are checked again and moved to the Recycle Bin; empty it to free the space.
  - Hidden, system and cloud-only files are skipped.
- New Help article: **Start times, removed apps and large files**.