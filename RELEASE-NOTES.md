RMPCS v0.15.2 - Component cleanup, broken shortcuts and empty folders

- **Clean up & repair > Windows component cleanup**: **Check reclaimable space** is read-only. It shows whether Windows recommends a component store cleanup, the Delivery Optimization cache size and how much old update download data there is. **Clean selected components** runs only what you tick:
  - Component store cleanup with DISM /StartComponentCleanup. It never uses /ResetBase, so installed updates can still be uninstalled.
  - Clearing the Delivery Optimization cache with Windows' own command.
  - Removing Windows Update downloads older than 10 days (locked and newer files are skipped).
- Component cleanup won't start while Windows is waiting for a restart or busy installing updates, and it never runs from presets, schedules or the tray.
- **Disk cleanup > Broken shortcuts** finds Start menu and desktop shortcuts whose program is gone from a connected drive. Shortcuts to network locations, unplugged drives, Store apps and Windows Installer items are left alone.
- **Disk cleanup > Empty folders** finds folders that hold nothing and haven't changed for 7 days in Desktop, Downloads, Pictures, Music and Videos. Documents is only scanned if you choose it, because apps and games keep empty folders there on purpose.
- Nothing is selected for you. Each item you pick is checked again right before removal and goes to the Recycle Bin, so you can restore it.
- New Help articles: **Windows component cleanup** and **Find broken shortcuts and empty folders**.