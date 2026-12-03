using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.4 recent scheduled runs on the Schedules page. Reads RMPCS's own session logs and Task Scheduler's run
// record for the maintenance task; nothing is started or changed.
public partial class MainWindow
{
    internal sealed class ScheduledRunRow(ScheduledRun run)
    {
        public ScheduledRun Run { get; } = run;
        public string Started => Run.Started.LocalDateTime.ToString("g"); public string Kind => Run.Kind; public string Outcome => Run.Outcome; public string Detail => Run.Detail; public string File => Run.File;
    }

    internal static IReadOnlyList<ScheduledRun> ReadScheduledRuns()
    {
        string folder = SessionLog.Folder;
        if (!Directory.Exists(folder)) return [];
        var logs = new List<(string, string)>();
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("RMPCS-*.txt").Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0)
                     .OrderByDescending(f => f.Name, StringComparer.Ordinal).Take(ScheduleHistory.MaximumFiles))
        {
            try
            {
                using var reader = new StreamReader(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                string header = reader.ReadLine() ?? "";
                if (!header.Contains(" | --scheduled-", StringComparison.Ordinal) && !header.Contains(" | Scheduled startup failure | ", StringComparison.Ordinal)) continue;
                var buffer = new char[256 * 1024]; int read = reader.ReadBlock(buffer, 0, buffer.Length);
                logs.Add((file.FullName, header + "\n" + new string(buffer, 0, read)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (logs.Count >= ScheduleHistory.Shown * 4) break;
        }
        return ScheduleHistory.Recent(logs);
    }

    private async void ShowScheduleHistory()
    {
        if (TestMode) return;
        try
        {
            var (runs, info) = await Task.Run(() => (ReadScheduledRuns(), TaskSchedulerService.ReadRunInfo()));
            ScheduleRuns.ItemsSource = runs.Select(r => new ScheduledRunRow(r)).ToArray();
            ScheduleNotice.Text = info is not { } task
                ? (runs.Count == 0 ? "No scheduled care is set up, and no scheduled runs are recorded." : "Scheduled care is off. These are the most recent recorded runs.")
                : (runs.Count == 0 ? "No scheduled runs are recorded yet in RMPCS's logs. " : "") + ScheduleHistory.Notice(task.Missed, task.LastRun, task.LastResult, runs);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        { ScheduleNotice.Text = "Recent scheduled runs could not be read: " + ex.Message; }
    }

    private void ScheduleRunLog_Click(object sender, RoutedEventArgs e)
    {
        if (ScheduleRuns.SelectedItem is not ScheduledRunRow row) { ScheduleNotice.Text = "Select a run first."; return; }
        if (TestMode) return;
        try { Activity.Text = File.ReadAllText(row.File); ShowSidebarResults(); Status.Text = "Showing the log for the scheduled run on " + row.Started + "."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ScheduleNotice.Text = "That log could not be opened: " + ex.Message; }
    }
}
