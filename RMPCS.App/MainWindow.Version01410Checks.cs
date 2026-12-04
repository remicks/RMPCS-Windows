using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    internal int VerifyVersion01410Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Apps"); UpdateLayout();
        Check(AppsPanel.IsVisible && MainTabs.SelectedIndex == 12, "Installed apps is reachable through the shared page catalog");
        AppsSections.SelectedIndex=0;
        installedApps = [new("Fixture app", "1.0", "Fixture publisher", "This user", "Desktop", @"C:\Fixture", 100, "fixture")];
        AppsFilter.Text = "publisher"; FilterApps(); Check(AppsList.Items.Count == 1, "App filter includes publisher metadata");
        AppsList.SelectedIndex = 0; Check(AppsDetails.Text.Contains(@"C:\Fixture") && AppsDetails.Text.Contains("not a signature check"), "App selection reveals full metadata without launch links");
        AppsFilter.Text = "no match"; Check(AppsList.Items.Count == 0, "App filter removes nonmatching rows");
        AppsSections.SelectedIndex=0;
        installedApps = []; AppsFilter.Text = ""; FilterApps();
        AppsRead_Click(this, new()); ThirdPartyUpdates_Click(this, new());
        Check(appInventoryRead is null && thirdPartyRead is null, "Isolated UI actions cannot read apps or start WinGet");
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "FileCleanup"); UpdateLayout();
        ShowUsage(new(@"C:\Fixture", 300, 2, 1, [("Child", 200, 1)], [(".txt", 300, 2)], [(@"C:\Fixture\a.txt", 100)], 100, 3, true), TimeSpan.FromSeconds(1));
        Check(UsageTable.Items.Count == 4 && UsageResults.Text.Contains("PARTIAL") && UsageResults.Text.Contains("3") && UsageUpButton.IsEnabled, "Disk grid exposes folder/type/file rows and incomplete coverage");
        Check(UsageTable.Columns[2].SortMemberPath == "Bytes" && UsageTable.Columns.All(c => c.CanUserSort), "Disk size sorting uses numeric bytes rather than formatted strings");
        UsageTable.SelectedIndex = 0; UsageDrill_Click(this, new()); UsageUp_Click(this, new()); UsageCopy_Click(this, new());
        Check(usageScan is null, "Synthetic disk drill controls cannot scan or modify the clipboard");
        var cache = cacheRows.First(); var preview = new CleanupPreview([@"C:\Fixture\Cache\old-file"], 10, 0, DateTime.UtcNow.AddDays(-7));
        cache.Preview = new(cache.App, [(new TempCleaner([@"C:\Fixture\Cache"]), preview)], 1, 10, 0, false);
        CacheApps.SelectedItem = cache; CacheReview_Click(this, new());
        Check(CacheReviewText.Text.Contains(@"C:\Fixture\Cache\old-file") && CacheReviewText.Text.Contains("offline") && CacheReviewText.Text.Contains("seven days"), "Cache review shows eligible paths, age policy and consequences");
        cache.Preview = null; CacheReview_Click(this, new()); Check(CacheReviewText.Text.Contains("No current preview"), "Consumed cache previews cannot be shown as current");
        Check(cacheRows.Any(r => r.App.Key == "brave") && cacheRows.Any(r => r.App.Key == "vscode-insiders") && cacheRows.All(r => !r.Selected), "New fixed cache targets remain opt-in");
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Startup");
        StartupInventoryList.ItemsSource = new[] { new StartupLocationItem("Fixture", "Registry Run (this user)", @"C:\Fixture\app.exe --start", "On") };
        StartupInventoryList.SelectedIndex = 0; Check(StartupExplanationText.Text.Contains("Recorded command") && StartupExplanationText.Text.Contains("unnecessary"), "Startup selection explains the recorded command and necessity uncertainty");
        StartupSignature_Click(this, new()); Check(!readingStartupSignature, "Isolated UI mode cannot inspect real executable signatures");
        StartupInventoryList.ItemsSource = null; UsageTable.ItemsSource = null; usageResultRoot = null; UsageUpButton.IsEnabled = false;
        MainTabs.SelectedIndex = tab;
        return checks;
    }
}
