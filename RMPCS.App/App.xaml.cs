using System.Security.Principal;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class App : Application
{
    private TrayService? tray;
    private DesktopSession? desktop;
    private readonly CancellationTokenSource watchdogStop = new();
    protected override void OnExit(ExitEventArgs e)
    { ThemeManager.Dispose(); tray?.Dispose(); desktop?.Dispose(); base.OnExit(e); }
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    { if (MainWindow is MainWindow window) window.SessionEnding = true; base.OnSessionEnding(e); }
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool checkMode = false;
#if DEVELOPMENT_CHECKS
        checkMode = IsDevelopmentCheck(e.Args);
#endif
        bool scheduled = e.Args.Length > 0 && e.Args[0].StartsWith("--scheduled-", StringComparison.Ordinal);
        // The problem reporter goes in first, so a failure in any startup branch is recorded instead of lost.
        // Self-check modes keep default behavior so a failing check can never be swallowed.
        if (!checkMode) ProblemReporter.Install(this, quiet: scheduled);
        try { await StartAsync(e, checkMode, scheduled); }
        catch (Exception ex)
        {
            if (!checkMode)
            {
                string? saved = ProblemReporter.Save("Startup failed (RMPCS closed)", ex.ToString());
                if (scheduled) CompletionRelay.Send(CompletionNotice.NeedsReview);
                else try { Dialogs.Show("RMPCS could not start: " + ex.GetBaseException().Message + (saved is null ? "" : "\n\nA problem report was saved on this PC:\n" + saved), "RMPCS"); } catch { }
            }
            Shutdown(1);
        }
    }
    private async Task StartAsync(StartupEventArgs e, bool checkMode, bool scheduled)
    {
        // Also fail closed when the managed DLL is invoked through dotnet, bypassing the native manifest.
        if (!InstallLaunchPolicy.CanRun(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)))
        {
            MessageBox.Show("Rusty's PC Toolkit requires administrator access. Open RMPCS.exe and approve the Windows permission prompt. If you cancel, RMPCS will not start.", "Administrator access required", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(740);
            return;
        }
        // Defense in depth for the elevated process (see LoaderEnvironment): never keep running elevated with loader overrides set.
        IReadOnlyList<string> loaderOverrides = checkMode ? Array.Empty<string>() : LoaderEnvironment.BlockedVariables();
        if (loaderOverrides.Count > 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (scheduled)
            {
                try { using var refused = new SessionLog("Scheduled start refused"); refused.Write(LoaderEnvironment.Message(loaderOverrides)); } catch { }
                CompletionRelay.Send(CompletionNotice.NeedsReview);
            }
            else MessageBox.Show(LoaderEnvironment.Message(loaderOverrides), "RMPCS did not start", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }
#if DEVELOPMENT_CHECKS
        if (await RunEarlyCheckAsync(e)) return;
#endif
        if((e.Args.Length==1 && e.Args[0] is "--sensor-setup" or "--sensor-setup-and-open")||(e.Args.Length==3&&e.Args[0]=="--sensor-setup"&&e.Args[1]=="--redist"))
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;ThemeManager.Initialize();ThemeManager.Apply(new());int code=1;
            try
            {
                if(e.Args.Length==3){string path=System.IO.Path.GetFullPath(e.Args[2]);_=SafeFileScope.LocalFolder(path);SensorComponents.AssertPath(path);SensorComponents.OfflineRedist=path;}
                code=await SensorSetupWindow.OpenAsync();
                if(e.Args[0]=="--sensor-setup-and-open" && code!=3010)
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory});
            }
            catch(Exception ex){Dialogs.Show("Optional sensor setup could not complete. RMPCS remains installed. Open Monitoring > System overlay > Temperature sources to retry.\n\n"+ex.Message,"RMPCS sensor setup");}
            Shutdown(code);return;
        }
        if (e.Args.Length > 0 && e.Args[0].StartsWith("--scheduled-", StringComparison.Ordinal))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exit = 1;
            try
            {
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) throw new InvalidOperationException("Scheduled care requires administrator rights.");
                if (!TaskSchedulerService.IsInstalled) throw new InvalidOperationException("Scheduled care only runs from the protected installed copy.");
                if (!ScheduleLaunch.TryParse(e.Args, out var launch)) throw new InvalidOperationException("Invalid scheduled launch arguments.");
                using var log = new SessionLog(e.Args[0]);
                void Defer(ScheduledAdmissionDecision decision)
                {
                    log.Write(decision.Reason ?? "Skipped: admission could not be verified. No maintenance started.");
                    // A deliberate pause (or unreadable pause preference) is quiet.
                    if (!decision.Quiet) CompletionRelay.Send(log.Error is null ? CompletionNotice.Deferred : CompletionNotice.NeedsReview);
                }
                var deferralClock = System.Diagnostics.Stopwatch.StartNew();
                TimeSpan Elapsed() => deferralClock.Elapsed;
                var preflight = await ScheduledStartGuard.MayStartAsync(launch, log.Write, Elapsed);
                if (!preflight.Allowed) { Defer(preflight); Shutdown(log.Error is null ? 0 : 1); return; }
                using var lease = RunLease.Acquire();
                if (lease is null) { log.Write("Skipped: another maintenance session is active."); CompletionRelay.Send(CompletionNotice.Skipped); exit = 0; }
                else
                {
                    var plan = launch.Repair ? MaintenancePlan.Care : MaintenancePlan.Light;
                    var timing = ScheduledAdmission.CheckTiming(launch, SettingsStore.CarePaused, () => DateTime.Now);
                    if (!timing.Allowed) { Defer(timing); Shutdown(log.Error is null ? 0 : 1); return; }
                    if (launch.Repair && SystemHistoryReader.RepairBlocked() is string earlyBlock)
                    { Defer(ScheduledAdmissionDecision.Defer("Skipped: " + earlyBlock + " No maintenance started.")); Shutdown(log.Error is null ? 0 : 1); return; }
                    var before = DriveSpaceSnapshot.Capture(); var conditionsBefore = await RunConditionsSnapshot.CaptureAsync(CancellationToken.None);
                    log.Write("Selected maintenance plan (not started):\n" + plan.Describe());
                    // Do not reuse the initial quiet sample: the condition
                    // snapshot may have taken twenty seconds. Repeat the same
                    // bounded probe with the original monotonic wait budget.
                    var fresh = await ScheduledStartGuard.CaptureAsync(launch, Elapsed);
                    timing = ScheduledAdmission.CheckTiming(launch, SettingsStore.CarePaused, () => DateTime.Now);
                    if (!timing.Allowed) { Defer(timing); Shutdown(log.Error is null ? 0 : 1); return; }
                    if (!fresh.Decision.Allowed) { Defer(fresh.Decision); Shutdown(log.Error is null ? 0 : 1); return; }
                    var ready = ScheduledWorkloadAdmission.CheckEvidence(launch, fresh.Evidence, Elapsed);
                    if (!ready.Allowed) { Defer(ready); Shutdown(log.Error is null ? 0 : 1); return; }
                    var clock = new System.Diagnostics.Stopwatch();
                    Task<MaintenanceResult> admittedRun;
                    // Recheck pause, window, servicing, selected idle/AC and
                    // recent workload evidence; dispatch under the same short
                    // admission lease used by the pause writer. No await under this lease.
                    using (var admission = CareAdmissionLease.TryAcquire(CareAdmissionLease.Name))
                    {
                        if (admission is null)
                        {
                            Defer(ScheduledAdmissionDecision.Defer("Skipped: automatic-care admission is busy. No maintenance started."));
                            Shutdown(log.Error is null ? 0 : 1); return;
                        }
                        var final = ScheduledAdmission.CheckFinal(launch, SettingsStore.CarePaused, () => DateTime.Now,
                            SystemHistoryReader.RepairBlocked, Elapsed, fresh.Evidence, WorkloadProbe.ReadStartConditions);
                        if (!final.Allowed) { Defer(final); Shutdown(log.Error is null ? 0 : 1); return; }
                        clock.Start();
                        admittedRun = MaintenanceRunner.RunAsync(plan, new WindowsOperations(log.Write), log.Write);
                    }
                    var result = await admittedRun;
                    clock.Stop();
                    log.Write(RunSummary.Format(result, clock.Elapsed, before, DriveSpaceSnapshot.Capture()) + RunComparison.Format(conditionsBefore, await RunConditionsSnapshot.CaptureAsync(CancellationToken.None)));
                    log.Write($"Completed: {result.Failed} failed tasks; {result.SkippedEntries} file entries skipped. Review repair command output.");
                    exit = result.Failed == 0 && log.Error is null ? 0 : 1;
                    CompletionRelay.Send(log.Error is null ? CompletionNotices.From(result) : CompletionNotice.NeedsReview);
                }
            }
            catch (Exception ex)
            {
                try { using var failure = new SessionLog("Scheduled startup failure"); failure.Write(ex.ToString()); } catch { }
                CompletionRelay.Send(CompletionNotice.NeedsReview);
            }
            Shutdown(exit); return;
        }
        ThemeManager.Initialize();
