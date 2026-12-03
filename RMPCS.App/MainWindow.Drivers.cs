using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.3 read-only driver inventory and backup (Recovery). See RMPCS.Core/DriverInventory.cs.
public partial class MainWindow
{
    private IReadOnlyList<DriverPackage>? driverList;
    internal sealed class DriverRow(DriverPackage entry)
    {
        public DriverPackage Entry { get; } = entry;
        public string Provider => Entry.Provider; public string Driver => Entry.OriginalName; public string Published => Entry.PublishedName; public string Category => Entry.ClassName;
        public string Version => Entry.Version; public string Date => Entry.Date?.ToString("d") ?? ""; public string Note => Entry.OlderCopy ? "Older copy" : "";
    }

    // pnputil's listing is read in full without echoing hundreds of lines into the activity log.
    private static async Task<(int ExitCode, string Output)> ReadPnpUtilAsync(IReadOnlyList<string> args, CancellationToken token)
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var start = new ProcessStartInfo(Path.Combine(system, "pnputil.exe")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = system, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("The PnP Utility could not be started.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token); var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return (process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException) { try { process.Kill(); } catch (InvalidOperationException) { } throw; }
    }

    private async void DriverList_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        await FileWork(async token =>
        {
            driverList = null; DriverRows.ItemsSource = null; DriverStatus.Text = "Reading the driver store with Windows' PnP Utility. Nothing is changed.";
            var (exit, output) = await ReadPnpUtilAsync(DriverInventory.ListArguments, token);
            var drivers = exit == 0 ? DriverInventory.Parse(output) : null;
            if (drivers is null) { DriverStatus.Text = $"This version of Windows' PnP Utility could not list drivers in a format RMPCS can read (exit code {exit}). Backup may still work."; return; }
            driverList = drivers; DriverRows.ItemsSource = drivers.Select(d => new DriverRow(d)).ToArray();
            DriverStatus.Text = DriverInventory.Summary(drivers);
            Log($"Driver inventory: {drivers.Count} third-party packages listed.");
        }, DriverStatus);
    }

    private async void DriverBackup_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        var dialog = new OpenFolderDialog { Title = "Choose where to save the driver backup (a new folder is created inside it)" }; if (dialog.ShowDialog(this) != true) return;
        string parent;
        try { parent = SafeFileScope.PersonalFolder(dialog.FolderName); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { DriverStatus.Text = ex.Message; return; }
        string target = Path.Combine(parent, DriverInventory.BackupFolderName(DateTime.Now));
        if (Directory.Exists(target) || File.Exists(target)) { DriverStatus.Text = "A backup folder with this name already exists. Try again in a moment."; return; }
        if (!Confirm(DriverInventory.BackupConfirmation(target, driverList?.Count ?? 0))) return;
        await FileWork(async token =>
        {
            using var lease = RunLease.Acquire(); if (lease is null) throw new IOException("Another RMPCS maintenance operation is active.");
            Directory.CreateDirectory(target); SafeFileScope.NoLinks(target);
            DriverStatus.Text = "Copying driver packages. This can take a minute or two.";
            int lines = 0;
            var (exit, _) = await WindowsOperations.RunFixedAsync("pnputil.exe", DriverInventory.ExportArguments(target), "Driver backup", line => { if (lines++ < 3 || line.Contains("fail", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Driver backup", StringComparison.Ordinal)) Log(line); });
            int folders = Directory.Exists(target) ? Directory.GetDirectories(target).Length : 0;
            Log($"Driver backup: {folders} package folders in {target}.");
            DriverStatus.Text = (exit == 0 ? $"Backed up {folders} driver package{(folders == 1 ? "" : "s")} to {target}." : $"The PnP Utility finished with exit code {exit}; {folders} package folder{(folders == 1 ? " was" : "s were")} saved to {target}. Check the activity log.")
                + " Keep a copy on another drive if you plan to reinstall Windows.";
        }, DriverStatus);
    }
}
