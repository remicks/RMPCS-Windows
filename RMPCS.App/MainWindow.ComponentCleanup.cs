using System.Globalization;
using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.2 Windows component cleanup on Clean up & repair. Manual only: fixed Windows commands, a restart
// and servicing check first, an exact confirmation, and the shared maintenance lease.
public partial class MainWindow
{
    private ComponentChoice ComponentSelection() => new(ComponentStoreChoice.IsChecked == true, DeliveryCacheChoice.IsChecked == true, UpdateDownloadsChoice.IsChecked == true);

    private static TempCleaner UpdateDownloadCleaner() =>
        new([Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download")], ComponentCleanup.DownloadAgeDays);

    private static readonly string[] PowerShellArguments = ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command"];

    private async Task<long?> DeliveryCacheBytes()
    {
        try
        {
            var result = await ReadOnlyProcess.PowerShell(ComponentCleanup.DeliveryCacheSizeScript, windowLifetime.Token);
            return result.ExitCode == 0 && long.TryParse(result.Output.Trim().Split('\n').LastOrDefault()?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) ? bytes : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
    }

    private async void ComponentAnalyze_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        SetBusy(true); ShowSidebarResults(); stopRequested = false;
        ComponentStatus.Text = "Checking reclaimable space. DISM's analysis can take a few minutes; nothing is changed.";
        try
        {
            var (exit, output) = await WindowsOperations.RunFixedAsync("DISM.exe", ComponentCleanup.AnalyzeArguments, "Component store analysis", Log);
            long? delivery = await DeliveryCacheBytes();
            CleanupPreview? downloads = null;
            try { downloads = await Task.Run(() => UpdateDownloadCleaner().Scan(DateTime.UtcNow)); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { Log("Update downloads could not be checked: " + ex.Message); }
            ComponentStatus.Text = (exit == 0 ? "" : $"DISM's analysis ended with code {exit}; see the activity log. ") + ComponentCleanup.Describe(exit == 0 ? ComponentCleanup.Parse(output) : new(null, null, null, null), delivery, downloads) + "\nNothing was changed.";
            Status.Text = "Component check complete. No settings changed.";
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { ComponentStatus.Text = "The check could not finish: " + ex.Message; }
        finally { SetBusy(false); }
    }

    private async void ComponentClean_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        var choice = ComponentSelection();
        if (choice.IsEmpty) { ComponentStatus.Text = "Select at least one item to clean."; return; }
        RestartStatus restart;
        try { restart = await Task.Run(() => SystemHistoryReader.ReadRestart(false)); }
        catch (Exception ex) { ComponentStatus.Text = "Restart status could not be checked, so nothing was run: " + ex.Message; return; }
        if (ComponentCleanup.Blocked(restart) is string reason) { ComponentStatus.Text = reason; return; }
        if (!Confirm(ComponentCleanup.Confirmation(choice))) return;
        using var lease = RunLease.Acquire();
        if (lease is null) { ComponentStatus.Text = "Another RMPCS maintenance operation is active. Try again when it finishes."; return; }
        SetBusy(true); ShowSidebarResults(); stopRequested = false;
        var results = new List<string>();
        // The user may spend time reviewing the confirmation, and Windows can
        // schedule servicing while earlier steps run. Recheck before each mutation.
        static void RequireClear()
        {
            if (SystemHistoryReader.RepairBlocked() is string blocked) throw new InvalidOperationException(blocked);
        }
        try
        {
            RequireClear();
            if (choice.ComponentStore && !stopRequested)
            {
                ComponentStatus.Text = "Cleaning up the component store. This can take 10 minutes or more.";
                var (exit, _) = await WindowsOperations.RunFixedAsync("DISM.exe", ComponentCleanup.CleanupArguments, "Component store cleanup", Log);
                results.Add(exit switch { 0 => "Component store: cleaned up.", 3010 => "Component store: cleaned up; Windows asks for a restart.", _ => $"Component store: DISM ended with code {exit} (see the activity log)." });
                if (exit != 0 && (choice.DeliveryCache || choice.UpdateDownloads))
                    throw new InvalidOperationException(exit == 3010
                        ? "DISM requests a restart. Remaining cleanup items did not run."
                        : "DISM did not report success. Remaining cleanup items did not run.");
            }
            if (choice.DeliveryCache && !stopRequested)
            {
                ComponentStatus.Text = "Clearing the Delivery Optimization cache.";
                long? before = await DeliveryCacheBytes();
                RequireClear();
                var (exit, _) = await WindowsOperations.RunFixedAsync("WindowsPowerShell\\v1.0\\powershell.exe", [.. PowerShellArguments, ComponentCleanup.DeliveryCacheDeleteScript], "Delivery Optimization cache", Log);
                long? after = exit == 0 ? await DeliveryCacheBytes() : null;
                results.Add(exit != 0 ? $"Delivery Optimization cache: Windows reported code {exit} (see the activity log)."
                    : "Delivery Optimization cache: cleared" + (before is long b && after is long a ? $" (about {DiskUsage.Size(Math.Max(0, b - a))} freed)." : "."));
            }
            if (choice.UpdateDownloads && !stopRequested)
            {
                ComponentStatus.Text = "Removing old Windows Update downloads.";
                var cleaner = UpdateDownloadCleaner();
                var result = await Task.Run(() =>
                {
                    RequireClear();
                    var preview = cleaner.Scan(DateTime.UtcNow);
                    RequireClear();
                    return cleaner.Clean(preview);
                });
                Log($"Old update downloads: deleted {result.Deleted:N0} files, {result.Bytes:N0} bytes, skipped {result.Skipped:N0}.");
                results.Add($"Old update downloads: removed {result.Deleted:N0} files ({DiskUsage.Size(result.Bytes)})" + (result.Skipped > 0 ? $"; skipped {result.Skipped:N0} locked or protected." : "."));
            }
            if (stopRequested) results.Add("Stopped before the remaining items.");
            ComponentStatus.Text = string.Join('\n', results);
            Status.Text = "Component cleanup finished.";
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { ComponentStatus.Text = string.Join('\n', results.Append("Stopped: " + ex.Message)); }
        finally { stopRequested = false; SetBusy(false); }
    }
}
