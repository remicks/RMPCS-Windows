using System.Text;

namespace RMPCS.Core;

// v0.15.1 "At a glance" summary for Check my PC. Pure rules over values the read-only readers already
// collect; nothing here contacts WinGet, Windows Update or the network, and nothing is labelled
// "unnecessary". Each finding names where in RMPCS to look next.
public enum HealthLevel { Good, Info, Watch, Attention }

public sealed record HealthFinding(string Area, HealthLevel Level, string Text, string Where = "");

public sealed record VolumeSpace(string Name, long Free, long Total);

// v0.15.4: the RMPCS page and control a finding's Next step points to. Opening it only navigates; nothing runs.
public sealed record HealthStep(string Page, string Control, string Label);

public static class HealthSummary
{
    public const string RestartWhere = "Troubleshooting > Check restart and update status";
    public const string DriveWhere = "Drive care > Check drive health";
    public const string SpaceWhere = "Disk cleanup > Analyze disk space, or Clean up & repair";
    public const string CrashWhere = "Troubleshooting > Show crash details";
    public const string StartupWhere = "Startup apps";
    public const string AppsWhere = "Installed apps > Check for app updates";
    public const int UpdateAgeDays = 45;

    public static bool LowSpace(long free, long total) => total > 0 && free >= 0 && (100d * free / total < 10 || free < 10L * 1024 * 1024 * 1024);

    public static IEnumerable<HealthFinding> Restart(RestartStatus? status, string? error, DateTime nowUtc)
    {
        if (status is null) { yield return new("Restart and updates", HealthLevel.Info, "Restart and Windows Update status could not be read" + Reason(error) + ".", RestartWhere); yield break; }
        if (status.RepairBlockingRestart) yield return new("Restart", HealthLevel.Watch, "Windows is waiting for a restart to finish installing updates or system changes.", RestartWhere);
        else if (status.ServicingBusy) yield return new("Restart", HealthLevel.Watch, "Windows servicing is queued or in progress.", RestartWhere);
        else if (!status.ServicingStateKnown) yield return new("Restart", HealthLevel.Info, "Windows servicing or restart status could not be verified.", RestartWhere);
        else yield return new("Restart", HealthLevel.Good, "No Windows restart is pending.");
        if (status.LastUpdateInstalled is DateTime when)
        {
            int days = Math.Max(0, (int)(nowUtc - when).TotalDays);
            string ago = days == 0 ? "today" : days == 1 ? "1 day ago" : $"{days} days ago";
            if (status.LastUpdateResult == 4) yield return new("Windows Update", HealthLevel.Watch, $"The most recent Windows Update installation ({ago}) failed.", RestartWhere);
            else if (days > UpdateAgeDays) yield return new("Windows Update", HealthLevel.Watch, $"No Windows update has installed in {days} days. Open Windows Update in Settings to check.", RestartWhere);
            else yield return new("Windows Update", HealthLevel.Good, $"Windows Update last installed an update {ago}.");
        }
        else if (status.HistoryError is not null) yield return new("Windows Update", HealthLevel.Info, "Windows Update history is not available" + Reason(status.HistoryError) + ".", RestartWhere);
        else yield return new("Windows Update", HealthLevel.Info, "Windows Update history was not read or has no installations recorded.", RestartWhere);
    }

    public static IEnumerable<HealthFinding> Drives(IReadOnlyList<(string Name, string Verdict)>? drives, string? error)
    {
        if (drives is null) { yield return new("Drive health", HealthLevel.Info, "Drive health could not be read" + Reason(error) + ".", DriveWhere); yield break; }
        if (drives.Count == 0) { yield return new("Drive health", HealthLevel.Info, "Windows reported no physical drives.", DriveWhere); yield break; }
        bool flagged = false;
        foreach (var (name, verdict) in drives)
        {
            if (verdict == "Needs attention") { flagged = true; yield return new("Drive health", HealthLevel.Attention, $"{name}: Windows reports a problem. Back up important files now.", DriveWhere); }
            else if (verdict == "Watch") { flagged = true; yield return new("Drive health", HealthLevel.Watch, $"{name}: worth watching (a warning, high wear, heat or a degraded state).", DriveWhere); }
        }
        if (flagged) yield break;
        int healthy = drives.Count(d => d.Verdict == "Healthy"), unknown = drives.Count - healthy;
        if (healthy == 0) yield return new("Drive health", HealthLevel.Info, $"Windows did not report a health status for {Plural(unknown, "drive")}.", DriveWhere);
        else yield return new("Drive health", HealthLevel.Good, $"{Plural(healthy, "drive")} {(healthy == 1 ? "reports" : "report")} healthy" + (unknown > 0 ? $"; {unknown} did not report a status." : "."));
    }

    public static IEnumerable<HealthFinding> Space(IReadOnlyList<VolumeSpace> volumes, string? error = null)
    {
        if (error is not null && volumes.Count == 0) { yield return new("Free space", HealthLevel.Info, "Free space could not be read" + Reason(error) + ".", SpaceWhere); yield break; }
        if (volumes.Count == 0) { yield return new("Free space", HealthLevel.Info, "No fixed drives with a file system were ready to check.", SpaceWhere); yield break; }
        bool low = false;
        foreach (var v in volumes.Where(v => LowSpace(v.Free, v.Total)))
        {
            low = true;
            yield return new("Free space", HealthLevel.Watch, $"{v.Name} is low on space: {v.Free / 1073741824d:N1} GB free ({100d * v.Free / v.Total:N0}%).", SpaceWhere);
        }
        if (!low) yield return new("Free space", HealthLevel.Good, volumes.Count == 1 ? $"{volumes[0].Name} has enough free space." : $"All {volumes.Count} fixed drives have enough free space.");
    }

