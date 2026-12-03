using RMPCS.Core;

// v0.15.5: sign-in impact parsing, removed-app tracking and the large file finder. Large file checks use a
// private temporary folder; nothing else is touched.
internal static class Version0155Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Sign-in impact
        string Event(params (string Name, string Value)[] data) => "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>100</EventID></System><EventData>"
            + string.Concat(data.Select(d => $"<Data Name='{d.Name}'>{d.Value}</Data>")) + "</EventData></Event>";
        var at = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var bootData = BootPerformance.Data(Event(("BootTime", "45000"), ("MainPathBootTime", "20000"), ("BootPostBootTime", "25000"), ("BootNumStartupApps", "14")));
        check(BootPerformance.Parse(100, at, bootData) is BootRecord { TotalMs: 45000, MainPathMs: 20000, PostBootMs: 25000, StartupApps: 14 }, "start timing events are read by field name");
        check(BootPerformance.Parse(100, at, BootPerformance.Data(Event(("BootTime", "99999999")))) is null && BootPerformance.Parse(100, at, BootPerformance.Data(Event(("BootTime", "abc")))) is null, "implausible or unreadable timings are ignored");
        var slowData = BootPerformance.Data(Event(("Name", "OneDrive.exe"), ("FriendlyName", "Microsoft OneDrive"), ("TotalTime", "3000"), ("DegradationTime", "2100")));
        check(BootPerformance.Parse(101, at, slowData) is SlowItem { Kind: "App", Name: "OneDrive.exe", DegradationMs: 2100 } && BootPerformance.Parse(103, at, slowData) is SlowItem { Kind: "Service" } && BootPerformance.Parse(200, at, slowData) is null, "apps, services and unknown events are told apart");
        check(BootPerformance.Data("<x").Count == 0 && BootPerformance.Data("<!DOCTYPE x [<!ENTITY a 'b'>]><Event><EventData><Data Name='BootTime'>&a;</Data></EventData></Event>").Count == 0, "malformed XML and DTDs give no data");
        var items = new[] { new SlowItem(at, "App", "OneDrive.exe", "Microsoft OneDrive", 3000, 2000), new SlowItem(at.AddDays(1), "App", "onedrive.exe", "Microsoft OneDrive", 3000, 4000), new SlowItem(at, "Driver", "fixture.sys", "", 500, 300) };
        var grouped = BootPerformance.Group(items, ["OneDrive.exe", "Other.exe"]);
        check(grouped.Count == 2 && grouped[0] is { Name: "onedrive.exe", Times: 2, AverageDegradationMs: 3000, InStartupList: true } && grouped[0].Display == "Microsoft OneDrive (onedrive.exe)" && grouped[1] is { Kind: "Driver", InStartupList: false }, "repeated items are grouped, worst first, and startup apps are pointed out");
        var boots = Enumerable.Range(0, 12).Select(i => new BootRecord(at.AddDays(-i), 40000 + i * 1000, 20000, 20000 + i * 1000, 10)).ToArray();
        string summary = BootPerformance.Summary(boots, grouped, at);
        check(summary.Contains("12 starts") && summary.Contains("Typical start (last 10): 45 s") && summary.Contains("1 is in your startup list") && !summary.Contains("out of date"), "the summary uses the median of recent starts and counts flagged startup apps");
        check(BootPerformance.Summary(boots, grouped, at.AddDays(BootPerformance.StaleDays + 1)).Contains("may be out of date"), "old records are labelled as possibly out of date");
        check(BootPerformance.Summary([], [], at).Contains("hasn't recorded"), "an empty log is explained");
        check(BootPerformance.Seconds(2100) == "2.1 s" && BootPerformance.Seconds(45000) == "45 s", "durations read naturally");

        // Removed-app tracking
        InstalledApp App(string name, string id, string publisher = "Fixture", string source = "Registry") => new(name, "1", publisher, "Machine", source, @"C:\Program Files\" + name, null, id);
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var first = new[] { App("Alpha", "a"), App("Beta 1.0", "b"), App("Store app", "s", source: "Packaged (Store)"), App("Gamma", "g") };
        var (s1, r1) = InstalledAppMemory.Update(InstalledAppMemory.Empty, first, true, now);
        check(r1.Count == 0 && s1.Apps.Count == 3 && s1.Apps.All(a => a.Identity != "s"), "the first read records desktop apps only and reports nothing removed");
        var second = new[] { App("Alpha", "a"), App("Beta 2.0", "b2") };
        var (s2, r2) = InstalledAppMemory.Update(InstalledAppMemory.Parse(InstalledAppMemory.Format(s1)), second, true, now.AddDays(1));
        check(r2.Select(r => r.App.Name).SequenceEqual(["Gamma"]), "a missing app is reported removed, but an upgrade under a new key is not");
        var (s3, r3) = InstalledAppMemory.Update(s2, [App("Alpha", "a")], false, now.AddDays(2));
        check(r3.Count == 0 && s3.Apps.Count == s2.Apps.Count, "partial reads never report removals or replace the list");
        var (s4, _) = InstalledAppMemory.Update(s2, second.Append(App("Gamma", "g")).ToArray(), true, now.AddDays(2));
        check(s4.RemovedApps.Count == 0, "an app that comes back is no longer offered");
        var (s5, _) = InstalledAppMemory.Update(s2, second, true, now.AddDays(1 + InstalledAppMemory.RemovedDays + 1));
        check(s5.RemovedApps.Count == 0, $"removed apps are offered for {InstalledAppMemory.RemovedDays} days");
        check(InstalledAppMemory.Parse("{bad").Apps.Count == 0 && InstalledAppMemory.Parse("{\"Version\":2,\"Apps\":[],\"RemovedApps\":[]}") == InstalledAppMemory.Empty && InstalledAppMemory.Parse(null) == InstalledAppMemory.Empty, "unreadable or newer memory files start fresh");
        check(InstalledAppMemory.ToApp(s2.RemovedApps[0].App) is { Name: "Gamma", Identity: "g", Location: @"C:\Program Files\Gamma" }, "a removed app keeps what the leftover review needs");

        // Large files
        string temp = Path.Combine(Path.GetTempPath(), "RMPCS-large-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            string a = Path.Combine(temp, "Videos"), b = Path.Combine(a, "Music");
            Directory.CreateDirectory(b);
            void Make(string path, long size) { using var f = new FileStream(path, FileMode.CreateNew); f.SetLength(size); }
            Make(Path.Combine(a, "big.mkv"), 3L << 20); Make(Path.Combine(b, "bigger.flac"), 5L << 20); Make(Path.Combine(a, "small.txt"), 10);
            string hidden = Path.Combine(a, "hidden.bin"); Make(hidden, 4L << 20); File.SetAttributes(hidden, FileAttributes.Hidden);
            check(Throws(() => LargeFileScan.Scan([(a, "Videos")], 1000, CancellationToken.None)), "the minimum size must be at least 1 MB");
            var scan = LargeFileScan.Scan([(a, "Videos"), (b, "Music")], 2L << 20, CancellationToken.None);
            check(scan.Entries.Select(e => Path.GetFileName(e.Path)).SequenceEqual(["bigger.flac", "big.mkv"]) && scan.Matched == 2, "large files are listed largest first; hidden and small files are skipped; nested roots are walked once");
            check(scan.Entries.All(e => e.Location == "Videos"), "nested folders are reported under the outer folder");
            var recycled = new List<string>();
            File.AppendAllText(Path.Combine(a, "big.mkv"), "x");
            var result = scan.Remove(scan.Entries.Select(e => e.Id).Append("unknown").ToArray(), p => { recycled.Add(p); return true; }, CancellationToken.None);
            check(result is { Recycled: 1, Skipped: 2 } && recycled.SequenceEqual([Path.Combine(b, "bigger.flac")]), "changed files and unknown ids are skipped at removal");
            check(LargeFileScan.SizeLabel(500L << 20) == "500 MB" && LargeFileScan.SizeLabel(5L << 30) == "5 GB", "size choices read naturally");
        }
        finally { try { foreach (var f in Directory.EnumerateFiles(temp, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(temp, true); } catch (IOException) { } }
    }

    private static bool Throws(Action action) { try { action(); return false; } catch (ArgumentException) { return true; } }
}
