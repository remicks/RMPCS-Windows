using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal void VerifyActivitySidebarUi(string output)
    {
        if (!TestMode) throw new InvalidOperationException("Isolated UI checks only.");
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new InvalidDataException(message); checks++; }
        int page = MainTabs.SelectedIndex; double width = Width, height = Height;
        string log = Activity.Text, status = Status.Text; bool expanded = ActivityLogSection.IsExpanded;
        try
        {
            Width = 1320; Height = 820; MainTabs.SelectedIndex = 0;
            ActivityLogSection.IsExpanded = false; UpdateLayout();
            Check(Grid.GetColumn(ResultsPanel) == 2 && Grid.GetRow(ResultsPanel) == 0 && ResultsPanel.Margin == new Thickness(0), "activity lives on the right without bottom spacing");
            Check(ResultsPanel.TranslatePoint(new Point(), this).X >= MainTabs.TranslatePoint(new Point(MainTabs.ActualWidth,0), this).X, "activity does not overlap the page");
            Check(ActivityToggleButton.Focusable && ActivityToggleButton.IsVisible && !Activity.IsVisible && Status.IsVisible, "summary mode keeps status and the keyboard-accessible toggle visible");
            double compact = ResultsPanel.ActualWidth;
            ActivityToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); UpdateLayout();
            Check(ActivityLogSection.IsExpanded && Activity.IsVisible && Activity.IsReadOnly && ResultsPanel.ActualWidth > compact, "top-right button expands the selectable detailed log");
            Activity.Text = string.Join('\n', Enumerable.Range(0,100).Select(i => "Synthetic detail " + i)); Activity.ScrollToEnd(); UpdateLayout();
            Check(Activity.VerticalOffset > 0, "long technical output scrolls");
            ActivityLogSection.IsExpanded = false; Log("Synthetic message, no maintenance"); MainTabs.SelectedIndex = 5; UpdateLayout();
            Check(!ActivityLogSection.IsExpanded && Status.IsVisible, "messages and page changes preserve summary mode");
            ActivityLogSection.IsExpanded = true; MainTabs.SelectedIndex = 11; UpdateLayout();
            Check(ActivityLogSection.IsExpanded && Activity.IsVisible, "navigation preserves detailed mode");
            SetBusy(true); ActivityLogSection.IsExpanded = false; UpdateLayout();
            Check(Progress.IsVisible && ActivityToggleButton.IsEnabled && StopButton.IsVisible, "progress and stop remain accessible in summary mode during work");
            ActivityLogSection.IsExpanded = true; UpdateLayout(); Check(Progress.IsVisible && Activity.IsVisible, "detailed mode keeps progress visible"); SetBusy(false);
            ShowActivityRunSummary(new MaintenanceResult(1,3,false,false), TimeSpan.FromSeconds(42));
            Check(ActivityLastRunCard.Visibility == Visibility.Visible && ActivityLastRun.Text.Contains("1 task needs attention") && ActivityLastRun.Text.Contains("3 file entries skipped"), "summary uses actual result counts and readable singular wording");
            ShowActivityRunSummary(new MaintenanceResult(0,0,true,true), TimeSpan.FromSeconds(4));
            Check(ActivityLastRun.Text.Contains("Stopped after") && ActivityLastRun.Text.Contains("restart is scheduled"), "stopped and restart states stay explicit");
            Width = 960; Height = 620; MainTabs.SelectedIndex = 3; UpdateLayout();
            Check(ResultsPanel.ActualWidth > 0 && ResultsPanel.TranslatePoint(new Point(ResultsPanel.ActualWidth,ResultsPanel.ActualHeight), this).X <= ActualWidth, "activity fits minimum window width");
            Check(StartupRunOptions.MaxHeight <= StartupRunHost.ActualHeight && StartupEntries.ActualHeight > 0, "startup options cannot take all list space");
            ClearActivity_Click(this,new RoutedEventArgs());
            Check(Activity.Text.Length == 0 && ActivityLastRunCard.Visibility == Visibility.Collapsed && Status.Text.Contains("Saved run logs remain"), "clear removes current details and summary without deleting History");
            ActivityLogSection.IsExpanded = false; ShowSidebarResults(); UpdateLayout();
            Check(ActivityLogSection.IsExpanded && Activity.IsVisible, "explicit report actions reveal detailed output");
        }
        finally { SetBusy(false); Width = width; Height = height; MainTabs.SelectedIndex = page; Activity.Text = log; Status.Text = status; ActivityLogSection.IsExpanded = expanded; ActivityLastRunCard.Visibility = Visibility.Collapsed; }
        File.WriteAllText(output,$"{checks} activity sidebar UI checks passed in isolated mode. No maintenance, installation or saved preference changes.\n");
    }
}
