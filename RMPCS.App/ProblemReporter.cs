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
            Directory.CreateDirectory(SessionLog.Folder);
            SessionLog.CheckPath(SessionLog.Folder);
            string path = Path.Combine(SessionLog.Folder, ProblemReport.FileName(DateTime.Now));
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(file))
                writer.Write(ProblemReport.Format(MainWindow.AppVersion, kind, page, recent.Snapshot(), details, DateTimeOffset.Now));
            return LastReport = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return null; }
    }

    // Normal sessions only: self-check modes keep default behavior so a failing check can never be swallowed.
    internal static void Install(Application app)
    {
        app.DispatcherUnhandledException += (_, e) =>
        {
            string? saved = Save("Unexpected error", e.Exception.ToString());
            // Keep the app open: maintenance steps have their own guards, and closing mid-run would be worse.
            e.Handled = true;
            if (DateTime.UtcNow - lastNotice < TimeSpan.FromSeconds(30)) return;
            lastNotice = DateTime.UtcNow;
            try
            {
                Dialogs.Show(null, "RMPCS hit an unexpected problem and kept running. If something looks wrong, finish or stop any active task, then restart RMPCS.\n\n" +
                    (saved is null ? "A problem report could not be saved." : "A problem report was saved on this PC and is listed in History:\n" + saved) +
                    "\n\n" + e.Exception.GetBaseException().Message, "RMPCS problem report", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                using var answered = new ManualResetEventSlim();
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
