using RMPCS.Core;

// v0.15.4: Check my PC next steps, scheduled run history, the startup New badge and the restore point list.
// Pure rules over fixture text; nothing on the PC is read or changed.
internal static class Version0154Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Check my PC next steps
        var pages = AppPreferences.Pages;
        foreach (var where in new[] { HealthSummary.RestartWhere, HealthSummary.DriveWhere, HealthSummary.SpaceWhere, HealthSummary.CrashWhere, HealthSummary.StartupWhere, HealthSummary.AppsWhere })
        {
            var step = HealthSummary.StepFor(new("Area", HealthLevel.Watch, "text", where));
            check(step is not null && pages.Contains(step.Page) && step.Label.StartsWith("Open ", StringComparison.Ordinal), $"'{where}' maps to an RMPCS page");
        }
        check(HealthSummary.StepFor(new("Drives", HealthLevel.Good, "fine", HealthSummary.DriveWhere)) is null, "OK findings get no next-step button");
        check(HealthSummary.StepFor(new("Other", HealthLevel.Attention, "x", "Somewhere unknown")) is null && HealthSummary.StepFor(new("Other", HealthLevel.Info, "x")) is null, "findings without a known place get no button");
        check(HealthSummary.StepFor(new("A", HealthLevel.Watch, "x", HealthSummary.CrashWhere)) == HealthSummary.StepFor(new("B", HealthLevel.Attention, "y", HealthSummary.CrashWhere)), "findings pointing to the same tool share one step");

        // Scheduled run history
        string Log(string label, string time, params string[] lines) => $"RMPCS 0.15.4 | {label} | {time}\n" + string.Join('\n', lines.Select(l => "[10:00:01] " + l)) + "\n";
        var done = ScheduleHistory.Parse("a", Log("--scheduled-light", "2026-12-01T03:00:00.0000000-06:00", "Light care", "Confirmed deleted file entries: 1,234; logical size: 52,428,800 bytes (50.00 MiB). This is not a physical free-space measurement.", "Completed: 0 failed tasks; 3 file entries skipped. Review repair command output."));
        check(done is { Kind: "Light care", Outcome: "Completed" } && done.Detail.Contains("50") && done.Started.Offset == TimeSpan.FromHours(-6), "a completed light run reads its result and removed size");
        check(ScheduleHistory.Parse("b", Log("--scheduled-repair", "2026-12-02T03:00:00Z", "Completed: 2 failed tasks; 0 file entries skipped.")) is { Kind: "Care with repairs", Outcome: "Completed, 2 tasks failed", Detail: "" }, "failed task counts are reported");
        var skip = ScheduleHistory.Parse("c", Log("--scheduled-light", "2026-12-03T03:00:00Z", CarePause.SkippedMessage));
        check(skip is { Outcome: "Skipped" } && skip.Detail.StartsWith("automatic care is paused", StringComparison.Ordinal), "skipped runs keep their reason");
        check(ScheduleHistory.Parse("d", Log("--scheduled-light", "2026-12-04T03:00:00Z", "Light care")) is { Outcome: "Did not finish" }, "logs that end early read as not finished");
        check(ScheduleHistory.Parse("e", Log("Scheduled startup failure", "2026-12-05T03:00:00Z", "System.InvalidOperationException: Scheduled care requires administrator rights.")) is { Outcome: "Could not start" }, "startup failures are listed");
        check(ScheduleHistory.Parse("f", Log("Manual care", "2026-12-05T03:00:00Z", "Completed: 0 failed tasks")) is null && ScheduleHistory.Parse("g", "not a log") is null && ScheduleHistory.Parse("h", "") is null && ScheduleHistory.Parse("i", "RMPCS 1 | --scheduled-light | not-a-date\n") is null, "manual runs and unreadable logs are ignored");
        var recent = ScheduleHistory.Recent(Enumerable.Range(1, 9).Select(d => ($"f{d}", Log("--scheduled-light", $"2026-11-{d:00}T03:00:00Z", "Completed: 0 failed tasks"))));
        check(recent.Count == ScheduleHistory.Shown && recent[0].File == "f9" && recent[^1].File == "f5", "the five newest runs are shown, newest first");
        check(ScheduleHistory.Notice(0, DateTime.Now, 0, recent) == "No missed or skipped runs reported.", "a healthy schedule reports nothing missed");
        check(ScheduleHistory.Notice(2, DateTime.Now, 0, recent).Contains("2 missed scheduled starts") && ScheduleHistory.Notice(1, DateTime.Now, 0, recent).Contains("1 missed scheduled start,"), "missed starts are counted in plain words");
        check(ScheduleHistory.Notice(0, null, 0x41303, []).Contains("hasn't run yet") && ScheduleHistory.Notice(0, DateTime.Now, 0x41301, []).Contains("running now") && ScheduleHistory.Notice(0, DateTime.Now, unchecked((int)0x800710E0), []).Contains("0x800710E0"), "Task Scheduler results are explained");
        check(ScheduleHistory.Notice(0, DateTime.Now, 0, [skip!]).Contains("Last run"), "a skipped last run is called out");

        // Startup New badge
        string A = new('A', 64), B = new('B', 64), C = new('C', 64);
        var day1 = new DateOnly(2026, 12, 1);
        var (s1, n1) = StartupSeen.Update(StartupSeen.Empty, "User64", [A, B], day1);
        check(n1.Count == 0 && s1.Baselines["User64"] == day1, "the first visit records a baseline and marks nothing new");
        var (s2, n2) = StartupSeen.Update(s1, "User64", [A, B, C], day1.AddDays(2));
        check(n2.SetEquals([C]), "an entry that appears later is marked new");
        var (s3, n3) = StartupSeen.Update(s2, "User64", [A, B, C], day1.AddDays(2 + StartupSeen.NewDays));
        check(n3.Count == 0, $"the New mark clears after {StartupSeen.NewDays} days");
        var (_, n4) = StartupSeen.Update(s2, "Machine64", [C], day1.AddDays(3));
        check(n4.Count == 0, "each startup tab has its own baseline");
        var round = StartupSeen.Parse(StartupSeen.Format(s2));
        check(round.Baselines.SequenceEqual(s2.Baselines) && round.FirstSeen.Count == 3 && round.FirstSeen[C] == day1.AddDays(2), "the seen list round-trips through its file");
        check(StartupSeen.Parse("garbage").FirstSeen.Count == 0 && StartupSeen.Parse("RMPCS startup-seen 1\nseen\tnot-hex\t2026-12-01\nbaseline\tOther\t2026-12-01\nseen\t" + A + "\tbad-date").FirstSeen.Count == 0, "unknown files, ids, tabs and dates are ignored");
        check(StartupSeen.Update(s1, "User64", ["../x", ""], day1.AddDays(1)).New.Count == 0, "non-hash ids are never recorded");
        check(StartupSeen.Summary(0) == "" && StartupSeen.Summary(2).Contains("2 entries were added"), "the list status mentions new entries");

        // Restore point list
        check(RestorePointList.ParseTime("20261203140512.000000-000") == new DateTime(2026, 12, 3, 14, 5, 12, DateTimeKind.Utc) && RestorePointList.ParseTime("20261203140512.000000+060") == new DateTime(2026, 12, 3, 13, 5, 12, DateTimeKind.Utc), "WMI times and offsets are read as UTC");
        check(RestorePointList.ParseTime(null) is null && RestorePointList.ParseTime("2026") is null && RestorePointList.ParseTime("20261303140512.000000+000") is null && RestorePointList.ParseTime("20261203140512.000000+999999") is null, "malformed times are rejected");
        check(RestorePointList.TypeLabel(12) == "Settings change" && RestorePointList.TypeLabel(10) == "Driver install" && RestorePointList.TypeLabel(99) == "Other", "restore point types have plain names");
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        check(RestorePointList.Summary([], now).Contains("No restore points"), "an empty list explains why");
        check(RestorePointList.Summary([new(5, now.AddDays(-40), "Old", "Checkpoint"), new(6, now.AddDays(-3), "Newer", "Settings change")], now) is var text && text.StartsWith("2 restore points; the newest is 3 days old.") && !text.Contains("Consider creating"), "the summary uses the newest point");
        check(RestorePointList.Summary([new(5, now.AddDays(-40), "Old", "Checkpoint")], now).Contains("Consider creating one"), "an old newest point suggests creating one");
    }
}
