using RMPCS.Core;

internal static class AppStartupChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string exe = @"C:\Program Files\Degenerates Inc\RMPCS\RMPCS.exe";
        const string launcher = @"C:\Program Files\Degenerates Inc\RMPCS\RMPCS.Startup.exe";
        check(AppStartupPolicy.Command(exe, false) == $"\"{launcher}\" --windows-startup", "startup uses the adjacent UAC launcher and opens a visible window by default");
        check(AppStartupPolicy.Command(exe, true) == $"\"{launcher}\" --windows-startup --start-in-tray", "tray startup adds only the fixed tray argument");
        foreach (string invalid in new[] { "RMPCS.exe", @"\\server\share\RMPCS.exe", @"C:\Tools\other.exe", "C:\\Bad\" --other\\RMPCS.exe", "C:\\Bad\n\\RMPCS.exe" })
        {
            bool refused = false; try { AppStartupPolicy.Command(invalid, true); } catch (ArgumentException) { refused = true; }
            check(refused, "startup rejects relative, remote, other-program and argument-injection paths");
        }
        check(!AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, false, false, false, false) && AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, false, false, true, false), "portable startup changes require an administrator session");
        check(!AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, false, true) && !AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, true, false), "global startup requires administrator rights and the protected installed copy");
        check(AppStartupPolicy.CanApply(AppStartupScope.AllUsers, false, false, true, true), "an installed administrator can apply all-user startup");
        check(!AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, true, false, false, true) && !AppStartupPolicy.CanApply(AppStartupScope.CurrentUser, false, true, false, true), "global and legacy-task migrations require administrator rights");
        check(!DesktopPolicy.StartHidden(["--windows-startup"]) && DesktopPolicy.StartHidden(["--windows-startup", "--start-in-tray"]), "Windows startup honors the explicit visible or tray choice");
        check(DesktopPolicy.StartHidden(["--tray"]) && AppStartupPolicy.IsManualTrayLaunch(["--tray"]) &&
            !AppStartupPolicy.IsWindowsStartup(["--tray"]) && !AppStartupPolicy.IsManualTrayLaunch(["--scheduled-care", "--tray"]),
            "manual tray launch is independent of Windows startup and leaves scheduled care arguments untouched");
        check(DesktopPolicy.StartHidden([], true) && !DesktopPolicy.StartHidden([], false) && !DesktopPolicy.StartHidden([], null),
            "saved tray preference applies to an ordinary launch, while unspecified preserves visible launch");
        check(DesktopPolicy.StartHidden(["--windows-startup"], true) && !DesktopPolicy.StartHidden(["--windows-startup", "--start-in-tray"], false) &&
            !DesktopPolicy.StartHidden(["--scheduled-care"], true) && DesktopPolicy.StartHidden(["--tray"], false),
            "explicit preference overrides old sign-in flags but never hides special launch modes or disables the manual tray shortcut");
        check(!DesktopPolicy.StartHidden(["--start-in-tray"]) && !DesktopPolicy.StartHidden([]) && DesktopPolicy.StartHidden(["--startup"]), "normal launches remain visible and legacy tray startup remains supported");
        check(AppStartupPolicy.TrayClickHides(true, false) && !AppStartupPolicy.TrayClickHides(false, false) && !AppStartupPolicy.TrayClickHides(true, true), "tray clicks hide visible windows and restore hidden or minimized windows");
        check(!InstallLaunchPolicy.CanRun(false) && InstallLaunchPolicy.CanRun(true), "RMPCS cannot run without administrator access");
        var small = new ScreenArea(0, 0, 1024, 720);
        check(SidebarLayout.FitWindow(new(-148, -50, 1172, 770), small, true) == small, "initial oversized centered window fits the 1024 by 720 work area");
        var negative = new ScreenArea(-1920, 30, 0, 1080);
        var expected = new ScreenArea(-1920, 30, -600, 850);
        check(SidebarLayout.FitWindow(new(-2200, -100, -880, 720), negative) == expected, "monitor origins and taskbar work-area offsets clamp in physical pixels");
        var valid = new ScreenArea(-1700, 100, -380, 920);
        check(SidebarLayout.FitWindow(valid, negative) == valid, "valid user window placement is preserved");
        check(SidebarLayout.FitWindow(new(100, 100, 1420, 920), new(0, 0, 800, 560)) == new ScreenArea(0, 0, 800, 560), "small high-DPI work areas remain fully accessible");
    }
}
