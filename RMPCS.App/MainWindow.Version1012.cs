using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RMPCS.Core;

namespace RMPCS.App;

// v1.0.12 quick wins: report a problem on GitHub, estimated cleanup space, updates started from RMPCS and
// settings in Help search.
public partial class MainWindow
{
    internal static string AppUpdateHistoryFile => AppData.File("app-updates.json");

    private void InitializeVersion1012()
    {
        TaskPanel.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(CleanupChoice_Changed));
        TaskPanel.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(CleanupChoice_Changed));
        Age.SelectionChanged += (_, _) => QueueCleanupEstimate();
        ShowAppUpdateHistory(ReadAppUpdateHistory());
    }

    // Report on GitHub
    private void ReportProblem_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryFiles.SelectedItem is not FileInfo file || !ProblemIssue.IsReport(file.Name))
        { Status.Text = "Choose a problem report (a file starting with RMPCS-problem-) in the list first."; return; }
        if (TestMode) { Status.Text = "Isolated check: the report is not read and the browser is not opened."; return; }
        string report;
        try { report = SessionLog.Read(file.FullName); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { Status.Text = "That report could not be read: " + ex.Message; return; }
        var url = ProblemIssue.Url(report, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName);
        if (!Confirm("Open a GitHub issue for this problem report?\n\nYour browser opens GitHub's new issue form with the report filled in. Your Windows user name and PC name are replaced, but read the text before you submit it.\n\nNothing is sent until you choose Submit on GitHub. You need a GitHub account.", "Open GitHub")) return;
        OpenLink(url.AbsoluteUri);
        Status.Text = "GitHub's issue form was opened in your browser. Review the report, then submit it there.";
    }

    // Estimated cleanup space
    private CancellationTokenSource? estimateStop;
    private DateTime estimatedUtc = DateTime.MinValue;
    private readonly Dictionary<(CleanupArea Area, int Days), (DateTime At, long Bytes, long Items)> estimateCache = [];
    private static readonly TimeSpan EstimateLifetime = TimeSpan.FromMinutes(3);

    private void CleanupChoice_Changed(object sender, RoutedEventArgs e) { if (e.OriginalSource is CheckBox) QueueCleanupEstimate(); }
    private void EstimateOnVisit() { if (DateTime.UtcNow - estimatedUtc > EstimateLifetime) QueueCleanupEstimate(); }

    private async void QueueCleanupEstimate()
    {
        if (CleanupEstimateText is null) return;
        estimateStop?.Cancel();
        var stop = estimateStop = new CancellationTokenSource();
        var plan = SelectedPlan();
        var areas = plan.CleanupAreas().ToArray();
        if (areas.Length == 0) { CleanupEstimateText.Text = ""; return; }
        // Only measure what someone is looking at: the estimate waits until the Clean up page is open.
        if (TestMode || AppPreferences.Pages[Math.Max(0, MainTabs.SelectedIndex)] != "Maintenance") return;
        CleanupEstimateText.Text = "Estimating space…";
        try { await Task.Delay(500, stop.Token); } catch (OperationCanceledException) { return; }
        long bytes = 0, items = 0; int unmeasured = 0;
        foreach (var area in areas)
        {
            if (stop.IsCancellationRequested) return;
            var key = (area, plan.MinimumAgeDays);
            if (!estimateCache.TryGetValue(key, out var known) || DateTime.UtcNow - known.At > EstimateLifetime)
            {
                try { var row = await Task.Run(() => CleanupPreviewService.Scan(area, plan.MinimumAgeDays)); known = estimateCache[key] = (DateTime.UtcNow, row.Bytes, row.Files); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.Runtime.InteropServices.COMException or InvalidOperationException)
                { unmeasured++; continue; }
            }
            bytes += known.Bytes; items += known.Items;
        }
        if (stop.IsCancellationRequested) return;
        estimatedUtc = DateTime.UtcNow;
        CleanupEstimateText.Text = CleanupEstimate.Text(bytes, items, unmeasured, areas.Contains(CleanupArea.RecycleBin));
    }

    // Updates started from RMPCS
    private sealed record AppUpdateRow(AppUpdateEntry Entry)
    {
        public string When => Entry.Started.LocalDateTime.ToString("g");
        public string Name => Entry.Name; public string From => Entry.From; public string To => Entry.To; public string Outcome => Entry.Outcome;
    }

    private IReadOnlyList<AppUpdateEntry> ReadAppUpdateHistory()
    {
        if (TestMode) return [];
        try { string file = AppUpdateHistoryFile; return File.Exists(file) ? AppUpdateHistory.Parse(File.ReadAllText(file)) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Update history unavailable: " + ex.Message); return []; }
    }

    private void SaveAppUpdateHistory(IReadOnlyList<AppUpdateEntry> entries)
    {
        ShowAppUpdateHistory(entries);
        if (TestMode) return;
        try
        {
            AppData.Ensure();
            string file = AppUpdateHistoryFile, temp = file + ".tmp";
            File.WriteAllText(temp, AppUpdateHistory.Format(entries)); File.Move(temp, file, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Update history could not be saved: " + ex.Message); }
    }

    private void ShowAppUpdateHistory(IReadOnlyList<AppUpdateEntry> entries)
    {
        AppUpdateRows.ItemsSource = entries.Select(e => new AppUpdateRow(e)).ToArray();
        AppUpdateHistorySection.Header = entries.Count == 0 ? "Updates started from RMPCS" : $"Updates started from RMPCS ({entries.Count})";
    }

    private void RecordUpdateStarted(WingetUpdate update) => SaveAppUpdateHistory(AppUpdateHistory.Add(ReadAppUpdateHistory(), update, DateTimeOffset.Now));

    private void RecordWingetReport(IReadOnlyList<WingetUpdate> rows, int skipped)
    {
        var before = ReadAppUpdateHistory();
        if (before.Count == 0) return;
        var after = AppUpdateHistory.Reconcile(before, rows, skipped, DateTimeOffset.Now);
        if (!after.SequenceEqual(before)) SaveAppUpdateHistory(after);
    }

    // Settings in Help search
    private void HelpOpenSetting_Click(object sender, RoutedEventArgs e)
    {
        if (HelpResults.SelectedItem is not HelpArticle { Section: string name } || FindName(name) is not Expander section) return;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings");
        section.IsExpanded = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => { section.BringIntoView(); section.Focus(); }));
    }
}