#if DEVELOPMENT_CHECKS
        var checks = UiCheckModes.Parse(e.Args);
        if(checks.themeCheck)
        {
            try {checks.EarlyDialogVerified=Dialogs.VerifyEarlyDialog();if(!checks.EarlyDialogVerified)throw new InvalidOperationException("Startup dialog state was not restored.");}
            catch(Exception ex){System.IO.File.WriteAllText(e.Args[1],"Startup dialog check failed: "+ex.Message);Shutdown(1);return;}
        }
        bool test = checks.Any, showTray = checks.ShowsTray, traySmoke = checks.traySmoke;
#else
        bool test = false, showTray = true, traySmoke = false;
#endif
        if (!test) { ProblemReporter.StartWatchdog(Dispatcher, watchdogStop.Token); Exit += (_, _) => watchdogStop.Cancel(); }
        if (!test)
        {
            try { AppData.MigrateLegacy(); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException) { System.Diagnostics.Debug.WriteLine("RMPCS data folder: " + ex.Message); }
            try { AppStartupService.MigrateOwnedCommands(); }
            catch (Exception ex) { Dialogs.Show("Windows startup could not be updated for administrator launch. Reapply it in Settings > Window & tray > Windows startup.\n\n" + ex.Message, "RMPCS startup"); }
            try
            {
                desktop = new DesktopSession(activateExisting: !AppStartupPolicy.IsManualTrayLaunch(e.Args));
                if (!desktop.IsOwner) { Shutdown(); return; }
            }
            catch (Exception ex) { Dialogs.Show("RMPCS could not establish its desktop session: " + ex.Message, "RMPCS"); Shutdown(1); return; }
        }
        var window = new MainWindow(test); MainWindow = window;
