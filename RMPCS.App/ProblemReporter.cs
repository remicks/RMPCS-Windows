using System.IO;
using System.Windows;
using System.Windows.Threading;
using RMPCS.Core;

namespace RMPCS.App;

// #1 crash and freeze safety net. Reports are plain text in the local logs folder, so they appear in
// History, follow its 30-day retention and are included when logs are shared. Nothing is uploaded.
internal static class ProblemReporter
{
    private static readonly Breadcrumbs recent = new();
    private static volatile string? page;
    private static int freezeReports;
    private static DateTime lastNotice = DateTime.MinValue;
    internal static string? LastReport { get; private set; }

    internal static void Page(string name) { page = name; recent.Add("Opened " + name); }
    internal static void Note(string text) => recent.Add(text);

    internal static string? Save(string kind, string details)
    {
        try
        {
            AppData.Ensure();
            SessionLog.CheckPath(SessionLog.Folder);
            string path = Path.Combine(SessionLog.Folder, ProblemReport.FileName(DateTime.Now));
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(file))
                writer.Write(ProblemReport.Format(MainWindow.AppVersion, kind, page, recent.Snapshot(), details, DateTimeOffset.Now));
            return LastReport = path;
        }
        // The reporter must never throw: it also runs for failures before the data folder is ready.
        catch (Exception) { return null; }
    }

    private static readonly ErrorTriage triage = new();
    private static bool closing;

    // Installed first thing at startup. quiet: unattended scheduled care runs save a report and close, showing
    // no dialog. Self-check modes don't install it, so a failing check can never be swallowed.
    internal static void Install(Application app, bool quiet = false)
    {
        app.DispatcherUnhandledException += (_, e) =>
        {
            e.Handled = true;
            if (closing) return;
            bool fatal = quiet || triage.IsFatal(e.Exception, DateTime.UtcNow);
            string? saved = Save(fatal ? "Fatal error (RMPCS closed)" : "Unexpected error", e.Exception.ToString());
            string where = saved is null ? "A problem report could not be saved." : "A problem report was saved on this PC and is listed in History:\n" + saved;
            if (fatal)
            {
                // The process state can't be trusted (or the same failure keeps repeating): close instead of carrying on.
                closing = true;
                if (!quiet)
                    try { Dialogs.Show(null, "RMPCS hit a serious problem and has to close. Any Windows repair command it started keeps running on its own. Open RMPCS again when you're ready.\n\n" + where + "\n\n" + e.Exception.GetBaseException().Message, "RMPCS problem report", MessageBoxButton.OK, MessageBoxImage.Error); }
                    catch { }
                try { app.Shutdown(1); } catch { Environment.Exit(1); }
                return;
            }
            // Recoverable: keep the app open (closing mid-run would be worse). An action that failed without its own
            // try/finally can leave the controls disabled. The error may also come from something unrelated while an
            // action is still running, so ask before releasing them; never while a maintenance lease is held.
            var window = app.MainWindow as MainWindow;
            bool stuck = false;
            try { stuck = window?.BusyWithoutLease == true; } catch { }
            if (stuck)
            {
                try
                {
                    var answer = Dialogs.Show(window, "RMPCS hit an unexpected problem while an action was running. If its progress has stopped, release the controls so you can use RMPCS again. If the action is still working, keep waiting.\n\n" +
                        where + "\n\n" + e.Exception.GetBaseException().Message, "RMPCS problem report", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No, yesText: "Release controls");
                    if (answer == MessageBoxResult.Yes) window!.RecoverAfterUnexpectedError();
                }
                catch { }
                return;
            }
            if (DateTime.UtcNow - lastNotice < TimeSpan.FromSeconds(30)) return;
            lastNotice = DateTime.UtcNow;
            try
            {
                Dialogs.Show(null, "RMPCS hit an unexpected problem and kept running. If something looks wrong, finish or stop any active task, then restart RMPCS.\n\n" +
                    where + "\n\n" + e.Exception.GetBaseException().Message, "RMPCS problem report", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Save("Fatal error (RMPCS closed)", e.ExceptionObject?.ToString() ?? "Unknown error");
        TaskScheduler.UnobservedTaskException += (_, e) => { Save("Background task error", e.Exception.ToString()); e.SetObserved(); };
    }

    // Pings the UI thread once a second from a low-priority background thread. A reply slower than three
    // seconds is recorded once the UI recovers (at most five reports per session, a minute apart).
    internal static void StartWatchdog(Dispatcher dispatcher, CancellationToken stop)
    {
        var thread = new Thread(() =>
        {
            DateTime lastReport = DateTime.MinValue;
            while (!stop.IsCancellationRequested && !dispatcher.HasShutdownStarted)
            {
                // Not disposed: if the UI is slow, this Set can still be queued after the loop moves on.
                var answered = new ManualResetEventSlim();
                var sent = System.Diagnostics.Stopwatch.StartNew();
                try { dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(answered.Set)); } catch { return; }
                if (!answered.Wait(3000, CancellationToken.None))
                {
                    while (!answered.Wait(500) && !stop.IsCancellationRequested && !dispatcher.HasShutdownStarted) { }
                    double seconds = sent.Elapsed.TotalSeconds;
                    if (answered.IsSet && freezeReports < 5 && DateTime.UtcNow - lastReport > TimeSpan.FromMinutes(1))
                    {
                        freezeReports++; lastReport = DateTime.UtcNow;
                        Save("App stopped responding", $"The window did not respond for {seconds:N1} seconds and then recovered. Moving or resizing a window, or a Windows prompt, can also pause the app briefly.");
                    }
                }
                stop.WaitHandle.WaitOne(1000);
            }
        }) { IsBackground = true, Name = "RMPCS responsiveness watchdog", Priority = ThreadPriority.BelowNormal };
        thread.Start();
    }
}
