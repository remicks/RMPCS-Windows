using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// #4 installed-files check and repair, #6 restart status, #7 disk space breakdown, #8 crash details.
// All reads run off the UI thread with timeouts; only Repair installation changes anything, and only on request.
public partial class MainWindow
{
    private bool readingCrashes, readingRestart, checkingFiles;
    private CancellationTokenSource? usageScan;

    private int CrashDays() => StabilityPeriod.SelectedIndex switch { 0 => 1, 2 => 30, _ => 7 };
    private async void CrashDetails_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingCrashes) return;
        readingCrashes = true; CrashDetailsButton.IsEnabled = false; CrashDetailsText.Text = "Reading Windows event logs…";
        try { CrashDetailsText.Text = await Task.Run(() => SystemHistoryReader.ReadCrashes(CrashDays())).WaitAsync(TimeSpan.FromSeconds(45), windowLifetime.Token); }
        catch (TimeoutException) { CrashDetailsText.Text = "Windows did not answer within 45 seconds. Try a shorter period."; }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { CrashDetailsText.Text = "Crash details are unavailable: " + ex.Message; }
        finally { readingCrashes = false; CrashDetailsButton.IsEnabled = true; }
    }

    private async void RestartStatus_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingRestart) return;
        readingRestart = true; RestartStatusButton.IsEnabled = false; RestartStatusText.Text = "Checking restart status and Windows Update history…";
        try
        {
            var status = await Task.Run(() => SystemHistoryReader.ReadRestart(true)).WaitAsync(TimeSpan.FromSeconds(45), windowLifetime.Token);
            RestartStatusText.Text = $"Checked {DateTime.Now:g}\n" + RestartReport.Format(status, DateTime.UtcNow);
        }
        catch (TimeoutException) { RestartStatusText.Text = "Windows Update did not answer within 45 seconds. Try again later."; }
        catch (OperationCanceledException) { }
        finally { readingRestart = false; RestartStatusButton.IsEnabled = true; }
    }
    // Warning added before DISM/SFC confirmations and scheduled repair logs. Registry only, so it is instant.
    internal static string? RepairRestartWarning()
    {
        try { return SystemHistoryReader.ReadRestart(false).RepairBlockingRestart ? "Windows is waiting for a restart to finish installing updates or system changes. Restart first, or DISM/SFC may fail or report misleading results." : null; }
        catch { return null; }
    }

    private void UsageFolder_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode || usageScan is not null) return;
        var dialog = new OpenFolderDialog { Title = "Choose a folder or drive on a local disk" };
        if (dialog.ShowDialog(this) != true) return;
        try { UsageFolder.Text = DiskUsage.Folder(dialog.FolderName); UsageTable.ItemsSource = null; usageResultRoot = null; UsageUpButton.IsEnabled = false; UsageResults.Text = "Ready. Choose Analyze disk space."; }
        catch (IOException ex) { UsageFolder.Text = ""; UsageResults.Text = ex.Message; }
    }
    private async void UsageScan_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        if (usageScan is not null) { usageScan.Cancel(); UsageScanButton.IsEnabled = false; return; }
        if (busy || UsageFolder.Text.Length == 0) { UsageResults.Text = "Choose a folder or drive first."; return; }
        string folder = UsageFolder.Text;
        usageScan = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        UsageScanButton.Content = "Stop analysis"; UsageTable.ItemsSource = null; UsageUpButton.IsEnabled = false; UsageResults.Text = "Analyzing…";
        var progress = new Progress<long>(n => UsageResults.Text = $"Analyzing… {n:N0} entries so far.");
        var clock = Stopwatch.StartNew();
        try
        {
            var token = usageScan.Token;
            var result = await Task.Run(() => DiskUsage.Scan(folder, token, progress), token);
            ShowUsage(result, clock.Elapsed);
            Log($"Disk space breakdown: {result.Root} {DiskUsage.Size(result.TotalBytes)} in {result.Files:N0} files{(result.Limited ? " (partial)" : "")}.");
        }
        catch (OperationCanceledException) { if (!windowLifetime.IsCancellationRequested) UsageResults.Text = "Analysis stopped. Nothing was changed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { UsageResults.Text = "Analysis could not run: " + ex.Message; }
        finally { usageScan?.Dispose(); usageScan = null; UsageScanButton.Content = "Analyze disk space"; UsageScanButton.IsEnabled = true; }
    }

    private async void IntegrityCheck_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || checkingFiles) return;
        checkingFiles = true; IntegrityCheckButton.IsEnabled = false; IntegrityStatus.Text = "Checking RMPCS's files…";
        bool installed = TaskSchedulerService.IsInstalled;
        try
        {
            var result = await Task.Run(() => InstallIntegrity.Check(AppContext.BaseDirectory, windowLifetime.Token)).WaitAsync(TimeSpan.FromSeconds(60), windowLifetime.Token);
            IntegrityStatus.Text = InstallIntegrity.Format(result, installed);
            Log("Installed-files check: " + (result.Missing.Count + result.Changed.Count == 0 ? $"all {result.Checked} files match." : $"{result.Missing.Count} missing, {result.Changed.Count} changed."));
        }
        catch (TimeoutException) { IntegrityStatus.Text = "The check took longer than a minute and was stopped."; }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { IntegrityStatus.Text = ex.Message; }
        finally { checkingFiles = false; IntegrityCheckButton.IsEnabled = true; IntegrityRepairButton.IsEnabled = installed && !busy && InstalledProductCode() is not null; }
    }
    private void IntegrityRepair_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || busy) return;
        if (InstalledProductCode() is not string product) { IntegrityStatus.Text = "The installed RMPCS package was not found. Use Windows Settings > Apps > Installed apps to repair or reinstall."; return; }
        if (!Confirm("Close RMPCS and have Windows repair the installation?\n\nWindows reinstalls RMPCS's program files from its own installer cache. Your settings, logs and schedules are kept.", "Close and repair")) return;
        try
        {
            string msiexec = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe");
            using var process = Process.Start(new ProcessStartInfo(msiexec) { ArgumentList = { "/fa", product, "/qb" }, UseShellExecute = false })
                ?? throw new IOException("Windows Installer did not start.");
            Log("Started Windows Installer repair (" + product + "); closing RMPCS.");
            RequestExit();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException) { IntegrityStatus.Text = "Repair could not start: " + ex.Message; }
    }
    // The MSI gets a new product code per build; the upgrade code is fixed, so ask Windows Installer which product owns it.
    private static string? InstalledProductCode()
    {
        var buffer = new StringBuilder(39);
        return MsiEnumRelatedProducts(InstallIntegrity.UpgradeCode, 0, 0, buffer) == 0 ? buffer.ToString() : null;
    }
    [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint MsiEnumRelatedProducts(string upgradeCode, uint reserved, uint index, StringBuilder productCode);
}
