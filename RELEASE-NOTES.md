RMPCS v1.0.5 - App selection and category UI cleanup

- Installed apps now has checkboxes and separate Apps, Leftovers, Updates, Details and Report tabs. Checks survive searching. Uninstall, update checking and update actions stay in a fixed action bar rather than below a long page.
- Check several apps for an uninstall queue, or check several WinGet report rows for an update queue. Every app still needs confirmation of its exact command and opens interactively as the normal Windows user. Finish or close its windows and confirm before moving to the next app. Stopping a queue leaves any current installer running.
- Checked-app update results use exact reported name/version matches; missing matches do not prove an app is current. Review the displayed WinGet IDs, or show the complete report. No guessed matches trigger updates.
- Disk cleanup, Clean up & repair, Drive care, Recovery and Troubleshooting now group tools into tabs with fixed action bars. Schedules keeps its save action visible. Settings and System overlay retain their fixed save bars.
- Shortened crowded labels, kept app search compact, removed an empty folder box, improved the startup delay layout and preserved the selected tool's status in the activity panel. Overview next-step links reveal the correct tool tab without starting it.

Validation includes core and UI regression checks and normal/minimum-size renders across every category. See DEVELOPMENT-CHECKS-1.0.5.md for scope and remaining live validation.
