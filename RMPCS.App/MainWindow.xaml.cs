using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Windows;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow : Window
{
    private bool busy, stopRequested;
    public static readonly DependencyProperty CanChangeStartupProperty=DependencyProperty.Register(nameof(CanChangeStartup),typeof(bool),typeof(MainWindow),new PropertyMetadata(false));
    public bool CanChangeStartup {get=>(bool)GetValue(CanChangeStartupProperty);private set=>SetValue(CanChangeStartupProperty,value);}
    private TrayService? tray;
    private bool exitRequested, trayNoticeShown;
    internal bool TestMode { get; set; }
    internal bool SessionEnding { get; set; }
    internal void AttachTray(TrayService service) { tray = service; RefreshTrayHint(); ApplyWindowOptions(); RefreshTrayLook(); }
    private void RefreshTrayHint()
    {
        if (tray is null) return;
        if (!tray.Available) { TrayHint("Tray unavailable. Closing exits RMPCS when no task is active."); return; }
        TrayHint((preferences.CloseToTray ? "Close hides to tray. " : "Close exits when idle. ") +
            (MinimizeGoesToTray ? "Minimize hides to tray. " : "Minimize keeps the taskbar window. ") +
            (preferences.ShowTaskbarButton ? "" : "No taskbar button: reopen from the tray. ") + "Use Settings to change window behavior.");
    }
    internal void TrayUnavailable() => TrayHint("Tray unavailable. Closing will exit RMPCS.");
    // Compact sidebar tray action explains the saved close/minimize behavior.
    private void TrayHint(string text) { SidebarTrayButton.ToolTip = text; }
    internal void ShowFromTray()
    {
        Show(); WindowState = WindowState.Normal; sidebarDock?.FitDesktopWindow(); Activate();
    }
    internal void HideToTray()
    {
        if (tray?.Available != true) return;
        RememberPlacement();
        Hide();
        if (!trayNoticeShown && preferences.TrayNotifications) { tray.Notify("Still running in the system tray. Click the icon to reopen, or right-click it to Exit."); trayNoticeShown = true; }
    }
    internal void RequestExit()
    {
        if (!DesktopPolicy.CanExit(busy)) { ShowFromTray(); Dialogs.Show(this, "Wait for the active task to finish. Stop after current task prevents later tasks from starting.", "Task running"); return; }
        if (!ExitConfirmed()) return;
        exitRequested = true; Close();
    }
    private void Tray_Click(object sender, RoutedEventArgs e) => HideToTray();
    private void Exit_Click(object sender, RoutedEventArgs e) => RequestExit();
    private void Window_StateChanged(object? sender, EventArgs e) { if (WindowState == WindowState.Minimized && !TestMode && MinimizeGoesToTray) HideToTray(); }
    private readonly bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public MainWindow(bool testMode = false)
    {
        TestMode = testMode;
        InitializeComponent();
        InitializeScheduleTime();
        SetBusy(false);
        SourceInitialized += (_,_)=>ThemeManager.ApplyTitleBar(this);
        InitializePreferences();
        InitializePortedOptions();InitializeNavigationLayout();InitializeStartupLocations();InitializeVersion1012();
        Activity.Text="";Activity.TextChanged+=Activity_TextChanged;
    }
    public void CheckAdministrator(bool showWarning = true)
    {
        if (admin) try { StartupBackupSecurity.Protect(false); } catch (Exception ex) { Log("Startup backup protection requires attention: " + ex.Message); }
        if (!admin)
        {
            Status.Text = "Administrator access required.";
            if (showWarning) Dialogs.Show(this, "Relaunch RMPCS using its installed shortcut and approve the Windows administrator prompt. Maintenance and automation changes stay disabled until you relaunch with admin rights.", "Run RMPCS as administrator", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        RefreshAutomation();
        RefreshHistory();
    }
    // Activity log. Lines from background work (DISM/SFC output can be thousands of lines) are queued and appended
    // in one batch about every 150 ms; lines logged on the UI thread are appended at once, after any queued lines.
    // The text length is tracked in a field, so a line no longer copies the whole log just to measure it.
    private readonly System.Text.StringBuilder pendingLog = new();
    private bool logFlushQueued, activityLengthKnown, appendingActivity;
    private int activityLength;
    private void Log(string text)
    {
        // Incoming messages preserve the user's summary/detail view.
        ProblemReporter.Note(text);
        string line = $"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}";
        if (Dispatcher.CheckAccess()) { lock (pendingLog) pendingLog.Append(line); FlushLog(); return; }
        bool schedule;
        lock (pendingLog) { pendingLog.Append(line); schedule = !logFlushQueued; logFlushQueued = true; }
        if (schedule) _ = Task.Delay(150).ContinueWith(_ => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(FlushLog)), TaskScheduler.Default);
    }
    private void FlushLog()
    {
        string batch;
        lock (pendingLog) { batch = pendingLog.ToString(); pendingLog.Clear(); logFlushQueued = false; }
        if (batch.Length == 0) return;
        if (!activityLengthKnown) { activityLength = Activity.Text.Length; activityLengthKnown = true; }
        appendingActivity = true;
        try
        {
            if (activityLength + batch.Length > 180_000)
            {
                string kept = Activity.Text + batch;
                Activity.Text = "[Earlier activity trimmed; full run is in History]\n" + kept[^Math.Min(kept.Length, 120_000)..];
                activityLength = Activity.Text.Length;
            }
            else { Activity.AppendText(batch); activityLength += batch.Length; }
        }
        finally { appendingActivity = false; }
        Activity.ScrollToEnd();
    }
    // Any other change to the text (a loaded report, Clear) makes the tracked length unknown until the next flush.
    private void Activity_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) { if (!appendingActivity) activityLengthKnown = false; }
    // Used by the last-chance error handler after a recoverable error. An action that failed outside its own
    // try/finally can leave busy set; the user may release it, but never while a maintenance lease shows a step running.
    internal bool BusyWithoutLease => busy && !RunLease.HeldByThisProcess;
    internal bool RecoverAfterUnexpectedError()
    {
        if (!BusyWithoutLease) return false;
        stopRequested = false; fileWorkCancel?.Cancel();
        SetCareRunning(false); SetBusy(false); Status.Text = "An unexpected problem interrupted the last action. Nothing else was started; review Activity, then try again.";
        return true;
    }
    private void SetBusy(bool value)
    {
        busy = value;RefreshStartupEditMode();
        RefreshTrayLook();
        TaskPanel.IsEnabled = PreviewButton.IsEnabled = PreviewMaintenanceButton.IsEnabled = HistoryPanel.IsEnabled = !value;
        HealthPanel.IsEnabled = StartupAppsPanel.IsEnabled = !value;
        SettingsPanel.IsEnabled = SettingsSaveFooter.IsEnabled = OverlaySaveFooter.IsEnabled = OverlayPanel.IsEnabled = !value;
        CareToolsLayout.IsEnabled=FileCleanupPanel.IsEnabled=ComponentCleanupPanel.IsEnabled=DriverPanel.IsEnabled=LeftoverPanel.IsEnabled=!value;
        DiagnosticsPanel.IsEnabled = ProtectionPanel.IsEnabled = !value;
        CreateRestoreButton.IsEnabled = !value && admin;

        RunButton.IsEnabled = ScheduleSaveFooter.IsEnabled = AutomationPanel.IsEnabled = !value && admin;
        CareButton.IsEnabled = !value;
        ScheduleEnabledSwitch.IsEnabled=!value&&admin&&automationStatusKnown&&TaskSchedulerService.IsInstalled;SaveScheduleButton.IsEnabled=!value&&scheduleEnabled&&ScheduleEnabledSwitch.IsEnabled;
        StopButton.IsEnabled = value;
        StopButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        Progress.IsIndeterminate = value;
        UpdateDriveControls();RefreshAppActions();
        QueueCleanupEstimate();
    }
    // v1.0.7: the question (first paragraph) becomes the heading and the button names the action. Cancel stays the default.
    private bool Confirm(string text, string? action = null, bool risky = false)
    {
        var (heading, body) = RMPCS.Core.ConfirmText.Split(text);
        return Dialogs.Show(this, body, "RMPCS", MessageBoxButton.YesNo, risky ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.No, action, risky, heading) == MessageBoxResult.Yes;
    }
    private MaintenancePlan SelectedPlan() => new()
    {
        UserTemp = UserTemp.IsChecked == true, WindowsTemp = SystemTemp.IsChecked == true,
        Prefetch = Prefetch.IsChecked == true, WindowsLogs = WindowsLogs.IsChecked == true,
        ResetSearch = SearchIndex.IsChecked == true, FlushDns = Dns.IsChecked == true,
        Thumbnails = Thumbnails.IsChecked == true, ErrorArchives = ErrorArchives.IsChecked == true,
        CrashDumps = CrashDumps.IsChecked == true, RecycleBin = RecycleBin.IsChecked == true,
        RepairImage = Dism.IsChecked == true, ScanFiles = Sfc.IsChecked == true,
        RenewDhcp = Dhcp.IsChecked == true, Restart = RebootAfter.IsChecked == true,
        MinimumAgeDays = Age.SelectedIndex switch { 0 => 0, 1 => 1, 3 => 30, _ => 7 },
        RestartSeconds = RebootDelay.SelectedIndex switch { 0 => 10, 2 => 300, _ => 60 }
    };
    private void ApplyPlan(MaintenancePlan plan)
    {
        UserTemp.IsChecked = plan.UserTemp; SystemTemp.IsChecked = plan.WindowsTemp;
        Prefetch.IsChecked = plan.Prefetch; WindowsLogs.IsChecked = plan.WindowsLogs; SearchIndex.IsChecked = plan.ResetSearch;
        Thumbnails.IsChecked = plan.Thumbnails; ErrorArchives.IsChecked = plan.ErrorArchives;
        CrashDumps.IsChecked = plan.CrashDumps; RecycleBin.IsChecked = plan.RecycleBin;
        Dns.IsChecked = plan.FlushDns; Dism.IsChecked = plan.RepairImage; Sfc.IsChecked = plan.ScanFiles;
        Dhcp.IsChecked = plan.RenewDhcp; RebootAfter.IsChecked = plan.Restart;
        Age.SelectedIndex = plan.MinimumAgeDays switch { 0 => 0, 1 => 1, 30 => 3, _ => 2 };
        RebootDelay.SelectedIndex = plan.RestartSeconds switch { 10 => 0, 300 => 2, _ => 1 };
    }
    private void SelectCare_Click(object sender, RoutedEventArgs e) => ApplyPlan(MaintenancePlan.Care);
    private void SelectBatch_Click(object sender, RoutedEventArgs e) { ApplyPlan(MaintenancePlan.FullBatch); AdvancedOptions.IsExpanded = true; Status.Text = "Full batch selected. Review advanced tasks and reboot before running."; }
    private void Care_Click(object sender, RoutedEventArgs e) { if(busy)return;ApplyPlan(MaintenancePlan.Care);CareToolTabs.SelectedIndex=0;ShowPage("Maintenance");Status.Text="Review the selected tasks, then choose Run selected tasks. Nothing has run yet."; }
    private void PreviewMaintenance_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var plan = SelectedPlan();
        if (plan.IsEmpty) { Status.Text = "Select at least one task to preview."; return; }
        Dialogs.Show(this, MaintenancePreview.Describe(plan, preferences.ShowTechnicalNames, admin, preferences.RestoreBeforeRepair),
            "Preview selected maintenance", MessageBoxButton.OK, MessageBoxImage.Information);
    }
    private async void Run_Click(object sender, RoutedEventArgs e) => await StartPlanAsync(SelectedPlan());
    private async Task StartPlanAsync(MaintenancePlan plan)
    {
        if (!admin || busy) return;
        if (plan.IsEmpty) { Status.Text = "Select at least one task."; return; }
        string notice = "Run these tasks?\n\n" + plan.Describe(preferences.ShowTechnicalNames) + "\n\nFile deletion is permanent. Locked/protected files and links are skipped.";
        if (plan.Prefetch) notice += "\nPrefetch removal may temporarily slow application launches.";
        if (plan.WindowsLogs) notice += "\nWindows Logs cleanup removes troubleshooting history.";
        if (plan.ErrorArchives || plan.CrashDumps) notice += "\nSelected diagnostic reports/dumps will be permanently removed and may be needed to investigate crashes.";
        if (plan.RecycleBin) notice += "\nALL items currently in this Windows identity's Recycle Bins will be permanently removed, regardless of age.";
        if ((plan.RepairImage || plan.ScanFiles) && SystemHistoryReader.RepairBlocked() is string restartFirst)
        { Status.Text = restartFirst + " No maintenance started."; return; }
        if (plan.ResetSearch) notice += "\nSearch results may be incomplete during the background rebuild.";
        if (plan.RenewDhcp) notice += "\nDHCP release disconnects network/VPN/remote sessions; reconnection is not guaranteed.";
        if (plan.Restart) notice += "\nSAVE ALL WORK. Windows may force applications to close at the end of the restart countdown.";
        if (!Confirm(notice, "Run tasks", plan.Restart || plan.RenewDhcp)) return;
        RunSummaryText.Clear(); SummaryExpander.Visibility = ActivityLastRunCard.Visibility = Visibility.Collapsed;
        SetCareRunning(true);SetBusy(true); ShowSidebarResults(false); stopRequested = false;
        try
        {
            using var lease = RunLease.Acquire();
            if (lease is null) { Status.Text = "Another maintenance session is running. Try again later."; return; }
            if ((plan.RepairImage || plan.ScanFiles) && SystemHistoryReader.RepairBlocked() is string blockedAfterReview)
            { Status.Text = blockedAfterReview + " No maintenance started."; Log(Status.Text); return; }
            using var session = new SessionLog("Manual run");
            void Output(string text) { session.Write(text); Log(text); }
            Output(plan.Describe(preferences.ShowTechnicalNames));
            if (preferences.RestoreBeforeRepair && (plan.RepairImage || plan.ScanFiles || plan.ResetSearch))
            {
                Status.Text = "Requesting and verifying a restore point...";
                var point = await RestorePoints.CreateAsync(); Output(point.Message);
                if (stopRequested || (!point.Verified && !Confirm(point.Message + "\n\nContinue these tasks WITHOUT a verified new restore point?\nSystem Restore does not recover deleted personal files.", "Continue without restore point", true)))
                { Status.Text = "Maintenance cancelled before any task started."; Output(Status.Text); return; }
            }
            Status.Text = "Care is running. Activity details shows the full output.";
            var before = DriveSpaceSnapshot.Capture(); var conditionsBefore = await RunConditionsSnapshot.CaptureAsync(windowLifetime.Token);
            if ((plan.RepairImage || plan.ScanFiles) && SystemHistoryReader.RepairBlocked() is string blockedBeforeStart)
            { Status.Text = blockedBeforeStart + " No selected maintenance task started."; Output(Status.Text); return; }
            var clock = Stopwatch.StartNew();
            var result = await MaintenanceRunner.RunAsync(plan, new WindowsOperations(Output), Output, () => stopRequested);
            clock.Stop();
            RunSummaryText.Text = RunSummary.Format(result, clock.Elapsed, before, DriveSpaceSnapshot.Capture()) + RunComparison.Format(conditionsBefore, await RunConditionsSnapshot.CaptureAsync(windowLifetime.Token));
            SummaryExpander.Visibility = Visibility.Visible; SummaryExpander.IsExpanded = false;
            ShowActivityRunSummary(result, clock.Elapsed);
            Output(RunSummaryText.Text);
            Status.Text = result.Stopped ? "Queue stopped after current task." : result.Failed > 0 ? $"Finished with {result.Failed} failed/skipped tasks. Review activity." : "Tasks finished. Review repair output for findings.";
            if (result.RestartScheduled) Status.Text = "Restart countdown running. Save work or click Cancel restart.";
            Output($"{Status.Text} File entries skipped: {result.SkippedEntries}. No claim of repair success is made beyond the command output.");
            Log("Saved run: " + session.FilePath);
            if (session.Error is not null) Log("Log write warning: " + session.Error);
            NotifyCompletion(session.Error is null ? CompletionNotices.From(result) : CompletionNotice.NeedsReview);
        }
        catch (Exception ex) { Status.Text = "Unable to complete maintenance."; Log(ex.Message); NotifyCompletion(CompletionNotice.NeedsReview); }
        finally { estimateCache.Clear(); SetCareRunning(false);SetBusy(false); RefreshHistory(); }
    }
    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var plan = SelectedPlan();
        if (!plan.CleanupAreas().Any()) { Status.Text = "Select a file cleanup task first."; return; }
        stopRequested = false; SetBusy(true); ShowSidebarResults();
        PreviewRows.Visibility = Visibility.Visible;
        try
        {
            long bytes = 0; int count = 0;
            var rows = new List<CleanupPreviewRow>();
            foreach (var area in plan.CleanupAreas())
            {
                if (stopRequested) break;
                var preview = await Task.Run(() => CleanupPreviewService.Scan(area, plan.MinimumAgeDays,preferences.ShowTechnicalNames));
                rows.Add(preview); PreviewRows.ItemsSource = rows.ToArray();
                bytes += preview.Bytes; count += (int)Math.Min(int.MaxValue - count, preview.Files);
                Log($"Preview {area}: {preview.Files:N0} eligible entries; {preview.Bytes:N0} bytes; {preview.Skipped} skipped entries. {preview.Note}");
                foreach (var path in preview.Paths.Take(60)) Log(path);
                if (preview.Paths.Count > 60) Log("First 60 paths shown. Running rescans the selected roots.");
            }
            Status.Text = $"Preview only: {count:N0} files, {bytes / 1048576.0:N2} MB. Nothing deleted.";
        }
        catch (Exception ex) { Status.Text = "Preview failed."; Log(ex.Message); }
        finally { stopRequested = false; SetBusy(false); }
    }
    private async void HealthScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return; SetBusy(true); ShowSidebarResults(); Status.Text = "Reading health indicators...";
        try { Activity.Text = await HealthScanner.ScanAsync(wingetCheckedUtc is null ? null : wingetUpdates.Count, wingetCheckedUtc, TestMode ? null : HealthHistoryFile); ShowHealthSteps(HealthScanner.LastFindings); Status.Text = "Health snapshot complete. No settings changed." + (HealthSteps.Items.Count > 0 ? " Next-step buttons are on the Overview page." : ""); }
        catch (Exception ex) { Log("Health scan could not finish: " + ex.Message); }
        finally { SetBusy(false); }
    }
    // Reads the list off the UI thread; only the newest request is shown. note replaces the summary line when given.
    private int startupListVersion;
    private async void RefreshStartupApps(string? note = null)
    {
        int version = ++startupListVersion; string location = StartupLocation;
        try
        {
            IReadOnlyList<StartupItem> all = TestMode ? Array.Empty<StartupItem>() : await StaWork.Run(() => StartupManager.List(Log, location));
            if (version != startupListVersion) return;
            var entries=all.Where(item=>item.Scope==location).ToArray();entries=MarkNewStartupEntries(entries,location,out int newEntries);StartupEntries.ItemsSource = entries; StartupCommand.Text = "Select an entry to review its stored command. Commands are never launched here.";StartupListStatus.Text=note??(entries.GroupBy(x=>x.Id).Any(g=>g.Count()>1)?"A live entry and saved backup overlap. Review the details; conflicting values are never overwritten. ":"")+$"{entries.Length} startup entries. On means an entry is present, not that Windows guarantees it will start."+StartupSeen.Summary(newEntries)+(!admin?" Run as administrator to change these switches.":"");
        }
        catch (Exception ex) { if (version == startupListVersion) Log("Startup list unavailable: " + ex.Message); }
    }
    private void StartupAppsRefresh_Click(object sender, RoutedEventArgs e) => RefreshSelectedStartupLocation();
    private void StartupSelection_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    { if (StartupEntries.SelectedItem is StartupItem item) StartupCommand.Text = $"{item.Name}\n{item.Scope} - {item.State}\n{item.Command}"; ShowStartupDelay(); }
    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if(sender is not System.Windows.Controls.CheckBox toggle || toggle.DataContext is not StartupItem item)return;
        bool requested=toggle.IsChecked==true;
        toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,item.Enabled);
        if(requested&&!item.Enabled&&StartupDelayFor(item) is int delayed){StartupListStatus.Text=$"'{item.Name}' starts {DelayedStartup.DelayLabel(delayed)} after sign-in through RMPCS. Choose No delay and Apply delay to restore its normal entry.";return;}
        try
        {
            var outcome=StartupSwitchFlow.Change(item,requested,CanChangeStartup&&!TestMode&&item.Scope==StartupLocation,
                ()=>Confirm($"Turn {(requested?"on":"off")} the startup entry for '{item.Name}'?\n{item.ScopeLabel}\n\n{item.Command}\n\n"+(requested?"Restore the original entry saved by RMPCS. This can allow the app to start at the next sign-in; it will not be launched now.":"A protected backup is kept so you can turn it back on. The running app will not be stopped. Turn off only entries you recognize; vendor utilities may provide hardware features.")),
                StartupManager.Disable,StartupManager.Restore);
            if(outcome==StartupSwitchResult.Changed){Log("Startup entry " +(requested?"restored: ":"disabled with backup: ")+item.Name);RefreshStartupApps();}
            else StartupListStatus.Text=outcome==StartupSwitchResult.Denied?"Administrator access is required to change startup entries.":"No startup entry was changed.";
        }
        catch(Exception ex){Log("Startup change could not be completed: "+ex.Message);RefreshStartupApps("Change could not be confirmed. Review the refreshed entry and its details. "+ex.Message);}
    }
    private void ShowStartup_Click(object sender,RoutedEventArgs e)=>ShowPage("Startup");
    private void MainTabs_Changed(object sender,System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if(!ReferenceEquals(e.Source,MainTabs)||RunButton is null)return;
        RunButton.Visibility=MainTabs.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        SyncSidebarPage();
        TrackSection();
        if(MainTabs.SelectedIndex==3&&!busy&&!TestMode)RefreshSelectedStartupLocation();
        if(MainTabs.SelectedIndex==5&&!busy&&!TestMode)RefreshAppStartup();
    }
    private void Stop_Click(object sender, RoutedEventArgs e) {if(fileWorkCancel is not null){fileWorkCancel.Cancel();StopButton.IsEnabled=false;FileToolsStatus.Text=CacheStatus.Text="Stopping at the next safe boundary; completed removals remain permanent.";return;}stopRequested = true; StopButton.IsEnabled = false; Log("Stopping after current task; DHCP renewal is still attempted after release."); }
    // Task Scheduler COM can take seconds on a busy PC, so the reads run off the UI thread; only the newest result is shown.
    private int automationVersion;
    private async void RefreshAutomation()
    {
        int version = ++automationVersion;
        try
        {
            automationStatusKnown=false;
            var (startup, state) = await StaWork.Run(() => (AppStartupService.Read(), TaskSchedulerService.Read(false)));
            if (version != automationVersion) return;
            StartupStatus.Text = startup.Enabled ? "On: RMPCS opens when you sign in." : "Off: RMPCS doesn't open when you sign in.";
            ScheduleStatus.Text = state.Status; ShowScheduleHistory();
            automationStatusKnown=true;
            scheduleEnabled=state.Status.StartsWith("Enabled",StringComparison.Ordinal);ScheduleEnabledSwitch.IsChecked=scheduleEnabled;ScheduleEnabledSwitch.IsEnabled=admin&&!busy&&TaskSchedulerService.IsInstalled;SaveScheduleButton.IsEnabled=scheduleEnabled&&ScheduleEnabledSwitch.IsEnabled;
            if (state.Xml is not null)
            {
                // A task edited outside RMPCS (extra trigger, changed arguments) must not hide the
                // known enabled/disabled state: keep both switches usable so the schedule can be turned off.
                ScheduleOptions options;
                try { options = TaskSchedulerService.ParseOptions(state.Xml); }
                catch (InvalidDataException)
                {
                    ScheduleStatus.Text = state.Status + "\nThe saved schedule was changed outside RMPCS, so its settings could not be shown. Turn it off, or review the form and save to replace it.";
                    return;
                }
                Frequency.SelectedIndex = options.Frequency == ScheduleFrequency.Daily ? 0 : 1;
                WeekDay.SelectedIndex = (int)options.Day; SetScheduleTime(options.Hour, options.Minute);
                ScheduleProfile.SelectedIndex = options.Repair ? 1 : 0; IdleOnly.IsChecked = options.RequireIdle; AcOnly.IsChecked = options.RequireAc;
                StartWindowChoice.SelectedIndex = Array.IndexOf(new[] { 0, 60, 120, 240 }, options.StartWindowMinutes);
                WorkloadDeferChoice.SelectedIndex = Array.IndexOf(new[] { 0, 15, 30, 60 }, options.WorkloadDeferMinutes);
            }
        }
        catch (Exception ex) { if (version != automationVersion) return; StartupStatus.Text = ScheduleStatus.Text = "Status unavailable: " + ex.Message;automationStatusKnown=false;ScheduleEnabledSwitch.IsEnabled=SaveScheduleButton.IsEnabled=false; }
    }
    private void ChangeAutomation(Action action)
    {
        if (!admin || busy) return;
        try { action(); Log("Automation settings updated."); } catch (Exception ex) { Dialogs.Show(this, ex.Message, "Automation not changed", MessageBoxButton.OK, MessageBoxImage.Information); }
        RefreshAutomation();
    }
    private void StartupOn_Click(object sender, RoutedEventArgs e) => OpenAppStartupSettings();
    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshAutomation();
    private void RefreshHistory()
    {
        try { HistoryFiles.ItemsSource = SessionLog.List().Select(p => new FileInfo(p)).ToArray(); if (HistoryFiles.Items.Count > 0) HistoryFiles.SelectedIndex = 0; }
        catch (Exception ex) { Log("History unavailable: " + ex.Message); }
    }
    private void HistoryRefresh_Click(object sender, RoutedEventArgs e) => RefreshHistory();
    private void LoadHistory_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryFiles.SelectedItem is not FileInfo file) return;
        try { Activity.Text = SessionLog.Read(file.FullName); Status.Text = "Saved run: " + file.Name; ShowSidebarResults(); } catch (Exception ex) { Log(ex.Message); }
    }
    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { FileName = $"RMPCS-{DateTime.Now:yyyyMMdd-HHmmss}.txt", Filter = "Text log (*.txt)|*.txt" };
        if (dialog.ShowDialog(this) == true) try { File.WriteAllText(dialog.FileName, Activity.Text); Log("Activity exported."); } catch (Exception ex) { Log("Export failed: " + ex.Message); }
    }
    private async void AbortRestart_Click(object sender, RoutedEventArgs e)
    {
        if (!Confirm("Cancel the PC's pending Windows restart or shutdown?\n\nThis can also cancel one scheduled by another application.", "Cancel restart", true)) return;
        AbortRestartButton.IsEnabled = false;
        try { int exit = await new WindowsOperations(Log).RunAsync(SystemCommand.AbortRestart); Log(exit == 0 ? "Pending restart cancelled." : "No restart cancelled; review exit code."); }
        catch (Exception ex) { Log(ex.Message); }
        finally { AbortRestartButton.IsEnabled = true; }
    }
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (SessionEnding) { RememberPlacement(); return; }
        if (DesktopPolicy.HideOnClose(tray?.Available == true && preferences.CloseToTray, exitRequested, TestMode)) { e.Cancel = true; HideToTray(); return; }
        if (busy) { e.Cancel = true; Dialogs.Show(this, "Wait for the active task to finish. Stop after current task prevents later tasks from starting.", "Task running"); return; }
        // The title-bar close exits when close-to-tray is off; ask first if that is turned on (RequestExit has already asked).
        if (!exitRequested && !ExitConfirmed()) { e.Cancel = true; return; }
        RememberPlacement();
    }
}
