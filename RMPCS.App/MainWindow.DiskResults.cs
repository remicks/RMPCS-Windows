using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private string? usageResultRoot;
    private sealed record UsageRow(string Kind, string Name, string? Path, long Bytes, long Files, double Share)
    {
        public string Size => DiskUsage.Size(Bytes);
    }
    private void ShowUsage(DiskUsageResult result, TimeSpan elapsed)
    {
        usageResultRoot = result.Root;
        var rows = new List<UsageRow>();
        double Share(long bytes) => result.TotalBytes == 0 ? 0 : bytes * 100d / result.TotalBytes;
        rows.AddRange(result.TopFolders.Select(f => new UsageRow("Folder", f.Name, Path.Combine(result.Root, f.Name), f.Bytes, f.Files, Share(f.Bytes))));
        if (result.LooseBytes > 0) rows.Add(new("Direct files", "Files directly in this folder", null, result.LooseBytes, 0, Share(result.LooseBytes)));
        rows.AddRange(result.TopTypes.Select(t => new UsageRow("File type", t.Type, null, t.Bytes, t.Files, Share(t.Bytes))));
        rows.AddRange(result.LargestFiles.Select(f => new UsageRow("File", f.Path, f.Path, f.Bytes, 1, Share(f.Bytes))));
        UsageTable.ItemsSource = rows;
        UsageResults.Text = $"{result.Root}: {DiskUsage.Size(result.TotalBytes)} in {result.Files:N0} files; {elapsed.TotalSeconds:N1} seconds. " +
            (result.Limited ? "PARTIAL: scan time or entry limit reached. " : "") + $"{result.Skipped:N0} links, placeholders or unreadable entries skipped. " +
            "Folder, type and file rows overlap; do not add their totals. Read only; nothing was moved or deleted.";
        UsageUpButton.IsEnabled = Directory.GetParent(result.Root) is not null;
    }
    private void UsageDrill_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || busy || usageScan is not null) return;
        if (UsageTable.SelectedItem is not UsageRow { Kind: "Folder", Path: string path }) { UsageResults.Text = "Select a Folder row to analyze it."; return; }
        AnalyzeUsagePath(path);
    }
    private void UsageUp_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || busy || usageScan is not null || usageResultRoot is null) return;
        if (Directory.GetParent(usageResultRoot) is DirectoryInfo parent) AnalyzeUsagePath(parent.FullName);
    }
    private void AnalyzeUsagePath(string path)
    {
        try { UsageFolder.Text = DiskUsage.Folder(path); UsageScan_Click(this, new RoutedEventArgs()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { UsageResults.Text = ex.Message; }
    }
    private void UsageCopy_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || UsageTable.SelectedItem is not UsageRow { Path: string path }) return;
        try { Clipboard.SetText(path); } catch (System.Runtime.InteropServices.ExternalException) { UsageResults.Text = "Clipboard is busy; try again."; }
    }
}
