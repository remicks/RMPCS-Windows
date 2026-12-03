using RMPCS.Core;

// v0.15.6: Check my PC history and drive trend alerts, and crash grouping. Pure logic; no files are touched.
internal static class Version0156Checks
{
    internal static void Run(Action<bool, string> check)
    {
        const long GB = 1L << 30;
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        DriveHealthInfo Drive(int health = 0, int? wear = 10, long? read = 0, long? uncorrected = 0) => new("0", "Fixture SSD", "SSD", "NVMe", 1_000_000_000_000, health, [2], wear, 40, 70, read, uncorrected, 0, 1000);
        CrashEvent Crash(string app, string module, int daysAgo = 1, string kind = "crash") => new(now.AddDays(-daysAgo), kind, app, kind == "crash" ? "module " + module : "");
        HealthSnapshot Snap(DateTime at, long free, DriveHealthInfo drive, params CrashEvent[] crashes) => HealthHistory.Snapshot(at, [new VolumeSpace(@"C:\", free, 500 * GB)], [drive], crashes);

        // Snapshot store
        var first = Snap(now.AddDays(-7), 200 * GB, Drive(), Crash("a.exe", "a.dll"));
        check(first.Volumes is [{ Free: 200 * GB }] && first.Drives is [{ Wear: 10, Uncorrected: 0 }] && first.SystemCrashes == 0 && first.AppCrashes == 1, "a snapshot keeps only free space, drive counters and crash counts");
        check(HealthHistory.Snapshot(now, [], [Drive(uncorrected: null) with { WriteErrorsUncorrected = null }], null) is { SystemCrashes: null, AppCrashes: null, Drives: [{ Uncorrected: null }] }, "unread crash logs and unreported counters stay unknown rather than zero");
        var state = HealthHistory.Add(HealthHistory.Empty, first);
        state = HealthHistory.Add(state, first with { AtUtc = first.AtUtc.AddHours(1) });
        check(state.Snapshots.Count == 1 && state.Snapshots[0].AtUtc == first.AtUtc.AddHours(1), "one snapshot is kept per day, the newest winning");
        var many = HealthHistory.Empty;
        for (int i = 200; i >= 0; i--) many = HealthHistory.Add(many, first with { AtUtc = now.AddDays(-i) });
        check(many.Snapshots.Count == HealthHistory.MaximumSnapshots && many.Snapshots[^1].AtUtc == now, "the history is capped");
        check(HealthHistory.Parse(HealthHistory.Format(state)).Snapshots.SequenceEqual(state.Snapshots, new SnapshotTime()) && HealthHistory.Parse(HealthHistory.Format(state)).Snapshots[0].AtUtc.Kind == DateTimeKind.Utc, "the history round-trips in UTC");
        check(HealthHistory.Parse("{bad") == HealthHistory.Empty && HealthHistory.Parse("{\"Version\":2,\"Snapshots\":[]}") == HealthHistory.Empty && HealthHistory.Parse(null) == HealthHistory.Empty, "unreadable or newer history files start fresh");

        // Baseline choice
        var week = HealthHistory.Add(HealthHistory.Add(HealthHistory.Add(HealthHistory.Empty, first with { AtUtc = now.AddDays(-10) }), first), first with { AtUtc = now.AddDays(-2) });
        check(HealthHistory.Baseline(week, now)?.AtUtc == now.AddDays(-7), "the comparison uses the newest check about a week old");
        check(HealthHistory.Baseline(HealthHistory.Add(HealthHistory.Empty, first with { AtUtc = now.AddDays(-2) }), now)?.AtUtc == now.AddDays(-2) && HealthHistory.Baseline(HealthHistory.Add(HealthHistory.Empty, first with { AtUtc = now.AddHours(-3) }), now) is null, "a newer check is used when there is no week-old one, but not one from the same day");
        check(HealthHistory.Compare(null, first).Single() is { Level: HealthLevel.Info, Area: HealthHistory.TrendsArea }, "the first check explains that trends come next time");

        // Trends
        check(HealthHistory.Compare(first, Snap(now, 198 * GB, Drive(), Crash("a.exe", "a.dll"))).Single().Level == HealthLevel.Good, "small changes are reported as steady");
        var fell = HealthHistory.Compare(first, Snap(now, 30 * GB, Drive(), Crash("a.exe", "a.dll"))).Single();
        check(fell is { Level: HealthLevel.Watch, Where: HealthSummary.SpaceWhere } && fell.Text.Contains("fell by 170") && fell.Text.Contains("now 30"), "falling free space is reported, with a watch level when space is low");
        check(HealthHistory.Compare(first, Snap(now, 300 * GB, Drive())).Any(f => f.Level == HealthLevel.Good && f.Text.Contains("grew")), "freed space is reported as good news");
        var errors = HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(uncorrected: 3), Crash("a.exe", "a.dll"))).ToArray();
        check(errors is [{ Level: HealthLevel.Attention, Where: HealthSummary.DriveWhere }] && errors[0].Text.Contains("from 0 to 3"), "new uncorrected drive errors need attention");
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(wear: 16), Crash("a.exe", "a.dll"))).Single() is { Level: HealthLevel.Watch } && HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(wear: 12), Crash("a.exe", "a.dll"))).Single().Level == HealthLevel.Good, $"wear rising by {HealthHistory.WearStep} points or more is worth watching");
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(health: 1), Crash("a.exe", "a.dll"))).Single() is { Level: HealthLevel.Watch } && HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(health: 2), Crash("a.exe", "a.dll"))).Single() is { Level: HealthLevel.Attention }, "a worsening Windows health status is raised");
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(read: 40), Crash("a.exe", "a.dll"))).Single() is { Level: HealthLevel.Info }, "corrected read errors are mentioned without alarm");
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive() with { DeviceId = "1" }, Crash("a.exe", "a.dll"))).Single().Level == HealthLevel.Good, "a different drive is never compared with an old one");
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(), Crash("x", "", 1, "bluescreen"), Crash("a.exe", "a.dll"))).Single() is { Level: HealthLevel.Watch, Where: HealthSummary.CrashWhere }, "new blue screens are worth watching");
        var apps = Enumerable.Range(0, 5).Select(i => Crash("b.exe", "b.dll")).ToArray();
        check(HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(), apps)).Single() is { Level: HealthLevel.Info } && HealthHistory.Compare(first, Snap(now, 200 * GB, Drive(), apps.Take(2).ToArray())).Single().Level == HealthLevel.Good, "app crash counts are compared only when they change by 3 or more");
        check(HealthHistory.Compare(first with { AppCrashes = null }, Snap(now, 200 * GB, Drive(), apps)).Single().Level == HealthLevel.Good, "unknown crash counts are not compared");

        // Crash grouping
        var crashes = new[] { Crash("Game.exe", "nvwgf2umx.dll", 1), Crash("game.exe", "nvwgf2umx.dll", 3), Crash("Editor.exe", "nvwgf2umx.dll", 2), Crash("Tool.exe", "Tool.exe"), Crash("Tool.exe", "Tool.exe", 5), Crash("Once.exe", "ntdll.dll"), Crash("x", "", 1, "hang") };
        var groups = CrashPatterns.Groups(crashes);
        check(groups.Count == 2 && groups[0] is { App: "Game.exe", Module: "nvwgf2umx.dll", Times: 2 } && groups[0].Hint.Contains("NVIDIA") && groups[1].Hint.Contains("own code"), "repeated crashes are grouped by app and module with a hint, latest name first");
        check(CrashPatterns.Shared(crashes) is [{ Module: "nvwgf2umx.dll", Apps: 2, Times: 3 }], "a module several apps crash in is pointed out");
        check(CrashPatterns.Shared([Crash("a.exe", "ntdll.dll"), Crash("b.exe", "ntdll.dll")]).Count == 0, "core Windows libraries alone are not treated as a shared cause");
        check(CrashPatterns.Hint("KERNELBASE.dll", "a.exe").Contains("didn't handle") && CrashPatterns.Hint("unknown", "a.exe").Contains("No module") && CrashPatterns.Hint("fixture.dll", "a.exe").Contains("searching"), "hints read plainly for known, unknown and other modules");
        string text = CrashPatterns.Format(crashes);
        check(text.StartsWith("Repeated crash patterns") && text.Contains("2 different apps crashed in nvwgf2umx.dll") && CrashPatterns.Format([Crash("Once.exe", "a.dll")]) == "", "patterns are listed only when something repeats");
        check(CrashHistory.Format(crashes, [], 30, []).Contains("Repeated crash patterns"), "crash details include the patterns");
    }

    private sealed class SnapshotTime : IEqualityComparer<HealthSnapshot>
    {
        public bool Equals(HealthSnapshot? a, HealthSnapshot? b) => a?.AtUtc == b?.AtUtc && a?.Volumes.Count == b?.Volumes.Count && a?.Drives.Count == b?.Drives.Count && a?.AppCrashes == b?.AppCrashes;
        public int GetHashCode(HealthSnapshot s) => s.AtUtc.GetHashCode();
    }
}
