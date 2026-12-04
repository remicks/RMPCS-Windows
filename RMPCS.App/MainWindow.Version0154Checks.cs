using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.4 next steps, schedule history, the startup New badge and the restore point
    // list. Fixture rows only: no scan, log, task, file, WMI query or System Restore window is touched.
    internal int VerifyVersion0154Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex; string status = Status.Text;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Health"); UpdateLayout();
        Check(HealthStepsPanel.Visibility == Visibility.Collapsed && HealthSteps.Items.Count == 0, "Next steps stay hidden until Check my PC has run");
        ShowHealthSteps([new("Drives", HealthLevel.Attention, "Disk 1 reports a failure.", HealthSummary.DriveWhere), new("Crashes", HealthLevel.Watch, "2 blue screens.", HealthSummary.CrashWhere),
            new("Crashes", HealthLevel.Info, "3 app crashes.", HealthSummary.CrashWhere), new("Space", HealthLevel.Good, "Plenty of space.", HealthSummary.SpaceWhere), new("Other", HealthLevel.Watch, "No place.")]);
        UpdateLayout();
        var rows = HealthSteps.Items.OfType<HealthStepRow>().ToArray();
        Check(HealthStepsPanel.IsVisible && rows.Length == 2 && rows[0].Step.Control == "DriveHealthButton" && rows[1].Text.Contains("blue screens"), "Next steps list the most important finding per tool and skip OK findings");
        foreach (var step in new[] { HealthSummary.RestartWhere, HealthSummary.DriveWhere, HealthSummary.SpaceWhere, HealthSummary.CrashWhere, HealthSummary.StartupWhere, HealthSummary.AppsWhere }.Select(w => HealthSummary.StepFor(new("x", HealthLevel.Watch, "x", w))!))
            Check(OpenHealthStep(step) && MainTabs.SelectedIndex == Array.IndexOf(AppPreferences.Pages, step.Page) && FindName(step.Control) is FrameworkElement { IsVisible: true }, $"{step.Label} opens {step.Page} and shows {step.Control}");
        Check(!busy && fileWorkCancel is null, "Opening a next step starts nothing");
        ShowHealthSteps([]); Check(HealthStepsPanel.Visibility == Visibility.Collapsed, "An all-OK check hides the next steps");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Automation"); UpdateLayout();
        Check(ScheduleRuns.IsVisible && ScheduleRuns.IsReadOnly && ScheduleRunLogButton.IsVisible, "Recent scheduled runs appear on Schedules, read-only");
        ScheduleRuns.ItemsSource = new[] { new ScheduledRunRow(new(DateTimeOffset.Now, "Light care", "Skipped", "automatic care is paused in RMPCS.", @"C:\Fixture\log.txt")) }; UpdateLayout(); ScheduleRuns.SelectedIndex = 0;
        string activity = Activity.Text; ScheduleRunLog_Click(this, new());
        Check(Activity.Text == activity && ScheduleRuns.Items.OfType<ScheduledRunRow>().Single().Outcome == "Skipped", "Isolated UI mode never opens a run log");
        ScheduleRuns.ItemsSource = null;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Startup"); UpdateLayout();
        var fresh = new StartupItem(new string('c', 64), "Fixture new", @"C:\Fixture\new.exe", "User64", true, false, "");
        Check(MarkNewStartupEntries([fresh], "User64", out int count) is [{ IsNew: false }] && count == 0, "Isolated UI mode never reads or writes the seen list");
        Check((fresh with { IsNew = true } with { Enabled = false }).IsNew, "The New mark survives switch changes in the list");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Protection"); UpdateLayout();
        RevealToolTab(RestoreListButton);UpdateLayout();
        Check(RestoreListButton.IsVisible && OpenSystemRestoreButton.IsVisible && RestorePointRows.IsReadOnly && RestorePointRows.Items.Count == 0, "Restore points appear on Recovery, read-only and not yet read");
        string restoreText = RestorePointStatus.Text; RestoreList_Click(this, new()); OpenSystemRestore_Click(this, new());
        Check(RestorePointStatus.Text == restoreText && RestorePointRows.Items.Count == 0, "Isolated UI mode never queries restore points or opens System Restore");
        RestorePointRows.ItemsSource = new[] { new RestorePointRow(new(7, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), "Installed Fixture", "App install")) }; UpdateLayout();
        Check(RestorePointRows.Items.OfType<RestorePointRow>().Single() is { Type: "App install", Sequence: 7 } row && row.Created != "Unknown", "Restore point rows show date, description and type");
        RestorePointRows.ItemsSource = null;

        Status.Text = status; MainTabs.SelectedIndex = tab;
        return checks;
    }
}