#if DEVELOPMENT_CHECKS
        if (checks.preview && e.Args.Length >= 3 && int.TryParse(e.Args[2], out int tab) && tab >= 0 && tab < window.MainTabs.Items.Count) window.MainTabs.SelectedIndex = tab;
        if(checks.preview)window.PreviewAppearance(e.Args.Length>=4?e.Args[3]:"Light",e.Args.Length>=5?e.Args[4]:"Crimson Red",e.Args.Length>=6&&e.Args[5]=="compact",e.Args.Length>=6&&e.Args[5]=="sidebar",e.Args.Length==7?e.Args[6]:"Barlow");
#endif
        if (showTray)
        {
            try { tray = new TrayService(window.ShowFromTray, window.RequestExit, window.NotifyCompletion, window.ToggleOverlayFromTray, window.BuildTrayMenuItems, window.ToggleWindowFromTray, checkUpdates: window.CheckUpdatesFromTray, carePaused: window.CarePausedForTray, toggleCarePause: window.ToggleCarePauseFromTray, canHideWindow: window.CanHideWindowFromTray, openSettings: window.OpenSettingsFromTray); window.AttachTray(tray); }
            catch (Exception ex) { window.TrayUnavailable(); if (traySmoke && e.Args.Length == 2) System.IO.File.WriteAllText(e.Args[1], "Tray creation failed: " + ex); }
        }
        desktop?.Listen(() => Dispatcher.BeginInvoke(window.ShowFromTray));
        window.Closed += (_, _) => Shutdown();
        if (DesktopPolicy.StartHidden(e.Args, window.StartInTrayPreference) && tray?.Available == true && !test)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            window.StartOverlayForApplicationLaunch(hidden: true);
            window.CheckAdministrator(false);
            window.BeginAutomaticUpdateCheck();
            return;
        }
        bool contentHandled = false;
        window.ContentRendered += (_, _) =>
        {
            if (contentHandled) return;
            contentHandled = true;
#if DEVELOPMENT_CHECKS
            if (test) { RunWindowCheck(window, e, checks); return; }
#endif
            // First-run setup goes first so its update-check choice applies to this launch.
            window.OfferSetupWizardOnLaunch();
            window.CheckAdministrator(); window.BeginAutomaticUpdateCheck();
        };
        window.Show();
    }
}
