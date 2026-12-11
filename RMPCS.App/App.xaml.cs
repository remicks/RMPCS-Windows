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
        // Also fail closed when the managed DLL is invoked through dotnet, bypassing the native manifest.
        if (!InstallLaunchPolicy.CanRun(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)))
        {
            MessageBox.Show("Rusty's PC Toolkit requires administrator access. Open RMPCS.exe and approve the Windows permission prompt. If you cancel, RMPCS will not start.", "Administrator access required", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(740);
            return;
        }
        if(e.Args.Length==3&&e.Args[0]=="--offline-redist-check")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await SensorComponents.VerifyOfflinePackagesAsync(e.Args[1],e.Args[2]);Shutdown(0);}catch(Exception ex){System.IO.File.WriteAllText(e.Args[2],"Offline package checks failed: "+ex.Message);Shutdown(1);}return;
        }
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
        if (e.Args.Length == 3 && e.Args[0] == "--sensor-package-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                using var file = new System.IO.FileStream(e.Args[1],System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read);
                SensorComponents.CheckHash(file,SensorComponents.DriverHash);
                file.Position=0;SensorComponents.VerifyDriverSignature(e.Args[1],file.SafeFileHandle.DangerousGetHandle());
                System.IO.File.WriteAllText(e.Args[2],"Pinned PawnIO setup SHA-256, Authenticode trust/revocation and verified leaf publisher checks passed. No executable launched, driver installed, hardware read or system setting changed.\n");Shutdown(0);
            }
            catch(Exception ex){System.IO.File.WriteAllText(e.Args[2],"Sensor package verification failed: "+ex.Message);Shutdown(1);}
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--monitor-read-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var probe = new MonitorProbe(); var options = new OverlayPreferences();
                var first = await Task.Run(() => probe.Read(options)); await Task.Delay(1100);
                var sample = await Task.Run(() => probe.Read(options)); var reading = Monitoring.Read(first, sample);
                int available = new[] { reading.Cpu is not null, reading.MemoryPercent is not null, reading.DownloadBytes is not null, reading.DiskFree is not null, reading.UptimeMilliseconds >= 0 }.Count(value => value);
                System.IO.File.WriteAllText(e.Args[1], $"Local monitoring read check completed: {available}/5 metric groups available. Values, adapter identities and paths were not saved. No network requests, settings, privileged actions or maintenance invoked.\n");
                Shutdown(0);
            }
            catch { System.IO.File.WriteAllText(e.Args[1], "Local monitoring read check failed. No maintenance invoked."); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--drive-read-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var drives = await Task.Run(DriveOptimizationService.Discover);
                string reasons = string.Join("\n", drives.GroupBy(d => d.Note).Select(g => $"{g.Count()} volume(s): {g.Key}"));
                System.IO.File.WriteAllText(e.Args[1], $"Read-only native drive discovery completed: {drives.Count} fixed volumes, {drives.Count(d => DriveOptimization.Availability(d).Analyze)} eligible. Device identities and paths not saved. No optimizer, repair, filesystem write, preferences or maintenance invoked.\n{reasons}\n");
                Shutdown(0);
            }
            catch { System.IO.File.WriteAllText(e.Args[1], "Read-only native drive discovery failed. No optimizer invoked."); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--diagnostic-read-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                string report = await DiagnosticsService.StabilityAsync(7);
                var sample = await WorkloadProbe.SampleAsync().WaitAsync(TimeSpan.FromSeconds(10));
                // Persist only validation status, never the underlying event/resource details.
                System.IO.File.WriteAllText(e.Args[1], $"Stability metadata read completed ({report.Length} characters; report not saved). Workload probe completed. Decision: {WorkloadRules.DeferReason(sample) ?? "signals allowed a start"}. No network tests, restore creation, preferences or maintenance were invoked.\n");
                Shutdown(0);
            }
            catch { System.IO.File.WriteAllText(e.Args[1], "Read-only diagnostic check failed."); Shutdown(1); }
            return;
        }
        if (e.Args.Length == 1 && e.Args[0] == "--backup-acl-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { StartupBackupSecurity.VerifyDescriptor(); Shutdown(0); } catch { Shutdown(1); }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--read-only-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                string report = await HealthScanner.ScanAsync();
                var warnings = new List<string>();
                var entries = StartupManager.List(warnings.Add);
                string extra;
                try { var points = await RestorePoints.ListAsync(); var runs = RMPCS.App.MainWindow.ReadScheduledRuns(); extra = $"\nRestore points listed read-only: {points.Count}" + (points.Count > 0 ? $" (newest {points[0].CreatedUtc:u}, {points[0].Type})" : "") + $". Scheduled runs found in logs: {runs.Count}." + (runs.Count > 0 ? $" Newest: {runs[0].Started:u} {runs[0].Outcome}." : "");
                    var (boots, slow, bootError) = RMPCS.App.MainWindow.ReadBootPerformance(); var grouped = BootPerformance.Group(slow, RMPCS.App.MainWindow.StartupProgramNames());
                    extra += $"\nStart timing log: {boots.Count} starts, {slow.Count} slow-start records" + (bootError is null ? "" : $" (read error: {bootError})") + ". " + BootPerformance.Summary(boots, grouped, DateTime.UtcNow) + (grouped.Count > 0 ? " Top: " + string.Join("; ", grouped.Take(5).Select(g => $"{g.Kind} {g.Display} x{g.Times} +{g.Delay}{(g.InStartupList ? " [startup]" : "")}")) : ""); }
                catch (Exception ex) { extra = "\nRestore point or schedule history read failed: " + ex.Message; }
                try
                {
                    var (crashEvents, _, crashWarnings) = SystemHistoryReader.CollectCrashes(30); var (drives, counters) = DriveHealthReader.Read(true);
                    var snapshot = HealthHistory.Snapshot(DateTime.UtcNow, [], drives, crashEvents);
                    extra += $"\nCrash records (30 days): {crashEvents.Count}, read warnings {crashWarnings.Count}. Patterns: {CrashPatterns.Groups(crashEvents).Count} repeated app/module pairs, {CrashPatterns.Shared(crashEvents).Count} shared modules.\n" + CrashPatterns.Format(crashEvents)
                        + $"Drive counters read: {counters}; snapshot (not saved): " + string.Join("; ", snapshot.Drives.Select(d => $"{d.Name} health {d.Health}, wear {d.Wear?.ToString() ?? "n/a"}, read errors {d.ReadErrors?.ToString() ?? "n/a"}, uncorrected {d.Uncorrected?.ToString() ?? "n/a"}"));
                }
                catch (Exception ex) { extra += "\nCrash pattern or drive counter read failed: " + ex.Message; }
                try
                {
                    var (av, avError) = (ProtectionReader.ReadAntivirus(), (string?)null); var volumes = ProtectionReader.ReadEncryption(); var (optimizations, optError) = ProtectionReader.ReadOptimizations();
                    extra += $"\nAntivirus: Defender {(av.Defender is null ? "not read" : $"mode {av.Defender.Mode}, real-time {av.Defender.RealTime}, signatures {av.Defender.SignatureAgeDays} d, quick scan {av.Defender.QuickScanAgeDays} d")}; Security Center products: {string.Join(", ", av.Products.Select(p => $"{p.Name} on={p.Enabled} current={p.UpToDate}"))}."
                        + $"\nEncryption volumes: {string.Join(", ", volumes.Select(v => $"{v.Drive} protection {v.Protection} conversion {v.Conversion}"))}; batteries: {ProtectionReader.ReadBatteries().Count}."
                        + $"\nOptimization log: {optimizations.Count} records{(optError is null ? "" : " (" + optError + ")")}.\n" + OptimizationHistory.Summary(optimizations, DateTime.UtcNow) + "\nWi-Fi: " + WifiReport.Describe(ProtectionReader.ReadWifi(), DateTime.UtcNow);
                }
                catch (Exception ex) { extra += "\nProtection, optimization or Wi-Fi read failed: " + ex.Message; }
                System.IO.File.WriteAllText(e.Args[1], $"Health scan completed without maintenance. Report characters: {report.Length}. Startup inventory read completed; no entries changed. Read warnings: {warnings.Count}.{extra}\n\n" + report);
                Shutdown(0);
            }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Read-only check failed: " + ex.Message); Shutdown(1); }
            return;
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
                // A deliberate pause sends no tray notice: the user asked for quiet. Unknown pause state skips, like other unknown start signals.
                bool? carePaused = SettingsStore.CarePaused();
                if (carePaused != false)
                {
                    log.Write(carePaused is null ? CarePause.UnreadableMessage : CarePause.SkippedMessage);
                    Shutdown(log.Error is null ? 0 : 1); return;
                }
                if (!await ScheduledStartGuard.MayStartAsync(launch, log.Write)) { CompletionRelay.Send(log.Error is null ? CompletionNotice.Deferred : CompletionNotice.NeedsReview); Shutdown(log.Error is null ? 0 : 1); return; }
                using var lease = RunLease.Acquire();
                if (lease is null) { log.Write("Skipped: another maintenance session is active."); CompletionRelay.Send(CompletionNotice.Skipped); exit = 0; }
                else
                {
                    var plan = launch.Repair ? MaintenancePlan.Care : MaintenancePlan.Light;
                    log.Write(plan.Describe());
                    if ((plan.RepairImage || plan.ScanFiles) && RMPCS.App.MainWindow.RepairRestartWarning() is string restartFirst) log.Write("Warning: " + restartFirst);
                    var before = DriveSpaceSnapshot.Capture(); var conditionsBefore = await RunConditionsSnapshot.CaptureAsync(CancellationToken.None);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var result = await MaintenanceRunner.RunAsync(plan, new WindowsOperations(log.Write), log.Write);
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
        bool smoke = e.Args.Contains("--smoke-test");
        bool preview = e.Args.Length is >= 2 and <= 7 && e.Args[0] == "--ui-preview";
        bool traySmoke = e.Args.Length is 1 or 2 && e.Args[0] == "--tray-smoke-test";
        bool themeCheck = e.Args.Length==2 && e.Args[0]=="--theme-ui-check";
        bool sidebarCheck = e.Args.Length == 2 && e.Args[0] == "--sidebar-ui-check";
        bool presentationCheck = e.Args.Length == 2 && e.Args[0] == "--presentation-ui-check";
        bool driveCheck = e.Args.Length == 2 && e.Args[0] == "--drive-ui-check";
        bool monitoringCheck = e.Args.Length == 2 && e.Args[0] == "--monitor-ui-check";
        bool wizardCheck = e.Args.Length == 2 && e.Args[0] == "--setup-wizard-ui-check";
        bool trayCheck = e.Args.Length == 2 && e.Args[0] == "--tray-menu-ui-check";
        bool fileToolsCheck=e.Args.Length==2&&e.Args[0]=="--file-tools-ui-check";
        bool earlyDialogVerified=false;
        if(themeCheck)
        {
            try {earlyDialogVerified=Dialogs.VerifyEarlyDialog();if(!earlyDialogVerified)throw new InvalidOperationException("Startup dialog state was not restored.");}
            catch(Exception ex){System.IO.File.WriteAllText(e.Args[1],"Startup dialog check failed: "+ex.Message);Shutdown(1);return;}
        }
        bool test = smoke || preview || traySmoke || themeCheck || sidebarCheck || presentationCheck || driveCheck || monitoringCheck || wizardCheck || trayCheck || fileToolsCheck;
        if (!test) { ProblemReporter.Install(this); ProblemReporter.StartWatchdog(Dispatcher, watchdogStop.Token); Exit += (_, _) => watchdogStop.Cancel(); }
        if (!test)
        {
            try { AppData.MigrateLegacy(); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException) { System.Diagnostics.Debug.WriteLine("RMPCS data folder: " + ex.Message); }
            try { AppStartupService.MigrateOwnedCommands(); }
            catch (Exception ex) { Dialogs.Show("Windows startup could not be updated for administrator launch. Reapply it in Settings > Installation & automation.\n\n" + ex.Message, "RMPCS startup"); }
            try
            {
                desktop = new DesktopSession();
                if (!desktop.IsOwner) { Shutdown(); return; }
            }
            catch (Exception ex) { Dialogs.Show("RMPCS could not establish its desktop session: " + ex.Message, "RMPCS"); Shutdown(1); return; }
        }
        var window = new MainWindow(test); MainWindow = window;
        if (preview && e.Args.Length >= 3 && int.TryParse(e.Args[2], out int tab) && tab >= 0 && tab < window.MainTabs.Items.Count) window.MainTabs.SelectedIndex = tab;
        if(preview)window.PreviewAppearance(e.Args.Length>=4?e.Args[3]:"Light",e.Args.Length>=5?e.Args[4]:"Crimson Red",e.Args.Length>=6&&e.Args[5]=="compact",e.Args.Length>=6&&e.Args[5]=="sidebar",e.Args.Length==7?e.Args[6]:"Barlow");
        if (!smoke && !preview && !themeCheck && !sidebarCheck && !presentationCheck && !driveCheck && !monitoringCheck && !wizardCheck && !trayCheck && !fileToolsCheck)
        {
            try { tray = new TrayService(window.ShowFromTray, window.RequestExit, window.NotifyCompletion, window.ToggleOverlayFromTray, window.BuildTrayMenuItems, window.ToggleWindowFromTray, checkUpdates: window.CheckUpdatesFromTray, carePaused: window.CarePausedForTray, toggleCarePause: window.ToggleCarePauseFromTray); window.AttachTray(tray); }
            catch (Exception ex) { window.TrayUnavailable(); if (traySmoke && e.Args.Length == 2) System.IO.File.WriteAllText(e.Args[1], "Tray creation failed: " + ex); }
        }
        desktop?.Listen(() => Dispatcher.BeginInvoke(window.ShowFromTray));
        window.Closed += (_, _) => Shutdown();
        if (DesktopPolicy.StartHidden(e.Args) && tray?.Available == true && !test)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            window.CheckAdministrator(false);
            window.BeginAutomaticUpdateCheck();
            return;
        }
        bool contentHandled = false;
        window.ContentRendered += async (_, _) =>
        {
            if (contentHandled) return;
            contentHandled = true;
            if(fileToolsCheck)
            {
                try{window.VerifyFileToolsUi(e.Args[1]);window.Close();}catch(Exception ex){System.IO.File.WriteAllText(e.Args[1],"File-tools UI check failed: "+ex.Message);Shutdown(1);}
            }
            else if (trayCheck)
            {
                try { window.VerifyTrayMenuUi(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Tray menu UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if (wizardCheck)
            {
                try { window.VerifySetupWizardUi(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Setup wizard UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if (monitoringCheck)
            {
                try { await window.VerifyMonitoringUiAsync(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Monitoring UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if (driveCheck)
            {
                try { window.VerifyDriveUi(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Drive UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if (presentationCheck)
            {
                try { window.VerifyPresentationUi(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Presentation UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if (sidebarCheck)
            {
                try { await window.VerifySidebarUiAsync(e.Args[1]); window.Close(); }
                catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Sidebar UI check failed: " + ex.Message); Shutdown(1); }
            }
            else if(themeCheck)
            {
                try { window.VerifyThemeUi(e.Args[1],earlyDialogVerified);window.Close(); }
                catch(Exception ex) {System.IO.File.WriteAllText(e.Args[1],"Theme UI check failed: "+ex.Message);Shutdown(1);}
            }
            else if (preview)
            {
                try
                {
                    if (e.Args.Length >= 6 && e.Args[5] == "sidebar") { await Task.Delay(250); window.UpdateLayout(); }
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(window);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using var stream = new System.IO.FileStream(e.Args[1], System.IO.FileMode.CreateNew); encoder.Save(stream);
                }
                catch { Shutdown(1); return; }
                window.Close();
            }
            else if (smoke) window.Close();
            else if (traySmoke)
            {
                void Report(string text) { if (e.Args.Length == 2) System.IO.File.WriteAllText(e.Args[1], text); }
                if (tray?.Available != true) { Report(tray?.Diagnostic ?? "Tray constructor unavailable"); Shutdown(1); return; }
                window.TestMode = false;
                window.Close(); // Exercise the real close-to-tray handler.
                if (window.IsVisible) { Report("Close did not hide window"); Shutdown(1); return; }
                window.ShowFromTray();
                window.WindowState = WindowState.Minimized;
                if (window.IsVisible) { Report("Minimize did not hide window"); Shutdown(1); return; }
                window.ShowFromTray(); tray.Status(TrayLook.Busy); tray.Status(TrayLook.Attention); tray.Status(TrayLook.Paused); tray.Status(TrayLook.Ready);
                tray.HandleLeftButtonMessage(0x202);
                if (window.IsVisible) { Report("Single tray click did not hide the window"); Shutdown(1); return; }
                tray.HandleLeftButtonMessage(0x203);
                if (window.IsVisible) { Report("Double-click down event caused an extra toggle"); Shutdown(1); return; }
                tray.HandleLeftButtonMessage(0x202);
                bool passed = window.IsVisible && window.WindowState == WindowState.Normal;
                Report(passed ? "Native tray registration, close/minimize-to-tray, single-click hide/show, double-click event filtering, restore and status checks passed. No maintenance performed." : "Window restore failed");
                Shutdown(passed ? 0 : 1);
            }
            else
            {
                // First-run setup goes first so its update-check choice applies to this launch.
                window.OfferSetupWizardOnLaunch();
                window.CheckAdministrator(); window.BeginAutomaticUpdateCheck();
            }
        };
        window.Show();
    }
}
