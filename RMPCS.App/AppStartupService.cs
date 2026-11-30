using System.IO;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

internal sealed record AppStartupState(bool UserEnabled, bool GlobalEnabled, bool StartInTray, bool LegacyTask, bool LegacyEnabled = false)
{
    public bool Enabled => UserEnabled || GlobalEnabled || LegacyEnabled;
    public AppStartupScope Scope => GlobalEnabled ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
}

internal static class AppStartupService
{
    private static RegistryKey Root(bool global) => RegistryKey.OpenBaseKey(global ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
    private static string? ReadValue(bool global)
    {
        using var root = Root(global);
        using var key = root.OpenSubKey(AppStartupPolicy.RunKey);
        object? value = key?.GetValue(AppStartupPolicy.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is not null && (value is not string || key!.GetValueKind(AppStartupPolicy.ValueName) != RegistryValueKind.String)) throw new InvalidDataException("The RMPCS startup entry has an unsupported value type. Review it in Windows before changing it.");
        return value as string;
    }
    private static void WriteValue(bool global, string? value)
    {
        using var root = Root(global);
        if (value is null)
        {
            using var existing = root.OpenSubKey(AppStartupPolicy.RunKey, true);
            existing?.DeleteValue(AppStartupPolicy.ValueName, false);
        }
        else
        {
            using var key = root.CreateSubKey(AppStartupPolicy.RunKey, true);
            key.SetValue(AppStartupPolicy.ValueName, value, RegistryValueKind.String);
        }
    }
    public static AppStartupState Read()
    {
        string? user = ReadValue(false), global = ReadValue(true);
        var task = TaskSchedulerService.Read(true);
        bool legacy = task.Xml is not null, legacyEnabled = task.Status.StartsWith("Enabled", StringComparison.Ordinal);
        return new(user is not null, global is not null, (global ?? user)?.EndsWith(" --start-in-tray", StringComparison.Ordinal) == true || global is null && user is null && legacyEnabled, legacy, legacyEnabled);
    }
    public static void Apply(bool enabled, AppStartupScope scope, bool startInTray, bool administrator)
    {
        var state = Read();
        // Disabling a global entry is permitted from a portable copy, but enabling it requires a protected installation.
        var requestedScope = enabled ? scope : AppStartupScope.CurrentUser;
        if (!AppStartupPolicy.CanApply(requestedScope, state.GlobalEnabled, state.LegacyTask, administrator, TaskSchedulerService.IsInstalled))
            throw new InvalidOperationException("Run RMPCS as administrator to change all-user or legacy startup. Enabling all-user startup requires the installed edition.");
        string? user = ReadValue(false), global = ReadValue(true);
        string? command = enabled ? AppStartupPolicy.Command(Environment.ProcessPath ?? "", startInTray) : null;
        if (enabled && !File.Exists(Path.Combine(AppContext.BaseDirectory, "RMPCS.Startup.exe")))
            throw new FileNotFoundException("The Windows startup launcher is missing. Repair the installation or extract the complete portable package.");
        if (enabled && scope == AppStartupScope.AllUsers && !TaskSchedulerService.IsInstalled) throw new InvalidOperationException("All-user startup requires the protected installed copy.");
        bool touchesGlobal = state.GlobalEnabled || enabled && scope == AppStartupScope.AllUsers;
        try
        {
            if (touchesGlobal) WriteValue(true, enabled && scope == AppStartupScope.AllUsers ? command : null);
            WriteValue(false, enabled && scope == AppStartupScope.CurrentUser ? command : null);
            if (state.LegacyTask) TaskSchedulerService.Remove(true);
        }
        catch (Exception failure)
        {
            try { if (touchesGlobal) WriteValue(true, global); WriteValue(false, user); }
            catch (Exception rollback) { throw new AggregateException("Startup could not be applied or fully restored. Review the startup status before retrying.", failure, rollback); }
            throw;
        }
    }
    public static void MigrateOwnedCommands()
    {
        string executable = Environment.ProcessPath ?? "";
        if (!Path.GetFileName(executable).Equals("RMPCS.exe", StringComparison.OrdinalIgnoreCase)) return;
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "RMPCS.Startup.exe"))) return;
        // Preserve the user's existing opt-in and tray choice. Never replace unrelated values.
        foreach (bool global in new[] { false, true })
        {
            string? current = ReadValue(global);
            foreach (bool hidden in new[] { false, true })
                if (current == $"\"{executable}\" --windows-startup" + (hidden ? " --start-in-tray" : ""))
                    WriteValue(global, AppStartupPolicy.Command(executable, hidden));
        }
    }
}
