using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// Development self-check modes. They write reports to paths given on the command line, so this file is compiled
// only when DEVELOPMENT_CHECKS is defined (Debug builds and Build-Release.ps1's separate check build). The published
// app and the MSI never contain these modes.
internal sealed class UiCheckModes
{
    public bool smoke, preview, traySmoke, themeCheck, sidebarCheck, presentationCheck, driveCheck, monitoringCheck, wizardCheck, trayCheck, fileToolsCheck;
    public bool EarlyDialogVerified;
    public bool Any => smoke || preview || traySmoke || themeCheck || sidebarCheck || presentationCheck || driveCheck || monitoringCheck || wizardCheck || trayCheck || fileToolsCheck;
    public bool ShowsTray => !(smoke || preview || themeCheck || sidebarCheck || presentationCheck || driveCheck || monitoringCheck || wizardCheck || trayCheck || fileToolsCheck);
    public static UiCheckModes Parse(string[] args) => new()
    {
        smoke = args.Contains("--smoke-test"),
        preview = args.Length is >= 2 and <= 7 && args[0] == "--ui-preview",
        traySmoke = args.Length is 1 or 2 && args[0] == "--tray-smoke-test",
        themeCheck = args.Length == 2 && args[0] == "--theme-ui-check",
        sidebarCheck = args.Length == 2 && args[0] == "--sidebar-ui-check",
        presentationCheck = args.Length == 2 && args[0] == "--presentation-ui-check",
        driveCheck = args.Length == 2 && args[0] == "--drive-ui-check",
        monitoringCheck = args.Length == 2 && args[0] == "--monitor-ui-check",
        wizardCheck = args.Length == 2 && args[0] == "--setup-wizard-ui-check",
        trayCheck = args.Length == 2 && args[0] == "--tray-menu-ui-check",
        fileToolsCheck = args.Length == 2 && args[0] == "--file-tools-ui-check",
    };
}

public partial class App
{
    private static readonly string[] EarlyCheckModes = ["--overlay-startup-ui-check", "--unified-settings-ui-check", "--offline-redist-check", "--sensor-package-check", "--monitor-read-check", "--drive-read-check", "--diagnostic-read-check", "--backup-acl-check", "--read-only-check"];
    internal static bool IsDevelopmentCheck(string[] args) => args.Length > 0 && (EarlyCheckModes.Contains(args[0]) || UiCheckModes.Parse(args).Any);

    // Read-only checks that finish without opening the main window. Returns true when one ran.
    private async Task<bool> RunEarlyCheckAsync(StartupEventArgs e)
    {
        if (e.Args is ["--overlay-startup-ui-check", string overlayStartupReport])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exit = 1;
            try
            {
                ThemeManager.Initialize();
                var findings = await RMPCS.App.MainWindow.VerifyOverlayStartupUiAsync();
                System.IO.File.WriteAllText(overlayStartupReport, findings);
                exit = 0;
            }
            catch (Exception ex) { System.IO.File.WriteAllText(overlayStartupReport, "Overlay startup checks failed: " + ex.Message); }
            Shutdown(exit);
            return true;
        }
        if (e.Args is ["--unified-settings-ui-check", string unifiedSettingsReport])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exit = 1;
            try
            {
                ThemeManager.Initialize();
                var window = new MainWindow(testMode: true);
                try { System.IO.File.WriteAllText(unifiedSettingsReport, $"{window.VerifyUnifiedSettingsUi(unifiedSettingsReport)} never-shown settings UI checks passed."); }
                finally { window.Close(); }
                exit = 0;
            }
            catch (Exception ex) { System.IO.File.WriteAllText(unifiedSettingsReport, "Hidden settings checks failed: " + ex.Message); }
            Shutdown(exit);
            return true;
        }
        if(e.Args.Length==3&&e.Args[0]=="--offline-redist-check")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await SensorComponents.VerifyOfflinePackagesAsync(e.Args[1],e.Args[2]);Shutdown(0);}catch(Exception ex){System.IO.File.WriteAllText(e.Args[2],"Offline package checks failed: "+ex.Message);Shutdown(1);}return true;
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
            return true;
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
            return true;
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
            return true;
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
            return true;
        }
        if (e.Args.Length == 1 && e.Args[0] == "--backup-acl-check")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { StartupBackupSecurity.VerifyDescriptor(); Shutdown(0); } catch { Shutdown(1); }
            return true;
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
            return true;
        }
        return false;
    }

    // async void on purpose: a check that throws reaches the dispatcher and fails the run, as before.
    private async void RunWindowCheck(MainWindow window, StartupEventArgs e, UiCheckModes c) => await RunWindowCheckAsync(window, e, c);
    // UI checks that run once the main window has rendered.
    private async Task RunWindowCheckAsync(MainWindow window, StartupEventArgs e, UiCheckModes c)
    {
        if(c.fileToolsCheck)
        {
            try{window.VerifyFileToolsUi(e.Args[1]);window.Close();}catch(Exception ex){System.IO.File.WriteAllText(e.Args[1],"File-tools UI check failed: "+ex.Message);Shutdown(1);}
        }
        else if (c.trayCheck)
        {
            try { window.VerifyTrayMenuUi(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Tray menu UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if (c.wizardCheck)
        {
            try { window.VerifySetupWizardUi(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Setup wizard UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if (c.monitoringCheck)
        {
            try { await window.VerifyMonitoringUiAsync(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Monitoring UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if (c.driveCheck)
        {
            try { window.VerifyDriveUi(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Drive UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if (c.presentationCheck)
        {
            try { window.VerifyPresentationUi(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Presentation UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if (c.sidebarCheck)
        {
            try { await window.VerifySidebarUiAsync(e.Args[1]); window.Close(); }
            catch (Exception ex) { System.IO.File.WriteAllText(e.Args[1], "Sidebar UI check failed: " + ex.Message); Shutdown(1); }
        }
        else if(c.themeCheck)
        {
            try { window.VerifyThemeUi(e.Args[1],c.EarlyDialogVerified);window.Close(); }
            catch(Exception ex) {System.IO.File.WriteAllText(e.Args[1],"Theme UI check failed: "+ex.Message);Shutdown(1);}
        }
        else if (c.preview)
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
        else if (c.smoke) window.Close();
        else if (c.traySmoke)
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
    }
}
