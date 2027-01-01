using System.Xml.Linq;
using RMPCS.Core;

// v0.15.3: delayed startup task rules, driver inventory parsing and after-uninstall leftover review.
// Leftover checks use a private temporary folder; registry probes are fixtures; nothing else is touched.
internal static class Version0153Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Delayed startup
        string id = new('a', 64);
        var user = new StartupItem(id, "Fixture Chat", "\"C:\\Fixture\\chat.exe\" --minimized", "User64", true, false, "");
        bool Exists(string path) => path.Equals(@"C:\Fixture\chat.exe", StringComparison.OrdinalIgnoreCase) || path.Equals(@"C:\Windows\System32\cmd.exe", StringComparison.OrdinalIgnoreCase);
        check(DelayedStartup.TaskName(user) == DelayedStartup.Prefix + new string('a', 32), "delayed task names use RMPCS's prefix and the entry identity");
        check(Throws(() => DelayedStartup.TaskName(user with { Id = "..\\x" })), "non-hex entry identities can't name a task");
        check(DelayedStartup.Plan(user, s => s, Exists) is { Program: @"C:\Fixture\chat.exe", Arguments: "--minimized", Problem: null }, "a current-user entry starting a local program can be delayed");
        check(DelayedStartup.Plan(user with { Scope = "Machine64" }, s => s, Exists).Problem is not null, "all-user entries are never delayed");
        check(DelayedStartup.Plan(user with { Command = @"C:\Windows\System32\cmd.exe /c start x" }, s => s, Exists).Problem?.Contains("general-purpose") == true, "entries that start through a general Windows tool are refused");
        check(DelayedStartup.Plan(user with { Command = @"""C:\Missing\app.exe""" }, s => s, Exists).Problem is not null, "entries whose program is missing are refused");
        check(DelayedStartup.Plan(user with { Command = "a\u0001b" }, s => s, Exists).Problem is not null, "control characters are refused");
        string sid = "S-1-5-21-1-2-3-1001";
        string xml = DelayedStartup.TaskXml(sid, user, @"C:\Fixture\chat.exe", "--minimized", 60);
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task"; var task = XDocument.Parse(xml);
        check(task.Descendants(ns + "RunLevel").Single().Value == "LeastPrivilege" && task.Descendants(ns + "LogonType").Single().Value == "InteractiveToken", "delayed tasks run as the signed-in user with least privilege");
        check(task.Descendants(ns + "LogonTrigger").Single().Element(ns + "UserId")?.Value == sid && task.Descendants(ns + "Principal").Single().Element(ns + "UserId")?.Value == sid, "the trigger and principal are limited to the same user");
        check(task.Descendants(ns + "AllowStartOnDemand").Single().Value == "false" && task.Descendants(ns + "Command").Single().Value == @"C:\Fixture\chat.exe" && task.Descendants(ns + "Arguments").Single().Value == "--minimized", "the task starts only the original program and arguments, and can't be started on demand");
        check(DelayedStartup.ParseDelay(xml) == 60, "the delay is read back from RMPCS's own task");
        check(DelayedStartup.ParseDelay(xml.Replace("PT60S", "PT45S")) is null && DelayedStartup.ParseDelay("<x") is null && DelayedStartup.ParseDelay(null) is null, "edited, malformed or missing tasks read as no known delay");
        check(Throws(() => DelayedStartup.TaskXml(sid, user, @"C:\Fixture\chat.exe", "", 45)) && Throws(() => DelayedStartup.TaskXml("S-1-5<x>", user, @"C:\Fixture\chat.exe", "", 30)) && Throws(() => DelayedStartup.TaskXml(sid, user, "chat.exe", "", 30)), "unsupported delays, invalid SIDs and relative programs are rejected");
        check(DelayedStartup.DelayLabel(30) == "30 seconds" && DelayedStartup.DelayLabel(60) == "1 minute" && DelayedStartup.DelayLabel(120) == "2 minutes", "delay labels read naturally");
        check(DelayedStartup.Confirmation(user, @"C:\Fixture\chat.exe", "--minimized", 30).Contains("not administrator"), "the delay confirmation says the app keeps normal rights");

        // Driver inventory
        string drivers = "Microsoft PnP Utility\r\n<?xml version=\"1.0\" encoding=\"utf-8\"?><PnpUtil Version=\"10\"><Driver DriverName=\"oem5.inf\"><OriginalName>net.inf</OriginalName><ProviderName>Fixture Inc.</ProviderName><ClassName>Net</ClassName><DriverVersion>01/02/2024 2.0.0.1</DriverVersion><SignerName>WHCP</SignerName></Driver>"
            + "<Driver DriverName=\"oem9.inf\"><OriginalName>net.inf</OriginalName><ProviderName>Fixture Inc.</ProviderName><ClassName>Net</ClassName><DriverVersion>05/06/2025 2.1.0.0</DriverVersion><SignerName>WHCP</SignerName></Driver>"
            + "<Driver DriverName=\"oem1.inf\"><OriginalName>audio.inf</OriginalName><ProviderName>Other</ProviderName><ClassName>Media</ClassName><DriverVersion>unknown</DriverVersion></Driver></PnpUtil>";
        var list = DriverInventory.Parse(drivers) ?? [];
        check(list is { Count: 3 }, "pnputil XML is parsed after its banner line");
        check(list.Single(d => d.PublishedName == "oem5.inf") is { OlderCopy: true, Version: "2.0.0.1" } && list.Single(d => d.PublishedName == "oem9.inf") is { OlderCopy: false, Date: { Year: 2025, Month: 5, Day: 6 } }, "older copies of the same package are labelled and dates are read as month/day/year");
        check(list.Single(d => d.PublishedName == "oem1.inf") is { Date: null, Version: "unknown", OlderCopy: false }, "unreadable versions are kept as text");
        check(DriverInventory.Parse("Invalid argument") is null && DriverInventory.Parse("<PnpUtil><Driver") is null && DriverInventory.Parse("<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY a \"b\">]><PnpUtil/>") is null, "plain text, broken XML and DTDs are not read as a driver list");
        check(DriverInventory.Summary(list).Contains("1 is an older copy") && DriverInventory.Summary(list).Contains("2 providers"), "the summary counts providers and older copies");
        check(DriverInventory.ExportArguments(@"C:\Backups\RMPCS driver backup 1") is ["/export-driver", "*", @"C:\Backups\RMPCS driver backup 1"] && Throws(() => DriverInventory.ExportArguments("relative")) && Throws(() => DriverInventory.ExportArguments("C:\\a\"b")), "the export command is fixed and only takes a full folder path");
        check(DriverInventory.BackupFolderName(new DateTime(2026, 12, 3, 14, 5, 9)) == "RMPCS driver backup 2026-12-03 140509", "backup folders get a new timestamped name");

        // Leftover review
        check(LeftoverScan.NameVariants("WinRAR 7.23 (64-bit)").SequenceEqual(["WinRAR 7.23 (64-bit)", "WinRAR 7.23", "WinRAR"]) && LeftoverScan.NameVariants("Go").Count == 0 && LeftoverScan.NameVariants("Microsoft").Count == 0, "name variants drop architecture and version suffixes and skip short or generic names");
        check(LeftoverScan.PublisherVariants("Fixture Software, Inc.").SequenceEqual(["Fixture Software"]) && LeftoverScan.PublisherVariants("Fixture Co").SequenceEqual(["Fixture Co", "Fixture"]), "publisher variants drop company suffixes and names Windows folders cannot have");
        string temp = Path.Combine(Path.GetTempPath(), "RMPCS-leftover-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            string programs = Path.Combine(temp, "Program Files"), roaming = Path.Combine(temp, "Roaming");
            Directory.CreateDirectory(Path.Combine(programs, "Fixture App", "bin")); File.WriteAllText(Path.Combine(programs, "Fixture App", "bin", "a.dll"), "12345");
            Directory.CreateDirectory(Path.Combine(roaming, "Fixture Co", "Fixture App")); File.WriteAllText(Path.Combine(roaming, "Fixture Co", "Fixture App", "settings.ini"), "x");
            Directory.CreateDirectory(Path.Combine(programs, "Shared Tool")); Directory.CreateDirectory(Path.Combine(programs, "Other App"));
            Directory.CreateDirectory(Path.Combine(roaming, "Fixture Co", "Shared")); Directory.CreateDirectory(Path.Combine(programs, "Fixture App 2"));
            var app = new InstalledApp("Fixture App 2.0 (x64)", "2.0", "Fixture Co", "Machine", "Registry", Path.Combine(programs, "Fixture App"), null, "fixture");
            var others = new[] { new InstalledApp("Other App", "1", "Someone", "Machine", "Registry", Path.Combine(programs, "Shared Tool"), null, "o1"), new InstalledApp("Fixture App 2", "1", "Fixture Co", "Machine", "Registry", "", null, "o2") };
            var keys = new[] { @"HKEY_CURRENT_USER\Software\Fixture Co\Fixture App", @"HKEY_LOCAL_MACHINE\SOFTWARE\Fixture App" };
            var roots = new[] { (programs, "Program Files"), (roaming, "AppData (Roaming)") };
            var scan = LeftoverScan.Scan(app, roots, others, k => keys.Contains(k), [], CancellationToken.None);
            var folders = scan.Entries.Where(x => x.Removable).Select(x => x.Path).ToArray();
            check(folders.Length == 2 && folders.Contains(Path.Combine(programs, "Fixture App")) && folders.Contains(Path.Combine(roaming, "Fixture Co", "Fixture App")), "the install folder and an exact-name folder in the publisher's folder are found");
            check(!folders.Any(f => f.EndsWith("Shared Tool") || f.EndsWith("Other App") || f.EndsWith("Fixture App 2") || f.EndsWith("Fixture Co")), "other apps' folders, matching names of installed apps and the publisher folder are never offered");
            check(scan.Entries.Where(x => !x.Removable).Select(x => x.Path).Order().SequenceEqual(keys.Order()) && scan.Entries.All(x => x.Removable == (x.Kind == "Folder")), "registry keys are listed for review only");
            check(scan.Entries.Single(x => x.Path == Path.Combine(programs, "Fixture App")) is { Bytes: 5, Files: 2 }, "folder size and item count are measured");
            check(LeftoverScan.Scan(app, roots, others, _ => false, [Path.Combine(programs, "Fixture App", "bin")], CancellationToken.None).Entries.All(x => x.Path != Path.Combine(programs, "Fixture App")), "folders containing a protected path are never offered");
            check(LeftoverScan.Scan(app with { Location = temp }, roots, others, _ => false, [], CancellationToken.None).Entries.All(x => x.Path != temp), "an install folder outside the standard locations is not offered");
            var perUser = app with { Scope = LeftoverScan.UserScope };
            check(LeftoverScan.Scan(perUser, roots, others, _ => false, [], CancellationToken.None, [roaming]).Entries.Where(x => x.Removable).Select(x => x.Path).SequenceEqual([Path.Combine(roaming, "Fixture Co", "Fixture App")]), "a per-user app is looked for only in the user's own folders, never at its reported Program Files location");
            check(LeftoverScan.Scan(perUser, roots, others, _ => false, [], CancellationToken.None).Entries.All(x => !x.Removable), "a per-user app offers no folders when the user's own folders are unknown");
            check(LeftoverScan.Scan(app, roots, others, _ => false, [], CancellationToken.None, [roaming]).Entries.Any(x => x.Path == Path.Combine(programs, "Fixture App")), "an all-users app is still looked for in the standard program folders");
            var recycled = new List<string>();
            string changed = scan.Entries.Single(x => x.Path.StartsWith(roaming)).Id, install = scan.Entries.Single(x => x.Path.StartsWith(programs)).Id, key = scan.Entries.First(x => !x.Removable).Id;
            File.WriteAllText(Path.Combine(roaming, "Fixture Co", "Fixture App", "new.txt"), "changed");
            // Name-based folder review cannot prove ownership. Even an unchanged reported install folder must never be recycled.
            string[] retained = [Path.Combine(programs, "Fixture App", "bin", "a.dll"), Path.Combine(roaming, "Fixture Co", "Fixture App", "settings.ini"), Path.Combine(roaming, "Fixture Co", "Fixture App", "new.txt")];
            byte[][] original = retained.Select(File.ReadAllBytes).ToArray();
            bool Preserved() => retained.Select((p, i) => File.Exists(p) && File.ReadAllBytes(p).SequenceEqual(original[i])).All(x => x);
            bool Recycle(string p) { recycled.Add(p); return true; }
            var result = scan.Remove([changed, install, key, "unknown"], Recycle, CancellationToken.None);
            check(result is { Recycled: 0, Skipped: 4, Cancelled: false } && recycled.Count == 0 && Preserved(), "changed and unchanged folders, registry keys and unknown ids all refuse recycling and preserve exact bytes");
            check(scan.Remove([install, install], Recycle, CancellationToken.None) is { Recycled: 0, Skipped: 1, Cancelled: false } && recycled.Count == 0 && Preserved(), "repeat/duplicate selection remains fail-closed with exact bytes retained");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            check(scan.Remove([changed, install, key, "unknown"], Recycle, cancellation.Token) is { Recycled: 0, Skipped: 4, Cancelled: true } && recycled.Count == 0 && Preserved(), "cancelled leftover review also refuses every recycler and preserves exact bytes");
        }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
    }

    private static bool Throws(Action action) { try { action(); return false; } catch (ArgumentException) { return true; } }
}
