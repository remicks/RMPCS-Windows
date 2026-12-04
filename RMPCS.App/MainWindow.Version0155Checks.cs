using System.IO;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.5 sign-in impact, removed-app leftover choices and large files. Fixture rows
    // only: no event log, app list, memory file or personal folder is read, and nothing is recycled.
    internal int VerifyVersion0155Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Startup"); SignInImpact.IsExpanded = true; UpdateLayout();
        Check(SignInButton.IsVisible && SignInRows.IsReadOnly && SignInRows.Items.Count == 0, "Start times appear on Startup apps, read-only and not yet read");
        string signText = SignInStatus.Text; SignInImpact_Click(this, new());
        Check(SignInStatus.Text == signText && SignInRows.Items.Count == 0, "Isolated UI mode never reads the start timing log");
        SignInRows.ItemsSource = BootPerformance.Group([new(DateTime.UtcNow, "App", "Fixture.exe", "Fixture", 3000, 2000)], ["Fixture.exe"]); UpdateLayout();
        Check(SignInRows.Items.OfType<SlowSummary>().Single() is { Note: "In your startup list", Delay: "2.0 s" }, "Flagged startup apps are pointed out");
        SignInRows.ItemsSource = null; SignInImpact.IsExpanded = false;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Apps"); UpdateLayout();
        RevealToolTab(LeftoverChoices);UpdateLayout();
        Check(LeftoverChoices.IsVisible && !LeftoverChoices.IsEnabled && leftoverChoices.Count == 0, "The leftover app picker starts empty");
        RememberInstalledApps([new("Fixture", "1", "Fixture Co", "Machine", "Registry", "", null, "fixture")], true);
        Check(leftoverChoices.Count == 0, "Isolated UI mode never reads or writes the installed-app memory");
        var removed = new InstalledApp("Fixture Removed", "", "Fixture Co", "Machine", "Registry", @"C:\Program Files\Fixture Removed", null, "fixture-removed");
        leftoverChoices.Add(new(removed, "Fixture Removed (removed outside RMPCS)")); ShowLeftoverChoices(); UpdateLayout();
        Check(LeftoverChoices.IsEnabled && LeftoverScanButton.IsEnabled && leftoverApp == removed, "Choosing a removed app enables the leftover review for it");
        string leftoverText = LeftoverStatus.Text; LeftoverScan_Click(this, new());
        Check(!busy && leftoverScan is null && LeftoverStatus.Text == leftoverText, "Isolated UI mode never scans leftovers");
        leftoverChoices.Clear(); ShowLeftoverChoices(); leftoverApp = null;
        Check(!LeftoverChoices.IsEnabled && !LeftoverScanButton.IsEnabled, "No choices disables the leftover review");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "FileCleanup"); UpdateLayout();
        RevealToolTab(LargeScanButton);UpdateLayout();
        Check(LargeScanButton.IsVisible && LargeRemoveButton.IsVisible && LargeFileSize.SelectedIndex == 1 && LargeFileMinimum == 500L << 20, "Large files appear on Disk cleanup, starting at 500 MB");
        Check(LargeFileRoots().Any(r => r.Label == "Documents") && LargeFileRoots().Length >= 5, "Large files cover Documents and the other personal folders");
        string largeText = LargeFileStatus.Text; LargeScan_Click(this, new()); LargeRemove_Click(this, new());
        Check(!busy && fileWorkCancel is null && largeFileScan is null && LargeFileStatus.Text == largeText, "Isolated UI mode never searches or recycles");
        LargeFileRows.ItemsSource = new[] { new LargeFileRow(new("f", @"C:\Fixture\Videos\movie.mkv", "Videos", 3L << 30, DateTime.UtcNow)) }; UpdateLayout();
        Check(LargeFileRows.Items.OfType<LargeFileRow>().Single() is { Selected: false, Name: "movie.mkv" } row && row.Size.Contains("GiB"), "Large file rows show name and size, unselected");
        ClearFinderScans(); Check(LargeFileRows.Items.Count == 0, "Clearing finder results empties the large file list");

        MainTabs.SelectedIndex = tab;
        return checks;
    }
}
