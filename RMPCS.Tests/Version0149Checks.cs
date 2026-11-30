using System.Diagnostics;
using System.Security.Cryptography;
using RMPCS.Core;

// v0.14.9: restart status (#6), crash details (#8), disk space breakdown (#7), installed-files check (#4).
internal static class Version0149Checks
{
    internal static void Run(Action<bool, string> check, string fixture)
    {
        // #6 restart status
        var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var clean = new RestartStatus(false, false, false, false, TimeSpan.FromHours(30), now.AddDays(-2), "Cumulative Update", 2);
        string text = RestartReport.Format(clean, now);
        check(text.StartsWith("No restart is pending.") && text.Contains("1d 6h 0m") && text.Contains("2 days ago") && text.Contains("succeeded") && !text.Contains("Restart before running DISM"), "a clean PC reports no pending restart and the last update");
        var renames = clean with { FileRenames = true };
        check(!renames.RepairBlockingRestart && RestartReport.Format(renames, now).Contains("queued to be replaced"), "queued file replacements alone do not count as a Windows update restart");
        var pending = clean with { ServicingRestart = true, UpdateRestart = true, ServicingBusy = true };
        string blocked = RestartReport.Format(pending, now);
        check(pending.RepairBlockingRestart && blocked.StartsWith("Restart needed") && blocked.Contains("servicing") && blocked.Contains("Restart before running DISM or SFC"), "servicing or Windows Update restarts block repairs with a clear reason");
        check(RestartReport.Format(clean with { LastUpdateInstalled = now.AddDays(-60) }, now).Contains("over 45 days") && RestartReport.Format(clean with { LastUpdateInstalled = null, HistoryError = "denied" }, now).Contains("not available (denied)"), "stale or unavailable update history is called out");

        // #8 crash details
        check(CrashHistory.StopCode("0x000000d1 (0x0, 0x2, 0x0, 0xfffff80000000000)") == "0x000000D1 DRIVER_IRQL_NOT_LESS_OR_EQUAL" && CrashHistory.StopCode("292") == "0x00000124 WHEA_UNCORRECTABLE_ERROR", "stop codes parse from WER text and Kernel-Power numbers and get their names");
        check(CrashHistory.StopCode("0x12345678") == "0x12345678" && CrashHistory.StopCode("") == "unknown stop code" && CrashHistory.StopCode("0") == "unknown stop code" && CrashHistory.StopCode("junk") == "unknown stop code", "unknown or missing stop codes are not guessed");
        var events = new List<CrashEvent>
        {
            new(now.AddDays(-1), "crash", "game.exe", "module gpu.dll"), new(now.AddDays(-2), "crash", "game.exe", "module gpu.dll"), new(now.AddDays(-3), "crash", "GAME.EXE", "module other.dll"),
            new(now.AddDays(-1), "bluescreen", "0x00000133 DPC_WATCHDOG_VIOLATION", ""), new(now.AddDays(-4), "shutdown", "Lost power or was reset without shutting down", ""),
        };
        string crashes = CrashHistory.Format(events, [("112026-01.dmp", now.AddDays(-1), 1_048_576)], 7, ["System reached its 200-event sample limit"]);
        check(crashes.Contains("last 7 days") && crashes.Contains("game.exe ×3") && crashes.Contains("module gpu.dll") && crashes.Contains("Blue screens (stop errors): 1") && crashes.Contains("DPC_WATCHDOG_VIOLATION") && crashes.Contains("Unexpected shutdowns or restarts: 1"), "crash details group apps case-insensitively with the most common module");
        check(crashes.Contains("112026-01.dmp") && crashes.Contains("Note: System reached") && crashes.Contains("no event message text"), "crash details list dump files, sampling notes and their privacy scope");

        // #7 disk space breakdown
        string root = Path.Combine(fixture, "usage"); Directory.CreateDirectory(Path.Combine(root, "big", "nested")); Directory.CreateDirectory(Path.Combine(root, "small"));
        File.WriteAllBytes(Path.Combine(root, "big", "nested", "movie.mp4"), new byte[300_000]); File.WriteAllBytes(Path.Combine(root, "big", "a.txt"), new byte[1000]);
        File.WriteAllBytes(Path.Combine(root, "small", "b.txt"), new byte[2000]); File.WriteAllBytes(Path.Combine(root, "loose.bin"), new byte[500]);
        string outside = Path.Combine(fixture, "outside"); Directory.CreateDirectory(outside); File.WriteAllBytes(Path.Combine(outside, "huge.iso"), new byte[900_000]);
        bool junction = false;
        try { using var mk = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{Path.Combine(root, "link")}\" \"{outside}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); mk!.WaitForExit(10000); junction = mk.ExitCode == 0; } catch { }
        var usage = DiskUsage.Scan(root, default);
        check(usage.TotalBytes == 303_500 && usage.Files == 4 && usage.TopFolders[0] == ("big", 301_000, 2) && usage.LooseBytes == 500 && usage.TopTypes[0].Type == ".mp4" && usage.LargestFiles[0].Bytes == 300_000 && !usage.Limited, "disk breakdown totals folders, file types and largest files");
        if (junction) check(usage.Skipped >= 1 && usage.LargestFiles.All(f => !f.Path.Contains("huge.iso")), "disk breakdown never follows folder links");
        string report = DiskUsage.Format(usage, TimeSpan.FromSeconds(1));
        check(report.Contains("LARGEST FOLDERS") && report.Contains("big") && report.Contains("(files directly in this folder)") && report.Contains("nothing was moved or deleted"), "disk breakdown text is labeled read-only");
        foreach (string bad in new[] { @"\\server\share", "relative", @"C:\does-not-exist-" + Guid.NewGuid().ToString("N"), @"C:\x:stream" })
        { bool refused = false; try { DiskUsage.Folder(bad); } catch (IOException) { refused = true; } check(refused, "disk breakdown refuses network, relative, missing and stream paths"); }
        using (var cancelled = new CancellationTokenSource()) { cancelled.Cancel(); bool stopped = false; try { DiskUsage.Scan(root, cancelled.Token); } catch (OperationCanceledException) { stopped = true; } check(stopped, "disk breakdown can be stopped"); }
        if (junction) Directory.Delete(Path.Combine(root, "link"));

        // #4 installed-files check
        string app = Path.Combine(fixture, "app"); Directory.CreateDirectory(app);
        string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        byte[] one = [1, 2, 3], two = [4, 5, 6];
        File.WriteAllBytes(Path.Combine(app, "RMPCS.dll"), one); File.WriteAllBytes(Path.Combine(app, "RMPCS.exe"), two);
        File.WriteAllText(Path.Combine(app, InstallIntegrity.ListName), $"{Hash(one)}  RMPCS.dll\r\n{Hash(two)}  RMPCS.exe\r\n");
        var ok = InstallIntegrity.Check(app, default);
        check(ok.Checked == 2 && ok.Missing.Count == 0 && ok.Changed.Count == 0 && InstallIntegrity.Format(ok, true).StartsWith("All 2 RMPCS files match"), "an unchanged copy passes the installed-files check");
        File.WriteAllBytes(Path.Combine(app, "RMPCS.dll"), [9]); File.Delete(Path.Combine(app, "RMPCS.exe"));
        var broken = InstallIntegrity.Check(app, default);
        check(broken.Changed.SequenceEqual(new[] { "RMPCS.dll" }) && broken.Missing.SequenceEqual(new[] { "RMPCS.exe" }) && InstallIntegrity.Format(broken, true).Contains("Repair installation") && InstallIntegrity.Format(broken, false).Contains("portable ZIP"), "changed and missing files are reported with the right fix for each edition");
        File.Delete(Path.Combine(app, InstallIntegrity.ListName));
        bool noList = false; try { InstallIntegrity.Check(app, default); } catch (FileNotFoundException) { noList = true; } check(noList, "a copy without a file list says it cannot be checked");
        // The app's upgrade code must match the MSI's, or Repair installation cannot find the installed product.
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string source = Path.Combine(dir.FullName, "RMPCS.Packaging", "PackageVersion.cs");
            if (!File.Exists(source)) continue;
            check(File.ReadAllText(source).Contains("UpgradeCode = \"" + InstallIntegrity.UpgradeCode + "\""), "the app's upgrade code matches the installer package");
            break;
        }
    }
}
