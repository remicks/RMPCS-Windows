using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v1.0.12. Fixture rows only: no log is read, no browser opens, nothing is scanned
    // and no settings or history files are written.
    internal int VerifyVersion1012Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        int originalTab = MainTabs.SelectedIndex;

        // Report on GitHub
        var historyItems = HistoryFiles.ItemsSource;
        HistoryFiles.ItemsSource = new[] { new FileInfo(Path.Combine(Path.GetTempPath(), "RMPCS-20261213-101010.txt")) }; HistoryFiles.SelectedIndex = 0;
        ReportProblem_Click(this, new RoutedEventArgs());
        Check(Status.Text.Contains("RMPCS-problem-"), "Report on GitHub explains it needs a problem report when a run log is selected");
        HistoryFiles.ItemsSource = new[] { new FileInfo(Path.Combine(Path.GetTempPath(), ProblemReport.FileName(DateTime.Now))) }; HistoryFiles.SelectedIndex = 0;
        ReportProblem_Click(this, new RoutedEventArgs());
        Check(Status.Text.StartsWith("Isolated check", StringComparison.Ordinal), "A problem report is accepted, and isolated checks never read it or open the browser");
        HistoryFiles.ItemsSource = historyItems;
        Check(ReportProblemHint.Text.Contains("blank GitHub issue"), "History explains that the local draft is not embedded in the link");
        Uri? browserRequest = null;
        var draft = CreateLocalProblemDraft("Fixture title", "Fixture body", uri => browserRequest = uri);
        try
        {
            var draftPanel = (DockPanel)draft.Content;
            var body = draftPanel.Children.OfType<TextBox>().Single();
            var open = draftPanel.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().Single(b => b.Name == "OpenBlankIssueButton");
            Check(body.IsReadOnly && body.Text.Contains("Fixture title") && body.Text.Contains("Fixture body") && browserRequest is null,
                "Creating the draft only displays the report locally");
            Check(draftPanel.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().Any(b => b.Name == "CopyDraftButton"),
                "The draft offers Copy draft, so keyboard users don't need to select the text");
            Click(open);
            Check(browserRequest == ProblemIssue.NewIssueUrl && browserRequest.Query.Length == 0 && browserRequest.Fragment.Length == 0,
                "The real open button requests a blank issue, without fixture details");
        }
        finally { draft.Close(); }

        // Estimated cleanup space: blank with no file cleanup selected, never measured in isolated checks.
        var plan = SelectedPlan();
        ApplyPlan(plan with { UserTemp = false, WindowsTemp = false, Prefetch = false, WindowsLogs = false, Thumbnails = false, ErrorArchives = false, CrashDumps = false, RecycleBin = false });
        Check(CleanupEstimateText.Text == "", "No estimate is shown when no file cleanup task is selected");
        ApplyPlan(plan with { UserTemp = true });
        Check(CleanupEstimateText.Text == "" && estimateStop is null, "Isolated checks never start a cleanup scan");
        ApplyPlan(plan);
        Check(string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(CleanupEstimateText)) &&
              System.Windows.Automation.AutomationProperties.GetLiveSetting(CleanupEstimateText) == System.Windows.Automation.AutomationLiveSetting.Polite,
            "Screen readers read the estimate's own text, announced politely, not a fixed name");

        // Start in tray: the legacy (null) setting shows a dash and says what it means.
        var trayChoice = StartupInTrayChoice.IsChecked; bool installationOpen = InstallationSection.IsExpanded;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings"); InstallationSection.IsExpanded = true;
        try
        {
            StartupInTrayChoice.IsChecked = null; ShowStartInTrayLabel(); UpdateLayout(); StartupInTrayChoice.ApplyTemplate();
            var dash = StartupInTrayChoice.Template.FindName("Dash", StartupInTrayChoice) as FrameworkElement;
            var thumb = StartupInTrayChoice.Template.FindName("Thumb", StartupInTrayChoice) as FrameworkElement;
            Check(dash?.Visibility == Visibility.Visible && thumb?.Visibility == Visibility.Collapsed && StartupInTrayChoice.Content as string == StartInTrayLegacyLabel,
                "Start in tray shows a dash and names the previous sign-in-only setting");
            StartupInTrayChoice.IsChecked = false; ShowStartInTrayLabel();
            Check(dash?.Visibility == Visibility.Collapsed && thumb?.Visibility == Visibility.Visible && StartupInTrayChoice.Content as string == StartInTrayLabel,
                "Off and On show the thumb and the plain label");
        }
        finally { StartupInTrayChoice.IsChecked = trayChoice; ShowStartInTrayLabel(); InstallationSection.IsExpanded = installationOpen; }

        // Updates started from RMPCS
        var now = DateTimeOffset.Now;
        var entries = AppUpdateHistory.Add([], new WingetUpdate("Fixture App", "Fixture.App", "1.0", "2.0"), now);
        ShowAppUpdateHistory(entries); UpdateLayout();
        Check(AppUpdateRows.Items.Count == 1 && (AppUpdateHistorySection.Header as string)?.EndsWith("(1)") == true, "Updates started from RMPCS lists each recorded update with a count");
        ShowAppUpdateHistory([]);
        Check(AppUpdateHistorySection.Header as string == "Updates started from RMPCS" && AppUpdateRows.Items.Count == 0, "The empty list shows no count");
        Check(AppUpdateRows.Visibility == Visibility.Collapsed && AppUpdateHistoryEmpty.Visibility == Visibility.Visible, "The empty list explains itself instead of showing a blank grid");
        ShowAppUpdateHistory(entries);
        Check(AppUpdateRows.Visibility == Visibility.Visible && AppUpdateHistoryEmpty.Visibility == Visibility.Collapsed, "Recorded updates show the grid");
        ShowAppUpdateHistory([]);
        Check(AppUpdateHistoryFile.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase), "Update history is kept in the protected data folder");

        // Settings in Help search
        foreach (var setting in SettingsCatalog.All)
            Check(FindName(setting.Section) is Expander { Header: string header } && setting.SectionLabel.Split(" > ")[^1] == header,
                "Settings section exists for " + setting.Name + " and the catalog names it as its header does");
        HelpSearch.Text = "minimize tray"; RefreshHelp();
        Check(HelpResults.SelectedItem is HelpArticle { Section: "WindowSection" } && HelpOpenSetting.Visibility == Visibility.Visible, "Searching Help finds a setting first and offers Open this setting");
        WindowSection.IsExpanded = false;
        Click(HelpOpenSetting);
        Check(AppPreferences.Pages[MainTabs.SelectedIndex] == "Settings" && WindowSection.IsExpanded, "Open this setting goes to Settings and opens its section");
        HelpSearch.Text = "DNS"; RefreshHelp();
        Check(HelpResults.SelectedItem is HelpArticle { Section: null } && HelpOpenSetting.Visibility == Visibility.Collapsed, "Help articles don't show the settings button");
        HelpSearch.Text = ""; RefreshHelp();
        MainTabs.SelectedIndex = originalTab;
        return checks;
    }
}