    public static IEnumerable<HealthFinding> Crashes(IReadOnlyList<CrashEvent>? events, int days, bool incomplete)
    {
        string period = days == 1 ? "the last day" : $"the last {days} days";
        if (events is null) { yield return new("Crashes", HealthLevel.Info, $"Crash history for {period} could not be read.", CrashWhere); yield break; }
        int blue = events.Count(e => e.Kind == "bluescreen"), shutdown = events.Count(e => e.Kind == "shutdown"), apps = events.Count(e => e.Kind is "crash" or "hang");
        if (blue > 0) yield return new("Crashes", HealthLevel.Attention, $"{Plural(blue, "blue screen")} (Windows stopped with an error) in {period}.", CrashWhere);
        if (shutdown > 0) yield return new("Crashes", HealthLevel.Watch, $"{Plural(shutdown, "unexpected shutdown or reset", "unexpected shutdowns or resets")} in {period}.", CrashWhere);
        if (apps > 0) yield return new("Crashes", HealthLevel.Info, $"{Plural(apps, "app crash or hang", "app crashes or hangs")} recorded in {period}.", CrashWhere);
        if (blue + shutdown + apps == 0) yield return new("Crashes", incomplete ? HealthLevel.Info : HealthLevel.Good,
            $"No blue screens, unexpected shutdowns or app crashes recorded in {period}" + (incomplete ? ", but some logs could not be read." : "."), incomplete ? CrashWhere : "");
        else if (incomplete) yield return new("Crashes", HealthLevel.Info, "Some crash records could not be read, so these counts may be low.", CrashWhere);
    }

    public static IEnumerable<HealthFinding> Startup(int? enabled, string? error)
    {
        if (enabled is not int count) { yield return new("Startup", HealthLevel.Info, "Startup apps could not be counted" + Reason(error) + ".", StartupWhere); yield break; }
        yield return new("Startup", HealthLevel.Info, count == 0 ? "No apps are set to start with Windows." : $"{Plural(count, "app")} {(count == 1 ? "is" : "are")} set to start with Windows. Review them if sign-in feels slow.", StartupWhere);
    }

    public static IEnumerable<HealthFinding> AppUpdates(int? available, DateTime? checkedUtc, DateTime nowUtc)
    {
        if (available is not int count || checkedUtc is not DateTime at) { yield return new("App updates", HealthLevel.Info, "App updates have not been checked in this session.", AppsWhere); yield break; }
        int minutes = Math.Max(0, (int)(nowUtc - at).TotalMinutes);
        string when = minutes < 1 ? "just now" : minutes < 120 ? $"{minutes} min ago" : $"{minutes / 60} h ago";
        yield return count == 0 ? new("App updates", HealthLevel.Good, $"WinGet listed no app updates (checked {when}).")
            : new("App updates", HealthLevel.Info, $"WinGet listed {Plural(count, "app update")} (checked {when}).", "Installed apps > Third-party app updates");
    }

    public static HealthStep? StepFor(HealthFinding finding) => finding.Level == HealthLevel.Good ? null : finding.Where switch
    {
        RestartWhere => new("Diagnostics", "RestartStatusButton", "Open restart and update status"),
        DriveWhere => new("Drives", "DriveHealthButton", "Open drive health"),
        SpaceWhere => new("FileCleanup", "UsageScanButton", "Open disk space analysis"),
        CrashWhere => new("Diagnostics", "CrashDetailsButton", "Open crash details"),
        StartupWhere => new("Startup", "StartupEntries", "Open startup apps"),
        AppsWhere => new("Apps", "ThirdPartyButton", "Open app updates"),
        _ => null
    };

    public static string LevelName(HealthLevel level) => level switch { HealthLevel.Attention => "NEEDS ATTENTION", HealthLevel.Watch => "WATCH", HealthLevel.Info => "INFO", _ => "OK" };

    public static string Format(IEnumerable<HealthFinding> findings)
    {
        var list = findings.Select((f, i) => (f, i)).OrderByDescending(x => x.f.Level).ThenBy(x => x.i).Select(x => x.f).ToList();
        int attention = list.Count(f => f.Level == HealthLevel.Attention), watch = list.Count(f => f.Level == HealthLevel.Watch);
        var text = new StringBuilder("AT A GLANCE\n");
        text.AppendLine(attention + watch == 0 ? "Overall: nothing needs attention right now."
            : "Overall: " + string.Join(", ", new[] { attention > 0 ? $"{attention} {(attention == 1 ? "item needs" : "items need")} attention" : null, watch > 0 ? $"{watch} worth watching" : null }.Where(s => s is not null)) + ".");
        foreach (var f in list)
        {
            text.AppendLine($"[{LevelName(f.Level)}] {f.Area}: {f.Text}");
            if (f.Level != HealthLevel.Good && f.Where.Length > 0) text.AppendLine($"    Next: {f.Where}");
        }
        return text.ToString();
    }

    private static string Reason(string? error) => string.IsNullOrWhiteSpace(error) ? "" : " (" + StartupInventory.Clean(error, 120) + ")";
    private static string Plural(int n, string one, string? many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";
}
