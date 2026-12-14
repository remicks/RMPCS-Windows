namespace RMPCS.Core;
public sealed record PageOption(string Key,string Label)
{
    public override string ToString() => Label;
}
public static class PageCatalog
{
    public static IReadOnlyList<PageOption> All { get; }=Array.AsReadOnly(new[]{new PageOption("Health","Overview"),new("Maintenance","Clean up & repair"),new("Automation","Schedules"),new("Startup","Startup apps"),new("History","History"),new("Settings","Settings"),new("Help","Help & About"),new("Diagnostics","Troubleshooting"),new("Protection","Recovery"),new("Drives","Drive care"),new("FileCleanup","Disk cleanup"),new("Overlay","System overlay"),new("Apps","Installed apps")});
    // One-line description shown under each page title, so every page explains itself consistently.
    public static string Description(string key) => key switch
    {
        "Health" => "Your PC at a glance: check results, what changed since last time, and next steps.",
        "Maintenance" => "Choose cleanup, repair and Windows component tasks, preview them, then run only what you select.",
        "Automation" => "Start RMPCS when you sign in, schedule automatic maintenance and review recent runs.",
        "Startup" => "Turn startup entries off or back on, or delay them after sign-in, with protected backups.",
        "History" => "Saved run logs, log archives and the current activity text.",
        "Settings" => "Appearance, tray menu, updates, sidebar and other preferences.",
        "Help" => "Offline guidance for every tool, troubleshooting and support links.",
        "Diagnostics" => "Recent crash and error summaries, connection checks and Wi-Fi details.",
        "Protection" => "Create and list restore points, back up drivers and undo RMPCS preference changes.",
        "Drives" => "Drive health, optimization history and Windows' safe optimization for hard drives and SSDs.",
        "FileCleanup" => "Review duplicates, large files, caches, broken shortcuts and empty folders before removing.",
        "Overlay" => "Live CPU, memory, network, drive and temperature readouts on screen, and how they look.",
        "Apps" => "Review apps, run an app's own uninstaller, review its leftovers and start app updates.",
        "Results" => "Output from checks, cleanup and maintenance.",
        _ => ""
    };
}
