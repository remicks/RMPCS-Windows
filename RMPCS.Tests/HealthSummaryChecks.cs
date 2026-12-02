using RMPCS.Core;

// v0.15.1: Check my PC "At a glance" rules. Pure functions over fixture values; nothing is read from this PC.
internal static class HealthSummaryChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        const long GB = 1024L * 1024 * 1024;
        RestartStatus R(bool restart = false, DateTime? installed = null, int? result = 2, string? error = null) =>
            new(restart, false, false, false, TimeSpan.FromHours(5), installed, installed is null ? null : "Fixture update", installed is null ? null : result, error);
        HealthFinding One(IEnumerable<HealthFinding> f, string area) => f.Single(x => x.Area == area);

        // Restart and Windows Update
        var calm = HealthSummary.Restart(R(installed: now.AddDays(-3)), null, now).ToList();
        check(calm.Count == 2 && calm.All(f => f.Level == HealthLevel.Good) && One(calm, "Windows Update").Text.Contains("3 days ago"), "no pending restart and a recent update are both OK");
        var pending = HealthSummary.Restart(R(restart: true, installed: now.AddDays(-1)), null, now).ToList();
        check(One(pending, "Restart") is { Level: HealthLevel.Watch, Where: HealthSummary.RestartWhere }, "a pending Windows restart is worth watching and points to the restart status check");
        check(One(pending, "Windows Update").Text.Contains("1 day ago"), "a single day is not pluralized");
        check(One(HealthSummary.Restart(R(installed: now.AddDays(-46)), null, now), "Windows Update") is { Level: HealthLevel.Watch } stale && stale.Text.Contains("46 days"), "no update for more than 45 days is worth watching");
        check(One(HealthSummary.Restart(R(installed: now.AddDays(-45)), null, now), "Windows Update").Level == HealthLevel.Good, "exactly 45 days is still OK");
        check(One(HealthSummary.Restart(R(installed: now.AddHours(-2), result: 4), null, now), "Windows Update") is { Level: HealthLevel.Watch } failed && failed.Text.Contains("failed") && failed.Text.Contains("today"), "a failed most recent installation is worth watching");
        check(One(HealthSummary.Restart(R(error: "COM unavailable"), null, now), "Windows Update") is { Level: HealthLevel.Info } h && h.Text.Contains("COM unavailable"), "unavailable update history is informational with the reason");
        check(HealthSummary.Restart(null, "access denied", now).Single() is { Level: HealthLevel.Info } r && r.Text.Contains("access denied"), "an unreadable restart status is informational, never OK");
        check(One(HealthSummary.Restart(R(installed: now.AddMinutes(5)), null, now), "Windows Update").Text.Contains("today"), "a clock slightly behind the update time never shows negative days");

        // Drive health
        check(HealthSummary.Drives([("Disk A", "Healthy"), ("Disk B", "Healthy")], null).Single() is { Level: HealthLevel.Good, Text: "2 drives report healthy." }, "all-healthy drives combine into one OK line");
        var drives = HealthSummary.Drives([("Disk A", "Healthy"), ("Disk B", "Needs attention"), ("Disk C", "Watch")], null).ToList();
        check(drives.Count == 2 && drives[0] is { Level: HealthLevel.Attention, Where: HealthSummary.DriveWhere } && drives[0].Text.StartsWith("Disk B") && drives[0].Text.Contains("Back up")
            && drives[1] is { Level: HealthLevel.Watch } && drives[1].Text.StartsWith("Disk C"), "failing drives need attention, watched drives are worth watching, healthy drives are not repeated");
        check(HealthSummary.Drives([("Disk A", "Healthy"), ("Disk B", "Unknown")], null).Single() is { Level: HealthLevel.Good } mixed && mixed.Text.Contains("1 did not report"), "drives without a status are counted, not called healthy");
        check(HealthSummary.Drives([("Disk A", "Unknown")], null).Single().Level == HealthLevel.Info, "no reported status at all is informational");
        check(HealthSummary.Drives(null, "timed out").Single() is { Level: HealthLevel.Info } dt && dt.Text.Contains("timed out"), "a drive health timeout is informational with the reason");
        check(HealthSummary.Drives([], null).Single().Level == HealthLevel.Info, "no physical drives reported is informational");

        // Free space: under 10% or under 10 GB, matching HealthRules.StorageAdvice
        check(HealthSummary.LowSpace(9 * GB, 1000 * GB) && HealthSummary.LowSpace(50 * GB, 1000 * GB) && !HealthSummary.LowSpace(150 * GB, 1000 * GB) && HealthSummary.LowSpace(9 * GB, 50 * GB) && !HealthSummary.LowSpace(20 * GB, 100 * GB),
            "low space is under 10 GB or under 10% free");
        check(HealthSummary.LowSpace(50 * GB, 1000 * GB) == HealthRules.StorageAdvice(50 * GB, 1000 * GB).StartsWith("Low") && HealthSummary.LowSpace(200 * GB, 1000 * GB) == HealthRules.StorageAdvice(200 * GB, 1000 * GB).StartsWith("Low"),
            "summary and detailed storage advice use the same thresholds");
        check(!HealthSummary.LowSpace(5, 0) && !HealthSummary.LowSpace(-1, 100), "missing capacity is not reported as low space");
        var space = HealthSummary.Space([new(@"C:\", 8 * GB, 500 * GB), new(@"D:\", 400 * GB, 1000 * GB)]).ToList();
        check(space.Single() is { Level: HealthLevel.Watch, Where: HealthSummary.SpaceWhere } low && low.Text.StartsWith(@"C:\") && low.Text.Contains("8.0 GB"), "only the low drive is listed, with free space and a cleanup pointer");
        check(HealthSummary.Space([new(@"C:\", 400 * GB, 1000 * GB), new(@"D:\", 400 * GB, 1000 * GB)]).Single() is { Level: HealthLevel.Good, Text: "All 2 fixed drives have enough free space." }, "enough space on every drive is one OK line");
        check(HealthSummary.Space([], "device not ready").Single() is { Level: HealthLevel.Info } se && se.Text.Contains("device not ready"), "unreadable free space is informational");

        // Crashes in the last 7 days
        CrashEvent E(string kind) => new(now, kind, "Fixture", "");
        var crashes = HealthSummary.Crashes([E("bluescreen"), E("shutdown"), E("shutdown"), E("crash"), E("hang")], 7, false).ToList();
        check(crashes.Count == 3 && crashes[0] is { Level: HealthLevel.Attention, Text: "1 blue screen (Windows stopped with an error) in the last 7 days." }
            && crashes[1] is { Level: HealthLevel.Watch, Text: "2 unexpected shutdowns or resets in the last 7 days." }
            && crashes[2] is { Level: HealthLevel.Info, Text: "2 app crashes or hangs recorded in the last 7 days." } && crashes.All(c => c.Where == HealthSummary.CrashWhere),
            "blue screens need attention, unexpected shutdowns are worth watching and app crashes are informational");
        check(HealthSummary.Crashes([], 7, false).Single() is { Level: HealthLevel.Good } quiet && quiet.Text.Contains("No blue screens"), "a quiet week is OK");
        check(HealthSummary.Crashes([], 7, true).Single().Level == HealthLevel.Info, "an empty but incomplete crash history is not reported as OK");
        check(HealthSummary.Crashes([E("crash")], 7, true).Last().Text.Contains("may be low"), "incomplete logs warn that counts may be low");
        check(HealthSummary.Crashes(null, 7, false).Single().Level == HealthLevel.Info, "unreadable crash history is informational");

        // Startup and app updates are informational only
        check(HealthSummary.Startup(12, null).Single() is { Level: HealthLevel.Info, Where: HealthSummary.StartupWhere } st && st.Text.StartsWith("12 apps are") && !st.Text.Contains("unnecessary", StringComparison.OrdinalIgnoreCase), "startup count is informational and never labels apps unnecessary");
        check(HealthSummary.Startup(1, null).Single().Text.StartsWith("1 app is"), "one startup app reads naturally");
        check(HealthSummary.Startup(null, "timed out").Single().Text.Contains("timed out"), "an unreadable startup list explains why");
        check(HealthSummary.AppUpdates(null, null, now).Single() is { Level: HealthLevel.Info, Where: HealthSummary.AppsWhere } nu && nu.Text.Contains("not been checked"), "without a WinGet check this session the summary says so instead of contacting WinGet");
        check(HealthSummary.AppUpdates(3, now.AddMinutes(-12), now).Single() is { Level: HealthLevel.Info } au && au.Text.Contains("3 app updates") && au.Text.Contains("12 min ago"), "a session WinGet list gives the update count and age");
        check(HealthSummary.AppUpdates(0, now.AddHours(-3), now).Single() is { Level: HealthLevel.Good } nu0 && nu0.Text.Contains("3 h ago"), "no listed updates is OK");
        check(HealthSummary.AppUpdates(5, now, now).Single().Text.Contains("just now") && HealthSummary.AppUpdates(5, null, now).Single().Text.Contains("not been checked"), "a count without a check time is treated as not checked");

        // Formatting
        var text = HealthSummary.Format([.. calm, .. space, .. crashes, .. HealthSummary.Startup(4, null)]);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        check(lines[0] == "AT A GLANCE" && lines[1] == "Overall: 1 item needs attention, 2 worth watching.", "the summary starts with a heading and an overall count");
        check(lines[2].StartsWith("[NEEDS ATTENTION] Crashes:") && lines[3] == "    Next: " + HealthSummary.CrashWhere, "the most serious finding comes first with where to look next");
        int firstOk = Array.FindIndex(lines, l => l.StartsWith("[OK]")), lastInfo = Array.FindLastIndex(lines, l => l.StartsWith("[INFO]")), lastWatch = Array.FindLastIndex(lines, l => l.StartsWith("[WATCH]")), firstInfo = Array.FindIndex(lines, l => l.StartsWith("[INFO]"));
        check(lastWatch < firstInfo && lastInfo < firstOk, "findings are ordered attention, watch, info, then OK");
        check(Enumerable.Range(0, lines.Length).Where(i => lines[i].StartsWith("[OK]")).All(i => i + 1 >= lines.Length || !lines[i + 1].StartsWith("    Next:")), "OK findings have no next step");
        check(HealthSummary.Format([.. calm, .. HealthSummary.Startup(2, null)]).Contains("Overall: nothing needs attention right now."), "an all-clear summary says nothing needs attention");
        check(HealthSummary.Format([.. HealthSummary.Drives([("Disk A", "Needs attention"), ("Disk B", "Needs attention")], null)]).Contains("Overall: 2 items need attention."), "multiple attention items are counted");
        var order = HealthSummary.Format([new("A", HealthLevel.Watch, "first"), new("B", HealthLevel.Watch, "second")]);
        check(order.IndexOf("first", StringComparison.Ordinal) < order.IndexOf("second", StringComparison.Ordinal), "findings at the same level keep their original order");
    }
}
