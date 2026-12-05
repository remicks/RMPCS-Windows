using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.2 Disk cleanup finders: broken shortcuts and empty folders. Scans only list; nothing is selected for the
// user, and each selected item is re-checked before it is moved to the Recycle Bin.
public partial class MainWindow
{
    private ShortcutScan? shortcutScan;
    private EmptyFolderScan? emptyFolderScan;
    internal sealed class ShortcutRow(BrokenShortcut entry) { public bool Selected { get; set; } public BrokenShortcut Entry { get; } = entry; public string Name => Path.GetFileNameWithoutExtension(Entry.Path); public string File => Entry.Path; public string Location => Entry.Location; public string Target => Entry.Target; }
    internal sealed class EmptyFolderRow(EmptyFolder entry) { public bool Selected { get; set; } public EmptyFolder Entry { get; } = entry; public string Folder => Entry.Path; public string Location => Entry.Location; public int Subfolders => Entry.Subfolders; public string Changed => Entry.ChangedUtc.ToLocalTime().ToString("d"); }

    internal static (string Root, string Label)[] ShortcutRoots() => new[]
    {
        (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Start menu (you)"),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Start menu (all users)"),
        (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Desktop (you)"),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Desktop (all users)")
    }.Where(r => r.Item1.Length > 0).ToArray();

    // Documents is deliberately not part of the standard scan (apps and games keep expected empty folders there).
    internal static (string Root, string Label)[] PersonalRoots() => new[]
    {
        (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Desktop"), (KnownFolder(new("374DE290-123F-4565-9164-39C4925E467B")), "Downloads"),
        (Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Pictures"), (Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Music"),
        (Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Videos")
    }.Where(r => r.Item1.Length > 0).ToArray();

    private static string KnownFolder(Guid id)
    {
        if (SHGetKnownFolderPath(id, 0, 0, out nint path) != 0) { Marshal.FreeCoTaskMem(path); return ""; }
        try { return Marshal.PtrToStringUni(path) ?? ""; } finally { Marshal.FreeCoTaskMem(path); }
    }
    [DllImport("shell32.dll", ExactSpelling = true)] private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);

    private void ClearFinderScans() { largeFileScan = null; LargeFileRows.ItemsSource = null; oldInstallerScan = null; OldInstallerRows.ItemsSource = null; shortcutScan = null; ShortcutRows.ItemsSource = null; emptyFolderScan = null; EmptyFolderRows.ItemsSource = null; }

    private async void ShortcutScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        await FileWork(async token =>
        {
            shortcutScan = null; ShortcutRows.ItemsSource = null; ShortcutStatus.Text = "Checking Start menu and desktop shortcuts. Nothing is changed.";
            var scan = await Task.Run(() => ShortcutScan.Scan(ShortcutRoots(), token));
            shortcutScan = scan; ShortcutRows.ItemsSource = scan.Entries.Select(e => new ShortcutRow(e)).ToArray();
            ShortcutStatus.Text = ShortcutSummary(scan);
        }, ShortcutStatus);
    }

    internal static string ShortcutSummary(ShortcutScan scan) =>
        $"{scan.Checked:N0} shortcuts checked; {scan.Entries.Count} broken. Nothing is selected." + (scan.Limited ? $" Only the first {BrokenShortcuts.MaximumFiles:N0} shortcuts were checked." : "")
        + (scan.SkippedReasons.Count > 0 ? " Left alone: " + string.Join("; ", scan.SkippedReasons.OrderByDescending(r => r.Value).Select(r => $"{r.Value} × {r.Key.ToLowerInvariant()}")) + "." : "")
        + (scan.Entries.Count > 0 ? " If an app moved to another drive, reinstalling or repairing it may restore its shortcut." : "");

