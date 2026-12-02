using System.IO;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// Starts third-party uninstallers and WinGet updates. They always run as the signed-in desktop user:
// RMPCS hands them to the Windows shell and never starts them with its own administrator token.
// If the shell hand-off fails, nothing runs (TrayActionRunner.ShellLaunch throws).
internal static class AppActionLauncher
{
    private const string UninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    internal static string System32 => Environment.GetFolderPath(Environment.SpecialFolder.System);

    internal static void Start(LaunchPlan plan)
    {
        if (TrayActionRunner.Elevated) TrayActionRunner.ShellLaunch(plan.File, plan.Arguments, plan.Folder);
        else
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(plan.File, plan.Arguments) { UseShellExecute = true, WorkingDirectory = plan.Folder });
        }
    }
    internal static void OpenInstalledAppsSettings() => Start(new(UninstallCommand.SettingsPage, "", System32));

    // Identity is written by InstalledAppsReader as "{hive}/{view}/{key name}".
    private static RegistryKey? Open(InstalledApp app, out string name)
    {
        name = "";
        string[] parts = app.Identity.Split('/', 3);
        if (parts.Length != 3 || !Enum.TryParse<RegistryHive>(parts[0], out var hive) || !Enum.TryParse<RegistryView>(parts[1], out var view) ||
            hive is not (RegistryHive.CurrentUser or RegistryHive.LocalMachine) || view is not (RegistryView.Registry64 or RegistryView.Registry32) || parts[2].Length == 0 || parts[2].Contains('\\')) return null;
        name = parts[2];
        using var root = RegistryKey.OpenBaseKey(hive, view);
        return root.OpenSubKey(UninstallPath + "\\" + name, false);
    }

    /// <summary>Reads the app's uninstall registration now, not from the earlier inventory.</summary>
    internal static UninstallEntry? ReadEntry(InstalledApp app)
    {
        using var key = Open(app, out string name);
        if (key is null) return null;
        string command = key.GetValue("UninstallString", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
        return new(name, Environment.ExpandEnvironmentVariables(command), key.GetValue("WindowsInstaller") is int msi && msi == 1, key.GetValue("NoRemove") is int keep && keep == 1);
    }
    internal static bool StillRegistered(InstalledApp app)
    {
        try { using var key = Open(app, out _); return key is not null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return true; }
    }
}
