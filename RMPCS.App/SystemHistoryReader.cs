using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// #6 and #8 readers. Registry keys are opened read-only; the Windows Update Agent is only asked for its
// installation history; event-log reads take event properties (names, codes), never message text.
internal static class SystemHistoryReader
{
    private const string Servicing = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\";
    internal static RestartStatus ReadRestart(bool includeHistory)
    {
        RegistryKey? machine = null;
        var signals = new ServicingSignals(null, null, null, null);
        bool? renames = null;
        try
        {
            machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            bool? Exists(string key) => ServicingAdmission.Observe(() => { using var k = machine.OpenSubKey(key); return k is not null; });
            signals = new(Exists(Servicing + "RebootPending"), Exists(Servicing + "RebootInProgress"),
                Exists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"), Exists(Servicing + "PackagesPending"));
            renames = ServicingAdmission.Observe(() =>
            {
                using var manager = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager");
                var value = manager?.GetValue("PendingFileRenameOperations");
                if (value is null) return false;
                if (value is not string[] ops) throw new IOException("Queued file replacement status has an unexpected type.");
                return ops.Any(o => o.Length > 0);
            });
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        finally { machine?.Dispose(); }
        var status = signals.Status(renames, TimeSpan.FromMilliseconds(Environment.TickCount64));
        if (!includeHistory) return status;
        object? session = null, searcher = null, history = null;
        try
        {
            session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session", true)!);
            searcher = ((dynamic)session!).CreateUpdateSearcher();
            int total = ((dynamic)searcher!).GetTotalHistoryCount();
            if (total <= 0) return status;
            history = ((dynamic)searcher).QueryHistory(0, Math.Min(total, 50));
            (DateTime At, string Title, int Result)? success = null, attempt = null;
            foreach (dynamic entry in (dynamic)history!)
            {
                try
                {
                    if ((int)entry.Operation != 1) continue; // 1 = installation
                    var row = (DateTime.SpecifyKind((DateTime)entry.Date, DateTimeKind.Utc), (string)entry.Title, (int)entry.ResultCode);
                    if (attempt is null || row.Item1 > attempt.Value.At) attempt = row;
                    if (row.Item3 is 2 or 3 && (success is null || row.Item1 > success.Value.At)) success = row;
                }
                finally { TemperatureProbe.Release(entry); }
            }
            var pick = success ?? attempt;
            return pick is null ? status : status with { LastUpdateInstalled = pick.Value.At, LastUpdateTitle = pick.Value.Title, LastUpdateResult = pick.Value.Result };
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException)
        { return status with { HistoryError = ex.Message }; }
        finally { TemperatureProbe.Release(history); TemperatureProbe.Release(searcher); TemperatureProbe.Release(session); }
    }

    internal static string? RepairBlocked() => ServicingAdmission.Check(() => ReadRestart(false));

    internal static string ReadCrashes(int days)
    {
        var (events, dumps, warnings) = CollectCrashes(days);
        return CrashHistory.Format(events, dumps, days, warnings);
    }

    internal static (List<CrashEvent> Events, List<(string, DateTime, long)> Dumps, List<string> Warnings) CollectCrashes(int days)
    {
        if (days is not (1 or 7 or 30)) throw new ArgumentException("Invalid period.");
        var events = new List<CrashEvent>(); var warnings = new List<string>();
        var shutdowns = new List<(DateTime At, uint Code)>(); var bugchecks = new List<(DateTime At, string Code)>(); var oldShutdowns = new List<DateTime>();
        void Read(string channel, string filter, Action<EventRecord> visit)
        {
            try
            {
                var query = new EventLogQuery(channel, PathType.LogName, $"*[System[{filter} and TimeCreated[timediff(@SystemTime) <= {(long)days * 86400000}]]]") { ReverseDirection = true };
                using var reader = new EventLogReader(query); int count = 0;
                for (; count < 200; count++) { using var record = reader.ReadEvent(TimeSpan.FromSeconds(2)); if (record is null) break; if (record.TimeCreated is null) continue; visit(record); }
                if (count == 200) warnings.Add(channel + " reached its 200-event sample limit; older events in the period are not shown.");
            }
            catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or InvalidOperationException) { warnings.Add(channel + " log could not be read: " + ex.Message); }
        }
        string Prop(EventRecord r, int i) => r.Properties.Count > i ? StartupInventory.Clean(Convert.ToString(r.Properties[i].Value), 120) : "";
        DateTime When(EventRecord r) => r.TimeCreated!.Value.ToUniversalTime();
        Read("Application", "Provider[@Name='Application Error'] and EventID=1000", r => events.Add(new(When(r), "crash", Prop(r, 0) is { Length: > 0 } app ? app : "unknown app", "module " + (Prop(r, 3) is { Length: > 0 } module ? module : "unknown"))));
        Read("Application", "Provider[@Name='Application Hang'] and EventID=1002", r => events.Add(new(When(r), "hang", Prop(r, 0) is { Length: > 0 } app ? app : "unknown app", "")));
        Read("System", "Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41", r => shutdowns.Add((When(r), uint.TryParse(Prop(r, 0), out uint code) ? code : 0)));
        Read("System", "Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001", r => bugchecks.Add((When(r), Prop(r, 0))));
        Read("System", "Provider[@Name='EventLog'] and EventID=6008", r => oldShutdowns.Add(When(r)));
        // One crash can log both a Kernel-Power 41 and a BugCheck 1001 (and 6008) at the next start; count it once.
        static bool Near(DateTime a, DateTime b) => Math.Abs((a - b).TotalMinutes) <= 10;
        foreach (var b in bugchecks) events.Add(new(b.At, "bluescreen", CrashHistory.StopCode(b.Code), ""));
        foreach (var s in shutdowns)
        {
            if (s.Code != 0) { if (!bugchecks.Any(b => Near(b.At, s.At))) events.Add(new(s.At, "bluescreen", CrashHistory.StopCode(s.Code.ToString()), "")); }
            else if (!bugchecks.Any(b => Near(b.At, s.At))) events.Add(new(s.At, "shutdown", "Lost power or was reset without shutting down", ""));
        }
        foreach (var o in oldShutdowns) if (!shutdowns.Any(s => Near(s.At, o)) && !bugchecks.Any(b => Near(b.At, o))) events.Add(new(o, "shutdown", "Previous shutdown was unexpected", ""));
        var dumps = new List<(string, DateTime, long)>();
        try
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows), mini = Path.Combine(windows, "Minidump");
            if (Directory.Exists(mini)) foreach (var f in new DirectoryInfo(mini).EnumerateFiles("*.dmp").OrderByDescending(f => f.LastWriteTimeUtc).Take(20)) dumps.Add((f.Name, f.LastWriteTimeUtc, f.Length));
            var full = new FileInfo(Path.Combine(windows, "MEMORY.DMP")); if (full.Exists) dumps.Add((full.Name, full.LastWriteTimeUtc, full.Length));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { warnings.Add("Crash dump folder could not be read: " + ex.Message); }
        return (events, dumps, warnings);
    }
}
