using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.5 large file finder (Disk cleanup). See RMPCS.Core/LargeFiles.cs.
public partial class MainWindow
{
    private LargeFileScan? largeFileScan;
    internal sealed class LargeFileRow(LargeFile entry)
    {
        public bool Selected { get; set; } public LargeFile Entry { get; } = entry;
        public string Name => Path.GetFileName(Entry.Path); public string File => Entry.Path; public string Location => Entry.Location;
        public string Size => DiskUsage.Size(Entry.Bytes); public string Changed => Entry.ChangedUtc.ToLocalTime().ToString("d"); public long Bytes => Entry.Bytes;
    }

    internal static (string Root, string Label)[] LargeFileRoots() =>
        PersonalRoots().Append((Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Documents")).Where(r => r.Item1.Length > 0).ToArray();

    private long LargeFileMinimum => LargeFileScan.Sizes[Math.Clamp(LargeFileSize.SelectedIndex, 0, LargeFileScan.Sizes.Length - 1)];

    private async void LargeScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        await ScanLargeFiles(LargeFileRoots(), "Desktop, Downloads, Documents, Pictures, Music and Videos");
    }

    private async void LargeChoose_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        var dialog = new OpenFolderDialog { Title = "Choose a personal folder to search for large files" }; if (dialog.ShowDialog(this) != true) return;
        string folder;
        try { folder = SafeFileScope.PersonalFolder(dialog.FolderName); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { LargeFileStatus.Text = ex.Message; return; }
        await ScanLargeFiles([(folder, Path.GetFileName(folder) is { Length: > 0 } name ? name : folder)], folder);
    }

    private async Task ScanLargeFiles((string Root, string Label)[] roots, string description)
    {
        long minimum = LargeFileMinimum;
        await FileWork(async token =>
        {
            largeFileScan = null; LargeFileRows.ItemsSource = null; LargeFileStatus.Text = $"Looking for files over {LargeFileScan.SizeLabel(minimum)} in {description}. Nothing is changed.";
            var personal = roots.Where(r => { try { SafeFileScope.PersonalFolder(r.Root); return true; } catch (Exception ex) when (SafeFileScope.FileError(ex)) { return false; } }).ToArray();
            var scan = await Task.Run(() => LargeFileScan.Scan(personal, minimum, token));
            largeFileScan = scan; LargeFileRows.ItemsSource = scan.Entries.Select(x => new LargeFileRow(x)).ToArray();
            long total = scan.Entries.Sum(x => x.Bytes);
            LargeFileStatus.Text = $"{scan.Files:N0} files checked; {scan.Matched:N0} over {LargeFileScan.SizeLabel(minimum)}, using {DiskUsage.Size(total)}" + (scan.Matched > scan.Entries.Count ? $" (largest {scan.Entries.Count} shown)" : "") + ". Nothing is selected."
                + (scan.Limited ? " The search stopped at its file limit; results are partial." : "") + (scan.Entries.Count > 0 ? " Large files are often videos, disk images, backups or installers. Only remove files you recognize." : "");
        }, LargeFileStatus);
    }

    private async void LargeRemove_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (largeFileScan is not LargeFileScan scan) { LargeFileStatus.Text = "Search for large files first."; return; }
        LargeFileRows.CommitEdit(); LargeFileRows.CommitEdit(DataGridEditingUnit.Row, true);
        var rows = LargeFileRows.Items.OfType<LargeFileRow>().Where(r => r.Selected).ToArray();
        if (rows.Length == 0) { LargeFileStatus.Text = "Select the files you want to remove first."; return; }
        if (!Confirm($"Move {rows.Length} selected file{(rows.Length == 1 ? "" : "s")} ({DiskUsage.Size(rows.Sum(r => r.Bytes))}) to the Recycle Bin?\n\nEach file is checked again first and skipped if it changed. Space is only freed once the Recycle Bin is emptied. If a file is too big for the Recycle Bin, Windows asks before deleting it permanently; choose No to keep it.\n\n" + string.Join('\n', rows.Take(20).Select(r => $"{r.File}  ({r.Size})")) + (rows.Length > 20 ? $"\n…and {rows.Length - 20} more" : ""), "Move to Recycle Bin")) return;
        await FileWork(async token =>
        {
            using var lease = RunLease.Acquire(); if (lease is null) throw new IOException("Another RMPCS maintenance operation is active.");
            var result = await Task.Run(() => scan.Remove(rows.Select(r => r.Entry.Id).ToArray(), RecycleBinShell.Send, token));
            Log($"Large files: moved {result.Recycled} to the Recycle Bin, skipped {result.Skipped}.");
            LargeFileStatus.Text = $"Moved {result.Recycled} file{(result.Recycled == 1 ? "" : "s")} to the Recycle Bin; skipped {result.Skipped}." + (result.Cancelled ? " Stopped early." : "") + " Empty the Recycle Bin to free the space. Search again before removing more.";
            largeFileScan = null; LargeFileRows.ItemsSource = null;
        }, LargeFileStatus);
    }
}
