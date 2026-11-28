using RMPCS.Core;

internal static class AppStartupChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string exe = @"C:\Program Files\Degenerates Inc\RMPCS\RMPCS.exe";
        check(AppStartupPolicy.Command(exe, false) == $"\"{exe}\" --windows-startup", "startup quotes the executable and opens a visible window by default");
        check(AppStartupPolicy.Command(exe, true) == $"\"{exe}\" --windows-startup --start-in-tray", "tray startup adds only the fixed tray argument");
        foreach (string invalid in new[] { "RMPCS.exe", @"\\server\share\RMPCS.exe", @"C:\Tools\other.exe", "C:\\Bad\" --other\\RMPCS.exe", "C:\\Bad\n\\RMPCS.exe" })
        {
            bool refused = false; try { AppStartupPolicy.Command(invalid, true); } catch (ArgumentException) { refused = true; }
            check(refused, "startup rejects relative, remote, other-program and argument-injection paths");
        }
        check(AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, false, false, false, false), "portable current-user startup requires no administrator rights");
        check(!AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, false, true) && !AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, true, false), "global startup requires administrator rights and the protected installed copy");
        check(AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, true, true), "an installed administrator can apply all-user startup");
        check(!AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, true, false, false, true) && !AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, false, true, false, true), "global and legacy-task migrations require administrator rights");
        check(!DesktopPolicy.StartHidden(["--windows-startup"]) && DesktopPolicy.StartHidden(["--windows-startup", "--start-in-tray"]), "Windows startup honors the explicit visible or tray choice");
        check(!DesktopPolicy.StartHidden(["--start-in-tray"]) && !DesktopPolicy.StartHidden([]) && DesktopPolicy.StartHidden(["--startup"]), "normal launches remain visible and legacy tray startup remains supported");
        check(AppStartupPolicy.TrayClickHides(true, false) && !AppStartupPolicy.TrayClickHides(false, false) && !AppStartupPolicy.TrayClickHides(true, true), "tray clicks hide visible windows and restore hidden or minimized windows");
    }
}
