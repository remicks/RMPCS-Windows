using RMPCS.Core;

internal static class Version01410Checks
{
    internal static void Run(Action<bool,string> check)
    {
        var app = new InstalledApp("Example Editor", "1.2", "Example Publisher", "This Windows user", "Desktop", @"C:\Apps\Editor", 1024, "id");
        check(app.Matches("EDITOR") && app.Matches(" publisher ") && app.Matches("C:\\Apps") && app.Matches("") && !app.Matches("missing"), "installed app search is case-insensitive across reported metadata");
        check(app.Size.Contains("reported") && (app with { EstimatedBytes = null }).Size == "Not reported", "inventory distinguishes estimates from missing size information");
        check(StartupExplanation.Executable("\"C:\\Program Files\\App\\app.exe\" --run \"x\"") == @"C:\Program Files\App\app.exe", "quoted absolute startup executable resolves without executing arguments");
        check(StartupExplanation.Executable(@"C:\Tools\app.exe --anything") == @"C:\Tools\app.exe", "explicit unquoted executable without spaces resolves");
        foreach (string command in new[] { "app.exe --run", @"C:\Program Files\App\app.exe", @"\\server\share\app.exe", @"C:\app.exe:payload", "\"C:\\app.exe", @"C:\folder\app.cmd", @"C:\a?.exe", "powershell.exe -Command whoami" })
            check(StartupExplanation.Executable(command) is null, "startup inspection rejects ambiguous or non-local executable: " + command);
        string explanation = StartupExplanation.Describe(new("Sync", "Scheduled task (at sign-in)", @"C:\Tools\sync.exe --start", "On"));
        check(explanation.Contains("trigger") && explanation.Contains("does not prove") && explanation.Contains("does not label unfamiliar"), "startup explanation preserves uncertainty about execution and necessity");
        foreach (string kind in new[] { "chromium", "electron", "firefox" })
            check(AppCacheLayout.Explanation(kind).Contains("offline") && AppCacheLayout.Explanation(kind).Contains("excluded"), "cache explanations describe effects and exclusions: " + kind);
        check(PageCatalog.All.Last().Key == "Apps" && AppPreferences.Pages.SequenceEqual(PageCatalog.All.Select(p => p.Key)) && new AppPreferences { StartPage = "Apps" }.Normalize().StartPage == "Apps", "installed apps page matches desktop/sidebar order and saved preferences");
    }
}