    private async void ShortcutRemove_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (shortcutScan is not ShortcutScan scan) { ShortcutStatus.Text = "Find broken shortcuts first."; return; }
        ShortcutRows.CommitEdit(); ShortcutRows.CommitEdit(DataGridEditingUnit.Row, true);
        var rows = ShortcutRows.Items.OfType<ShortcutRow>().Where(r => r.Selected).ToArray();
        if (rows.Length == 0) { ShortcutStatus.Text = "Select the broken shortcuts you want to remove first."; return; }
        if (!Confirm($"Move {rows.Length} selected shortcut{(rows.Length == 1 ? "" : "s")} to the Recycle Bin?\n\nEach one is checked again first and skipped if it changed or its target has come back. Only the shortcut is removed; no app files are touched. You can restore them from the Recycle Bin.\n\n" + string.Join('\n', rows.Take(20).Select(r => $"{r.File}\n    missing: {r.Target}")) + (rows.Length > 20 ? $"\n…and {rows.Length - 20} more" : ""), "Move to Recycle Bin")) return;
        await FileWork(async token =>
        {
            using var lease = RunLease.Acquire(); if (lease is null) throw new IOException("Another RMPCS maintenance operation is active.");
            var result = await Task.Run(() => scan.Remove(rows.Select(r => r.Entry.Id).ToArray(), RecycleBinShell.Send, token));
            Log($"Broken shortcuts: moved {result.Recycled} to the Recycle Bin, skipped {result.Skipped}.");
            ShortcutStatus.Text = $"Moved {result.Recycled} shortcut{(result.Recycled == 1 ? "" : "s")} to the Recycle Bin; skipped {result.Skipped}." + (result.Cancelled ? " Stopped early." : "") + " Scan again before removing more.";
            shortcutScan = null; ShortcutRows.ItemsSource = null;
        }, ShortcutStatus);
    }

    private async void EmptyScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        await ScanEmptyFolders(PersonalRoots(), "Desktop, Downloads, Pictures, Music and Videos");
    }

    private async void EmptyFolderChoose_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        var dialog = new OpenFolderDialog { Title = "Choose a personal folder to scan for empty folders" }; if (dialog.ShowDialog(this) != true) return;
        string folder;
        try { folder = SafeFileScope.PersonalFolder(dialog.FolderName); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { EmptyFolderStatus.Text = ex.Message; return; }
        await ScanEmptyFolders([(folder, Path.GetFileName(folder) is { Length: > 0 } name ? name : folder)], folder);
    }

    private async Task ScanEmptyFolders((string Root, string Label)[] roots, string description)
    {
        await FileWork(async token =>
        {
            emptyFolderScan = null; EmptyFolderRows.ItemsSource = null; EmptyFolderStatus.Text = "Looking for empty folders in " + description + ". Nothing is changed.";
            var personal = roots.Where(r => { try { SafeFileScope.PersonalFolder(r.Root); return true; } catch (Exception ex) when (SafeFileScope.FileError(ex)) { return false; } }).ToArray();
            var scan = await Task.Run(() => EmptyFolderScan.Scan(personal, DateTime.UtcNow, token));
            emptyFolderScan = scan; EmptyFolderRows.ItemsSource = scan.Entries.Select(e => new EmptyFolderRow(e)).ToArray();
            EmptyFolderStatus.Text = $"{scan.Folders:N0} folders checked; {scan.Entries.Count} empty folder{(scan.Entries.Count == 1 ? "" : "s")} unchanged for {EmptyFolderScan.DefaultAgeDays} days. Nothing is selected."
                + (scan.Skipped > 0 ? $" {scan.Skipped} could not be read." : "") + (scan.Limited ? " The scan stopped at its limit; results are partial." : "")
                + (scan.Entries.Count > 0 ? " Apps sometimes expect their folders to exist; remove only folders you recognize." : "");
        }, EmptyFolderStatus);
    }

    private async void EmptyRemove_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (emptyFolderScan is not EmptyFolderScan scan) { EmptyFolderStatus.Text = "Scan for empty folders first."; return; }
        EmptyFolderRows.CommitEdit(); EmptyFolderRows.CommitEdit(DataGridEditingUnit.Row, true);
        var rows = EmptyFolderRows.Items.OfType<EmptyFolderRow>().Where(r => r.Selected).ToArray();
        if (rows.Length == 0) { EmptyFolderStatus.Text = "Select the empty folders you want to remove first."; return; }
        if (!Confirm($"Move {rows.Length} selected empty folder{(rows.Length == 1 ? "" : "s")} to the Recycle Bin?\n\nEach folder is checked again first and skipped if anything was added, it changed, or it became a link. Apps sometimes expect their folders to exist; you can restore folders from the Recycle Bin.\n\n" + string.Join('\n', rows.Take(20).Select(r => r.Folder)) + (rows.Length > 20 ? $"\n…and {rows.Length - 20} more" : ""), "Move to Recycle Bin")) return;
        await FileWork(async token =>
        {
            using var lease = RunLease.Acquire(); if (lease is null) throw new IOException("Another RMPCS maintenance operation is active.");
            var result = await Task.Run(() => scan.Remove(rows.Select(r => r.Entry.Id).ToArray(), RecycleBinShell.Send, token));
            Log($"Empty folders: moved {result.Recycled} to the Recycle Bin, skipped {result.Skipped}.");
            EmptyFolderStatus.Text = $"Moved {result.Recycled} folder{(result.Recycled == 1 ? "" : "s")} to the Recycle Bin; skipped {result.Skipped}." + (result.Cancelled ? " Stopped early." : "") + " Scan again before removing more.";
            emptyFolderScan = null; EmptyFolderRows.ItemsSource = null;
        }, EmptyFolderStatus);
    }
}
