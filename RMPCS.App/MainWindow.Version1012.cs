using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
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
        CleanupEstimateText.IsVisibleChanged += (_, _) => QueueCleanupEstimate();
        StateChanged += (_, _) => QueueCleanupEstimate();
        Closed += (_, _) => { cleanupEstimateReady = false; CancelCleanupEstimate(); };
        cleanupEstimateReady = true;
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
        (string Title, string Body) draft;
        try { draft = ProblemIssue.Draft(report, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName, Environment.UserDomainName); }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { Status.Text = "That report couldn't be checked for private details, so no draft was made. Open the report file and copy only what you want to share."; return; }
        var window = CreateLocalProblemDraft(draft.Title, draft.Body, uri => OpenLink(uri.AbsoluteUri));
        window.Owner = this;
        window.ShowDialog();
    }

    private static Window CreateLocalProblemDraft(string title, string body, Action<Uri> openIssue)
    {
        var draft = new Window
        {
            Title = "Review problem report locally", ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(760, SystemParameters.WorkArea.Width),
            Height = Math.Min(620, SystemParameters.WorkArea.Height)
        };
        draft.SetResourceReference(BackgroundProperty, "SurfaceBrush");
        draft.SetResourceReference(ForegroundProperty, "TextBrush");
        draft.SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(draft);
        var layout = new DockPanel { Margin = new Thickness(20) };
        var hint = new TextBlock
        {
            Text = "Common identifiers such as your Windows user name, PC name, domain, account SID and user folder names were replaced. Check for other private details. The GitHub form opens blank; copy only what you want to share.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(hint, Dock.Top); layout.Children.Add(hint);
        var text = new TextBox
        {
            Text = "Suggested issue title: " + title + "\n\n" + body, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        System.Windows.Automation.AutomationProperties.SetName(text, "Local problem report draft");
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var close = new Button { Content = "_Close", IsCancel = true };
        var copy = new Button { Name = "CopyDraftButton", Content = "Co_py draft" };
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(text.Text); copy.Content = "Copied"; }
            catch (System.Runtime.InteropServices.ExternalException) { copy.Content = "Couldn't copy, try again"; }
        };
        var open = new Button { Name = "OpenBlankIssueButton", Content = "_Open blank GitHub issue" };
        open.Click += (_, _) => openIssue(ProblemIssue.NewIssueUrl);
        buttons.Children.Add(close); buttons.Children.Add(copy); buttons.Children.Add(open);
        DockPanel.SetDock(buttons, Dock.Bottom); layout.Children.Add(buttons);
        layout.Children.Add(text);
        draft.Content = layout;
        draft.Loaded += (_, _) => text.Focus(); // keyboard users start in the draft, ready to select and copy
        return draft;
    }

    // Estimated cleanup space
    private bool cleanupEstimateReady;
    private CancellationTokenSource? estimateStop;
    private readonly SemaphoreSlim estimateGate = new(1);
    private readonly Dictionary<(CleanupArea Area, int Days), (DateTime At, CleanupMeasurement Totals)> estimateCache = [];
    private static readonly TimeSpan EstimateLifetime = TimeSpan.FromMinutes(3);

    private void CleanupChoice_Changed(object sender, RoutedEventArgs e) { if (e.OriginalSource is CheckBox) QueueCleanupEstimate(); }

    private void CancelCleanupEstimate() => estimateStop?.Cancel();

    private async void QueueCleanupEstimate()
    {
        if (!cleanupEstimateReady) return;
        CancelCleanupEstimate();
        CleanupEstimateText.Text = "";
        if (TestMode || busy || !CleanupEstimateText.IsVisible || WindowState == WindowState.Minimized) return;

        var plan = SelectedPlan();
        var areas = plan.CleanupAreas().ToArray();
        if (areas.Length == 0) return;
        var stop = estimateStop = new CancellationTokenSource();
        var token = stop.Token;
        CleanupEstimateText.Text = "Estimating space…";
        try
        {
            await Task.Delay(500, token);
            await estimateGate.WaitAsync(token);
            try
            {
                long bytes = 0, items = 0;
                int unmeasured = 0;
                bool skipped = false;
                foreach (var area in areas)
                {
                    token.ThrowIfCancellationRequested();
                    int days = area == CleanupArea.RecycleBin ? 0 : plan.MinimumAgeDays;
                    var key = (area, days);
                    if (!estimateCache.TryGetValue(key, out var known) || DateTime.UtcNow - known.At > EstimateLifetime)
                    {
                        try
                        {
                            var totals = await Task.Run(() => CleanupPreviewService.Measure(area, days, token), token);
                            token.ThrowIfCancellationRequested();
                            known = estimateCache[key] = (DateTime.UtcNow, totals);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.Runtime.InteropServices.COMException or InvalidOperationException)
                        { unmeasured++; continue; }
                    }
                    bytes += known.Totals.Bytes;
                    items += known.Totals.Items;
                    skipped |= known.Totals.Skipped > 0;
                }
                token.ThrowIfCancellationRequested();
                CleanupEstimateText.Text = CleanupEstimate.Text(bytes, items, unmeasured, areas.Contains(CleanupArea.RecycleBin), skipped);
                AnnounceCleanupEstimate();
            }
            finally { estimateGate.Release(); }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (!ErrorTriage.IsFatalType(ex))
        {
            // A background estimate never needs the app-wide error dialog.
            if (ReferenceEquals(estimateStop, stop)) CleanupEstimateText.Text = "The space estimate isn't available right now. The selected tasks still work.";
            Log("Cleanup estimate unavailable: " + ex.Message);
        }
        finally
        {
            if (ReferenceEquals(estimateStop, stop)) estimateStop = null;
            stop.Dispose();
        }
    }

    // The estimate has no fixed accessible name, so screen readers read its text; a polite live region announces it.
    private void AnnounceCleanupEstimate()
    {
        if (UIElementAutomationPeer.CreatePeerForElement(CleanupEstimateText) is AutomationPeer peer)
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
        AppUpdateRows.Visibility = entries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        AppUpdateHistoryEmpty.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppUpdateHistorySection.Header = entries.Count == 0 ? "Updates started from RMPCS" : $"Updates started from RMPCS ({entries.Count})";
    }

    private void RecordUpdateStarted(WingetUpdate update) => SaveAppUpdateHistory(AppUpdateHistory.Add(ReadAppUpdateHistory(), update, DateTimeOffset.Now));

    // Only a complete report can decide an outcome. A failed or unreadable check leaves every entry as it was.
    private void RecordWingetReport(WingetReadout report)
    {
        var before = ReadAppUpdateHistory();
        if (before.Count == 0) return;
        if (!report.Complete) { if (before.Any(AppUpdateHistory.Undecided)) Log("WinGet's report was incomplete, so update results were left unchanged."); return; }
        var after = AppUpdateHistory.Reconcile(before, report.Listed, report.ListedSkipped, DateTimeOffset.Now, report.Complete);
        if (!after.SequenceEqual(before)) SaveAppUpdateHistory(after);
    }

    // Settings in Help search
    private void HelpOpenSetting_Click(object sender, RoutedEventArgs e)
    {
        if (HelpResults.SelectedItem is HelpArticle { Section: string name }) ShowCatalogSetting(name);
    }
}
