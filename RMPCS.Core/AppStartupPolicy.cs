namespace RMPCS.Core;

public enum AppStartupScope { CurrentUser, AllUsers }

public static class AppStartupPolicy
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "RustysPCToolkit";
    public static string Command(string executable, bool startInTray)
    {
        if (!Path.IsPathFullyQualified(executable) || executable.StartsWith(@"\\", StringComparison.Ordinal) ||
            executable.Any(c => c == '"' || char.IsControl(c)) || !Path.GetFileName(executable).Equals("RMPCS.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use the local RMPCS.exe application.");
        string launcher = Path.Combine(Path.GetDirectoryName(executable)!, "RMPCS.Startup.exe");
        return $"\"{launcher}\" --windows-startup" + (startInTray ? " --start-in-tray" : "");
    }
    public static bool CanApply(AppStartupScope scope, bool existingGlobal, bool legacyTask, bool administrator, bool installed) =>
        Enum.IsDefined(scope) && administrator &&
        (scope != AppStartupScope.AllUsers || installed);
    public static bool IsWindowsStartup(IEnumerable<string> args) => args.Contains("--windows-startup");
    public static bool StartHidden(IEnumerable<string> args) => args.Contains("--startup") ||
        IsWindowsStartup(args) && args.Contains("--start-in-tray");
    public static bool TrayClickHides(bool visible, bool minimized) => visible && !minimized;
}
