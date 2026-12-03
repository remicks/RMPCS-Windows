RMPCS v0.15.6 - Check history, drive trends and crash patterns

- **Check my PC** now shows **Since last check**: what changed compared with your check from about a week earlier.
  - Free space that fell or grew by 5 GB or more on each drive.
  - Blue screens, unexpected shutdowns and app crashes this week compared with the week before.
  - Drive health trends from Windows' own counters: new uncorrected read/write errors or a worsening health status need attention, and wear rising 5 points or more is worth watching. Each alert has a next-step button.
  - RMPCS keeps one small snapshot per day (numbers only, up to 90) in your local app data. Nothing leaves your PC. The first check just saves a snapshot; trends appear from the next day on.
- **Troubleshooting > Show crash details** now lists **Repeated crash patterns**: the same app crashing in the same module, and modules that several different apps crashed in, such as a graphics driver. Each has a plain-language hint about what to try first. Choose **Last 30 days** to see longer patterns.
- A tidier interface: every section heading now uses the same compact style, the disk space breakdown no longer shows an empty box before you choose a folder, crash details size to their content, and the Overview subtitle no longer repeats the check card.
- **Drive care > Check drive health** now shows wear, temperature, error and powered-on counters on PCs where Windows only offers them per drive; before, they could show as not reported.
- Under the hood: unused code removed, cached settings readers and a few small correctness fixes.
- New Help article: **Check history and crash patterns**.
