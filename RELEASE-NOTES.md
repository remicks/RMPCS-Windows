RMPCS v0.15.1 - Check my PC summary

- **Overview > Check my PC** now opens with **At a glance**: one line per area, with the most important first (Needs attention, Watch, Info, then OK). Anything that is not OK tells you which RMPCS page to open next.
- It covers a pending Windows restart, the last Windows Update installation (flagged if it failed or nothing has installed for more than 45 days), drive health as Windows reports it, low free space (under 10% or 10 GB), blue screens, unexpected shutdowns and app crashes in the last 7 days, how many apps start with Windows, and app updates from the list you already checked on Installed apps this session.
- The summary is read-only. It doesn't change anything, run repairs, or contact WinGet, Windows Update or the internet. If an area doesn't answer in time it says "timed out" rather than OK.
- The detailed snapshot (CPU, memory, uptime, per-drive space, restart indicators and recorded failures) is still there under Details.
- New Help article: **Check my PC health summary**.