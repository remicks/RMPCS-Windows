using System.Windows;
using System.Windows.Automation;
using System.Windows.Data;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private void ActivityToggle_Click(object sender, RoutedEventArgs e)
        => ActivityLogSection.IsExpanded = !ActivityLogSection.IsExpanded;

    private void ActivityView_Changed(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, ActivityLogSection)) return;
        UpdateActivityLayout();
    }

    private void ActivityLayout_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateActivityLayout();

    private void UpdateActivityLayout()
    {
        if (ActivityLogSection is null || ActivitySummaryScroll is null || CompactActivityToggle is null || Progress is null) return;
        bool expanded = ActivityLogSection.IsExpanded;
        double width = WorkspaceLayout.ActualWidth;
        // Keep at least 320 scaled pixels for the page, after the user's navigation width.
        double room = Math.Max(0, width - navigationWidth - NavigationLayout.DividerWidth - (MainTabs.SelectedIndex==12?400:320) - 12);
        ActivityPanelColumn.Width = new GridLength(sidebarVisual ? 0 : Math.Min(expanded ? 380 : 220, room));
        ActivityGapColumn.Width = new GridLength(sidebarVisual ? 0 : 12);
        System.Windows.Controls.Grid.SetColumn(ResultsPanel, sidebarVisual ? 0 : 2);
        System.Windows.Controls.Grid.SetColumnSpan(ResultsPanel, sidebarVisual ? 3 : 1);
        System.Windows.Controls.Grid.SetColumnSpan(MainTabs, sidebarVisual ? 3 : 1);
        ResultsPanel.Margin = new Thickness(0);
        ActivitySummaryRow.Height = expanded ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        ActivityDetailsRow.Height = expanded ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        ActivitySummaryScroll.MaxHeight = expanded ? Math.Clamp(WorkspaceLayout.ActualHeight * .3, 80, 180) : double.PositiveInfinity;
        RunSummaryText.Height = Math.Clamp(WorkspaceLayout.ActualHeight * .2, 60, 120);
        ActivityViewLabel.Text = expanded ? "Detailed output" : "Summary";
        ActivityToggleButton.Content = expanded ? "Activity summary" : "Activity details";
        ActivityToggleButton.ToolTip = expanded ? "Collapse detailed output to show plain-language summaries" : "Expand the right activity panel to see detailed output";
        AutomationProperties.SetName(ActivityToggleButton, expanded ? "Show activity summary" : "Show detailed activity");
        CompactActivityToggle.Content = expanded ? "Summary" : "Details";
        CompactActivityToggle.Visibility = sidebarVisual ? Visibility.Visible : Visibility.Collapsed;
        ActivitySummaryHint.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
        ActivitySummaryHint.Text = sidebarVisual ? "Choose Details for the full log. Saved runs are in History." : "Choose Activity details above for the full log. Saved runs are in History.";
    }

    private void ShowActivityRunSummary(MaintenanceResult result, TimeSpan elapsed)
    {
        string outcome = result.Stopped ? "Stopped after the current task." : "Care finished.";
        string review = result.Failed > 0 ? $" {result.Failed} {(result.Failed == 1 ? "task needs" : "tasks need")} attention. Open details to review {(result.Failed == 1 ? "it" : "them")}." : " Read repair findings in details; finishing does not confirm every problem is fixed.";
        ActivityLastRun.Text = $"{outcome} Time: {elapsed.TotalSeconds:N0} seconds.\n{result.SkippedEntries:N0} file entries skipped." + review +
            (result.RestartScheduled ? " A restart is scheduled. Save your work." : "");
        ActivityLastRunCard.Visibility = Visibility.Visible;
    }

    private void UpdateActivityPageSummary()
    {
        if (ActivityPageCard is null) return;
        // Reuse each page's actual status; do not guess success from technical output.
        FrameworkElement? source = MainTabs.SelectedIndex switch
        {
            2 => ScheduleStatus, 3 => StartupRunLocation ? StartupListStatus : StartupInventoryStatus, 5 => PreferencesStatus,
            7 => DiagnosticStatus, 8 => RecoveryTools.SelectedIndex==1?DriverStatus:RestorePointStatus, 9 => DriveStatus,
            10 => FileToolTabs.SelectedIndex switch {0=>UsageResults,1=>FileToolsStatus,2=>CacheStatus,3=>ShortcutStatus,4=>EmptyFolderStatus,5=>LargeFileStatus,_=>OldInstallerStatus},
            11 => OverlayStatus, 12 => AppsSections.SelectedIndex switch{1=>LeftoverStatus,2 or 4=>ThirdPartyActionStatus,_=>AppsStatus}, _ => null
        };
        if (sidebarVisual && SidebarPageChoice.SelectedValue as string == "Results") source = null;
        ActivityPageCard.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
        BindingOperations.ClearBinding(ActivityPageStatus, System.Windows.Controls.TextBlock.TextProperty);
        if (source is not null) ActivityPageStatus.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new Binding("Text") { Source = source, Mode = BindingMode.OneWay });
    }
    private void ToolSection_Changed(object sender,System.Windows.Controls.SelectionChangedEventArgs e)
    {if(ReferenceEquals(e.Source,sender))UpdateActivityPageSummary();}
}
