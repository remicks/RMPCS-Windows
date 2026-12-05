using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

// v1.0.1 previous Windows installation check (Clean up & repair) and old installers in Downloads (Disk cleanup).
// See RMPCS.Core/PreviousWindows.cs and RMPCS.Core/OldInstallers.cs.
public partial class MainWindow
{
    private OldInstallerScan? oldInstallerScan;
    internal sealed class OldInstallerRow(OldInstaller entry)
    {
        public bool Selected { get; set; } public OldInstaller Entry { get; } = entry;
        public string Name => Path.GetFileName(Entry.Path); public string App => $"{Entry.App} (by {Entry.How})"; public long Bytes => Entry.Bytes;
        public string Size => DiskUsage.Size(Entry.Bytes); public string Changed => Entry.ChangedUtc.ToLocalTime().ToString("d");
    }

    private async void PreviousWindows_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        string drive = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        PreviousWindowsText.Text = "Measuring previous Windows files. Nothing is changed; large folders can take a minute.";
        await FileWork(async token =>
        {
            var folders = await Task.Run(() => PreviousWindows.Candidates.Select(c => PreviousWindows.Measure(Path.Combine(drive, c.Name), c.Kind, token)).OfType<PreviousWindowsFolder>().ToArray(), token);
            PreviousWindowsText.Text = PreviousWindows.Summary(folders, DateTime.UtcNow);
            Log($"Previous Windows files: {folders.Length} folder(s), {DiskUsage.Size(folders.Sum(f => f.Bytes))}. Nothing was changed.");
        });
        if (PreviousWindowsText.Text.StartsWith("Measuring", StringComparison.Ordinal)) PreviousWindowsText.Text = "The check stopped before it finished. Nothing was changed.";
    }

    private void StorageSettings_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        try { AppActionLauncher.Start(new LaunchPlan(PreviousWindows.SettingsUri, "", AppActionLauncher.System32)); Log("Opened Windows Storage settings. RMPCS removes nothing there; choose Temporary files to review previous Windows files."); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException) { PreviousWindowsText.Text = "Windows Storage settings couldn't be opened: " + ex.Message; }
    }

    private static string? InstallerProduct(string path) =>
        path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? FileVersionInfo.GetVersionInfo(path).ProductName : null; // reads version resources only; nothing runs

    private async void OldInstallerScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        string downloads = PersonalRoots().FirstOrDefault(r => r.Label == "Downloads").Root ?? "";
        if (downloads.Length == 0) { OldInstallerStatus.Text = "The Downloads folder couldn't be found."; return; }
        await FileWork(async token =>
        {
            oldInstallerScan = null; OldInstallerRows.ItemsSource = null; OldInstallerStatus.Text = "Reading installed apps and looking for old installers in Downloads. Nothing is changed.";
            string folder = SafeFileScope.PersonalFolder(downloads);
            var apps = installedApps.Count > 0 ? installedApps : (await InstalledAppsReader.Read(token)).Apps;
            var scan = await Task.Run(() => OldInstallerScan.Scan(folder, apps, InstallerProduct, DateTime.UtcNow, token), token);
            oldInstallerScan = scan; OldInstallerRows.ItemsSource = scan.Entries.Select(x => new OldInstallerRow(x)).ToArray();
            OldInstallerStatus.Text = $"{scan.Installers} installer{(scan.Installers == 1 ? "" : "s")} in Downloads are over {OldInstallerScan.AgeDays} days old; {scan.Entries.Count} match an installed app, using {DiskUsage.Size(scan.Entries.Sum(x => x.Bytes))}. Nothing is selected."
                + (scan.Entries.Count > 0 ? " Matches are by product or file name; check each one, and keep installers you might need offline." : "");
        }, OldInstallerStatus);
    }

    private async void OldInstallerRemove_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (oldInstallerScan is not OldInstallerScan scan) { OldInstallerStatus.Text = "Find old installers first."; return; }
        OldInstallerRows.CommitEdit(); OldInstallerRows.CommitEdit(DataGridEditingUnit.Row, true);
        var rows = OldInstallerRows.Items.OfType<OldInstallerRow>().Where(r => r.Selected).ToArray();
        if (rows.Length == 0) { OldInstallerStatus.Text = "Select the installers you want to remove first."; return; }
        if (!Confirm($"Move {rows.Length} selected installer{(rows.Length == 1 ? "" : "s")} ({DiskUsage.Size(rows.Sum(r => r.Bytes))}) to the Recycle Bin?\n\nEach file is checked again first and skipped if it changed. Installed apps are not affected.", "Move to Recycle Bin")) return;
        await FileWork(async token =>
        {
            using var lease = RunLease.Acquire(); if (lease is null) throw new IOException("Another RMPCS maintenance operation is active.");
            var result = await Task.Run(() => scan.Remove(rows.Select(r => r.Entry.Id).ToArray(), RecycleBinShell.Send, token));
            Log($"Old installers: moved {result.Recycled} to the Recycle Bin, skipped {result.Skipped}.");
            OldInstallerStatus.Text = $"Moved {result.Recycled} installer{(result.Recycled == 1 ? "" : "s")} to the Recycle Bin; skipped {result.Skipped}." + (result.Cancelled ? " Stopped early." : "") + " Empty the Recycle Bin to free the space. Search again before removing more.";
            oldInstallerScan = null; OldInstallerRows.ItemsSource = null;
        }, OldInstallerStatus);
    }
}
