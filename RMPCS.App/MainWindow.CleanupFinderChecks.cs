using System.IO;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.2 component cleanup, broken shortcuts and empty folders. Fixture rows only:
    // nothing is scanned, run, recycled or deleted.
    internal int VerifyCleanupFindersUi()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex; var plan = SelectedPlan(); bool advanced = AdvancedOptions.IsExpanded;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Maintenance"); UpdateLayout();
        RevealToolTab(ComponentAnalyzeButton);UpdateLayout();
        Check(ComponentCleanupPanel.IsVisible && ComponentAnalyzeButton.IsVisible && ComponentCleanButton.IsVisible, "Component cleanup appears on Clean up & repair");
        Check(ComponentStoreChoice.IsChecked != true && DeliveryCacheChoice.IsChecked != true && UpdateDownloadsChoice.IsChecked != true, "No component cleanup item starts selected");
        SelectBatch_Click(this, new()); SelectCare_Click(this, new());
        Check(ComponentSelection().IsEmpty, "Presets never select component cleanup");
        ApplyPlan(plan); AdvancedOptions.IsExpanded = advanced;
        string componentText = ComponentStatus.Text;
        ComponentStoreChoice.IsChecked = DeliveryCacheChoice.IsChecked = UpdateDownloadsChoice.IsChecked = true;
        ComponentAnalyze_Click(this, new()); ComponentClean_Click(this, new());
        Check(!busy && ComponentStatus.Text == componentText, "Isolated UI mode never runs DISM, PowerShell or update-download cleanup");
        ComponentStoreChoice.IsChecked = DeliveryCacheChoice.IsChecked = UpdateDownloadsChoice.IsChecked = false;
        SetBusy(true); Check(!ComponentCleanupPanel.IsEnabled, "Component cleanup is disabled while another operation runs"); SetBusy(false);
        Check(ComponentCleanupPanel.IsEnabled, "Component cleanup recovers when idle");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "FileCleanup"); UpdateLayout();
        RevealToolTab(ShortcutScanButton);UpdateLayout();Check(ShortcutScanButton.IsVisible && ShortcutRemoveButton.IsVisible,"Shortcut actions are reachable");
        RevealToolTab(EmptyScanButton);UpdateLayout();Check(EmptyScanButton.IsVisible && EmptyRemoveButton.IsVisible,"Empty-folder actions are reachable");
        Check(shortcutScan is null && emptyFolderScan is null && ShortcutRows.Items.Count == 0 && EmptyFolderRows.Items.Count == 0, "Both finders start without a scan");
        string shortcutText = ShortcutStatus.Text, folderText = EmptyFolderStatus.Text;
        ShortcutScan_Click(this, new()); ShortcutRemove_Click(this, new()); EmptyScan_Click(this, new());
        Check(!busy && fileWorkCancel is null && shortcutScan is null && emptyFolderScan is null && ShortcutStatus.Text == shortcutText && EmptyFolderStatus.Text == folderText, "Isolated UI mode never scans or recycles");
        EmptyRemove_Click(this, new());
        Check(!busy && fileWorkCancel is null && emptyFolderScan is null && EmptyFolderRows.Items.Count == 0 && EmptyFolderStatus.Text == "Review only. Automatic empty-folder removal is paused until exact native directory identity can be verified; no folders were moved." && Equals(EmptyRemoveButton.Content, "Removal safety"), "Empty-folder removal changes only the read-only safety notice");
        ShortcutRows.ItemsSource = new[] { new ShortcutRow(new("fixture", @"C:\Fixture\Start Menu\Old app.lnk", "Start menu (you)", @"D:\Removed\app.exe", 900, DateTime.UtcNow)) };
        EmptyFolderRows.ItemsSource = new[] { new EmptyFolderRow(new("fixture", @"C:\Fixture\Downloads\Empty", "Downloads", 2, DateTime.UtcNow.AddDays(-30))) };
        UpdateLayout();
        Check(ShortcutRows.Items.OfType<ShortcutRow>().Single() is { Selected: false, Name: "Old app", Target: @"D:\Removed\app.exe" }, "Broken shortcut rows show name and missing target, unselected");
        Check(EmptyFolderRows.Items.OfType<EmptyFolderRow>().Single() is { Selected: false, Subfolders: 2 }, "Empty folder rows show the folder and subfolder count, unselected");
        var emptyRow = EmptyFolderRows.Items.OfType<EmptyFolderRow>().Single(); emptyRow.Selected = true; var priorRows = EmptyFolderRows.ItemsSource; EmptyRemove_Click(this, new());
        Check(!busy && fileWorkCancel is null && emptyFolderScan is null && ReferenceEquals(EmptyFolderRows.ItemsSource, priorRows) && emptyRow.Selected && EmptyFolderStatus.Text.StartsWith("Review only.", StringComparison.Ordinal), "Selected empty folder row remains intact; removal safety never starts file work");
        Check(PersonalRoots().All(r => !r.Label.Equals("Documents", StringComparison.Ordinal)) && PersonalRoots().Length >= 4 && ShortcutRoots().Length == 4, "The standard empty-folder scan leaves Documents out; shortcuts cover Start menus and desktops");
        ClearFinderScans();
        Check(ShortcutRows.Items.Count == 0 && EmptyFolderRows.Items.Count == 0, "Clearing finder results empties both lists");
        MainTabs.SelectedIndex = tab;
        return checks;
    }
}
