using System.Text;
using RMPCS.Core;

// v0.15.2: broken shortcut parsing/classification, empty folder scanning and Windows component cleanup rules.
// Shortcut bytes are built here; folder checks use a private temporary folder; nothing outside it is touched.
internal static class CleanupFinderChecks
{
    // Minimal MS-SHLLINK writer for fixtures.
    internal static byte[] Lnk(string? unicodePath = null, string? asciiPath = null, bool network = false, string? envTarget = null, bool darwin = false, bool idList = false, string? arguments = null, string? asciiSuffix = null)
    {
        uint flags = 0x80; // IsUnicode
        if (idList) flags |= 0x1;
        if (unicodePath is not null || asciiPath is not null || network) flags |= 0x2;
        if (arguments is not null) flags |= 0x20;
        if (envTarget is not null) flags |= 0x200;
        if (darwin) flags |= 0x1000;
        var data = new List<byte>();
        void U32(uint v) => data.AddRange(BitConverter.GetBytes(v));
        void U16(ushort v) => data.AddRange(BitConverter.GetBytes(v));
        U32(0x4C); data.AddRange(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray()); U32(flags); data.AddRange(new byte[76 - 24]);
        if (idList) { U16(4); data.AddRange(new byte[] { 2, 0, 0, 0 }); }
        if ((flags & 0x2) != 0)
        {
            bool unicode = unicodePath is not null; uint header = unicode ? 0x24u : 0x1Cu;
            var body = new List<byte>(); var volume = new byte[0x14]; BitConverter.GetBytes(0x14u).CopyTo(volume, 0); BitConverter.GetBytes(0x10u).CopyTo(volume, 12);
            uint volumeAt = header; body.AddRange(volume);
            uint asciiAt = header + (uint)body.Count; body.AddRange(Encoding.ASCII.GetBytes(asciiPath ?? "")); body.Add(0);
            uint suffixAt = header + (uint)body.Count; body.AddRange(Encoding.ASCII.GetBytes(asciiSuffix ?? "")); body.Add(0);
            uint networkAt = 0;
            if (network) { networkAt = header + (uint)body.Count; body.AddRange(new byte[0x14]); }
            uint unicodeAt = 0, unicodeSuffixAt = 0;
            if (unicode) { unicodeAt = header + (uint)body.Count; body.AddRange(Encoding.Unicode.GetBytes(unicodePath!)); body.AddRange(new byte[2]); unicodeSuffixAt = header + (uint)body.Count; body.AddRange(new byte[2]); }
            uint infoFlags = (unicodePath is not null || asciiPath is not null ? 1u : 0u) | (network ? 2u : 0u);
            U32(header + (uint)body.Count); U32(header); U32(infoFlags); U32(volumeAt); U32(asciiPath is null && !unicode ? 0 : asciiAt); U32(networkAt); U32(suffixAt);
            if (unicode) { U32(unicodeAt); U32(unicodeSuffixAt); }
            data.AddRange(body);
        }
        if (arguments is not null) { U16((ushort)arguments.Length); data.AddRange(Encoding.Unicode.GetBytes(arguments)); }
        if (envTarget is not null) { U32(0x314); U32(0xA0000001); var ansi = new byte[260]; Encoding.ASCII.GetBytes(envTarget).CopyTo(ansi, 0); data.AddRange(ansi); var wide = new byte[520]; Encoding.Unicode.GetBytes(envTarget).CopyTo(wide, 0); data.AddRange(wide); }
        if (darwin) { U32(0x314); U32(0xA0000006); data.AddRange(new byte[0x314 - 8]); }
        U32(0);
        return data.ToArray();
    }

    internal static void Run(Action<bool, string> check)
    {
        // Parsing
        check(ShortcutFile.Read(Lnk(unicodePath: @"C:\Program Files\Fixture\app.exe", arguments: "--fixture")) is { Kind: ShortcutKind.Path, Target: @"C:\Program Files\Fixture\app.exe", Arguments: "--fixture" }, "a Unicode local path and arguments are read from LinkInfo and StringData");
        check(ShortcutFile.Read(Lnk(asciiPath: @"D:\Games\", asciiSuffix: @"Old Game\game.exe")).Target == @"D:\Games\Old Game\game.exe", "an ASCII base path and common path suffix are joined");
        check(ShortcutFile.Read(Lnk(asciiPath: @"C:\Cafe\app.exe")) is { Kind: ShortcutKind.Path, Target: @"C:\Cafe\app.exe" }, "plain ASCII paths are accepted");
        var nonAscii = Lnk(asciiPath: @"C:\Cafe\app.exe"); int e = Array.IndexOf(nonAscii, (byte)'e', 90); nonAscii[e] = 0xE9;
        check(ShortcutFile.Read(nonAscii).Kind == ShortcutKind.Unreadable, "code-page-dependent ANSI paths are not guessed");
        check(ShortcutFile.Read(Lnk(unicodePath: @"C:\Old\app.exe", envTarget: @"%ProgramFiles%\Fixture\app.exe")) is { Kind: ShortcutKind.Path, Target: @"%ProgramFiles%\Fixture\app.exe" }, "an environment-variable target takes precedence, as in Explorer");
        check(ShortcutFile.Read(Lnk(unicodePath: @"C:\Program Files\Office\winword.exe", darwin: true)).Kind == ShortcutKind.Advertised, "Windows Installer advertised shortcuts are recognized");
        check(ShortcutFile.Read(Lnk(network: true)).Kind == ShortcutKind.Network, "network-only shortcuts are recognized");
        check(ShortcutFile.Read(Lnk(idList: true)).Kind == ShortcutKind.ShellItem, "ID-list-only shortcuts (Store apps, shell folders) have no file path");
        check(ShortcutFile.Read(Lnk(idList: true, unicodePath: @"C:\Fixture\app.exe")).Target == @"C:\Fixture\app.exe", "an ID list before LinkInfo is skipped correctly");
        var good = Lnk(unicodePath: @"C:\Fixture\app.exe", arguments: "x");
        bool allSafe = true;
        for (int cut = 0; cut < good.Length; cut++) { var r = ShortcutFile.Read(good.AsSpan(0, cut)); if (r.Kind == ShortcutKind.Path && r.Target != @"C:\Fixture\app.exe") allSafe = false; }
        check(allSafe, "every truncation of a shortcut is read safely (no exception, no invented target)");
        var random = new Random(1502); bool fuzzSafe = true;
        for (int i = 0; i < 2000; i++) { var bytes = (byte[])good.Clone(); for (int j = 0; j < 4; j++) bytes[random.Next(20, bytes.Length)] = (byte)random.Next(256); try { ShortcutFile.Read(bytes); } catch { fuzzSafe = false; } }
        check(fuzzSafe, "corrupted shortcut bytes never throw");
        check(ShortcutFile.Read(new byte[100]).Kind == ShortcutKind.Unreadable && ShortcutFile.Read(Encoding.ASCII.GetBytes("[InternetShortcut]\nURL=https://x")).Kind == ShortcutKind.Unreadable, "non-shortcut files are unreadable, not broken");
        check(ShortcutFile.Read(new byte[ShortcutFile.MaximumBytes + 1]).Kind == ShortcutKind.Unreadable, "oversized files are refused");

        // Classification
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\Gone\app.exe" };
        string Expand(string s) => s.Replace("%ProgramFiles%", @"C:\Program Files", StringComparison.OrdinalIgnoreCase);
        bool? Exists(string p) => p.StartsWith(@"C:\Locked", StringComparison.OrdinalIgnoreCase) ? null : !missing.Contains(p);
        bool Fixed(string root) => root.Equals(@"C:\", StringComparison.OrdinalIgnoreCase);
        ShortcutCheck C(ShortcutTarget t) => BrokenShortcuts.Check(t, Expand, Exists, Fixed);
        check(C(new(ShortcutKind.Path, @"C:\Gone\app.exe")) is { Verdict: ShortcutVerdict.Broken, Target: @"C:\Gone\app.exe" }, "a missing target on a fixed drive is broken");
        check(C(new(ShortcutKind.Path, @"C:\Here\app.exe")).Verdict == ShortcutVerdict.Working, "an existing target is working");
        check(C(new(ShortcutKind.Path, @"E:\Games\game.exe")) is { Verdict: ShortcutVerdict.Skipped } unplugged && unplugged.Reason.Contains("drive"), "targets on unplugged, removable or optical drives are left alone");
        check(C(new(ShortcutKind.Path, @"C:\Locked\app.exe")).Verdict == ShortcutVerdict.Skipped, "a target that cannot be checked is not called broken");
        check(C(new(ShortcutKind.Path, @"%ProgramFiles%\Fixture\app.exe")) is { Verdict: ShortcutVerdict.Working, Target: @"C:\Program Files\Fixture\app.exe" }, "environment variables are expanded before checking");
        check(C(new(ShortcutKind.Path, @"%UNKNOWN_FIXTURE%\app.exe")).Verdict == ShortcutVerdict.Skipped, "unknown variables are skipped");
        check(C(new(ShortcutKind.Path, @"\\server\share\app.exe")).Verdict == ShortcutVerdict.Skipped && C(new(ShortcutKind.Network)).Verdict == ShortcutVerdict.Skipped, "network targets are skipped");
        check(new[] { @"C:", @"C:relative\app.exe", @"app.exe", @"C:\a\b:stream", @"C:\a\*.exe", "C:\\a\\\u0001.exe", @"\\?\C:\a.exe" }.All(p => C(new(ShortcutKind.Path, p)).Verdict == ShortcutVerdict.Skipped), "relative, device, stream, wildcard and control-character paths are skipped");
        check(new[] { ShortcutKind.Advertised, ShortcutKind.ShellItem, ShortcutKind.Unreadable }.All(k => C(new(k)).Verdict == ShortcutVerdict.Skipped), "advertised, shell-item and unreadable shortcuts are skipped");
        check(BrokenShortcuts.Unsupported(FileAttributes.ReparsePoint) && BrokenShortcuts.Unsupported(FileAttributes.Offline) && BrokenShortcuts.Unsupported((FileAttributes)0x400000) && !BrokenShortcuts.Unsupported(FileAttributes.Archive), "linked and cloud-only shortcut files are not opened");

        // Real scan and removal in a private temporary folder (C: is a fixed drive on Windows).
        string work = Path.Combine(Path.GetTempPath(), "rmpcs-finder-" + Guid.NewGuid().ToString("N"));
        try
        {
            string menu = Path.Combine(work, "Menu"), gone = Path.Combine(work, "gone-" + Guid.NewGuid().ToString("N"), "app.exe"), present = Path.Combine(work, "present.exe");
            Directory.CreateDirectory(Path.Combine(menu, "Sub")); File.WriteAllText(present, "x");
            File.WriteAllBytes(Path.Combine(menu, "Broken.lnk"), Lnk(unicodePath: gone));
            File.WriteAllBytes(Path.Combine(menu, "Sub", "Broken too.lnk"), Lnk(unicodePath: gone));
            File.WriteAllBytes(Path.Combine(menu, "Working.lnk"), Lnk(unicodePath: present));
            File.WriteAllBytes(Path.Combine(menu, "Store app.lnk"), Lnk(idList: true));
            File.WriteAllText(Path.Combine(menu, "Readme.txt"), "not a shortcut");
            var scan = ShortcutScan.Scan([(menu, "Fixture menu")], default);
            check(scan.Entries.Count == 2 && scan.Entries.All(x => x.Target == gone && x.Location == "Fixture menu") && scan.Checked == 4 && scan.SkippedReasons.Values.Sum() == 1, "the scan lists only broken shortcuts, including subfolders, and counts skipped ones");
            var recycled = new List<string>();
            File.WriteAllBytes(Path.Combine(menu, "Sub", "Broken too.lnk"), Lnk(unicodePath: present));
            var removal = scan.Remove([.. scan.Entries.Select(x => x.Id), "unknown-id"], p => { recycled.Add(p); return true; }, default);
            check(removal is { Recycled: 1, Skipped: 2 } && recycled.Single().EndsWith("Broken.lnk"), "removal re-checks each shortcut: changed ones and unknown ids are skipped");
            check(scan.Remove([scan.Entries[0].Id], _ => true, default).Skipped == 1, "a shortcut id can only be used once");
            var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            check(ShortcutScan.Scan([(menu, "x")], default).Remove(["a"], _ => true, cancelled.Token).Cancelled, "removal stops when cancelled");

            // Empty folders
            string root = Path.Combine(work, "Personal");
            string[] make = ["Old empty", @"Old nested\A\B", @"Has file", @"New empty", @"Hidden parent\Child", @"Project\.git", @"Project\empty", @"New parent\Old child", @"Nested root\Inner empty"];
            foreach (var m in make) Directory.CreateDirectory(Path.Combine(root, m));
            File.WriteAllText(Path.Combine(root, "Has file", "keep.txt"), "x");
            var hidden = new DirectoryInfo(Path.Combine(root, "Hidden parent", "Child")); hidden.Attributes |= FileAttributes.Hidden;
            var old = DateTime.UtcNow.AddDays(-30);
            foreach (var dir in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) Directory.SetLastWriteTimeUtc(dir, old);
            Directory.SetLastWriteTimeUtc(Path.Combine(root, "New empty"), DateTime.UtcNow);
            Directory.SetLastWriteTimeUtc(Path.Combine(root, "New parent"), DateTime.UtcNow);
            var folders = EmptyFolderScan.Scan([(root, "Fixture"), (Path.Combine(root, "Nested root"), "Inner"), (root, "Duplicate")], DateTime.UtcNow, default);
            var names = folders.Entries.Select(f => Path.GetRelativePath(root, f.Path)).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            check(names.SequenceEqual(["Nested root", "New parent\\Old child", "Old empty", "Old nested"]), "only old, truly empty top-most folders are listed: " + string.Join(", ", names));
            check(folders.Entries.Single(f => f.Path.EndsWith("Old nested")).Subfolders == 2, "nested empty folders are counted under their top-most folder");
            check(folders.Entries.All(f => f.Location == "Fixture"), "a root inside another root (or listed twice) is walked once");
            check(!names.Any(n => n.StartsWith("Project")) && !names.Any(n => n.StartsWith("Hidden")) && !names.Contains("Has file") && !names.Contains("New empty"), "project, hidden-content, non-empty and recently changed folders are excluded");
            File.WriteAllText(Path.Combine(root, "Old empty", "new.txt"), "x");
            var taken = new List<string>();
            string[] selectedIds = [.. folders.Entries.Select(f => f.Id), "unknown-id"];
            string[] retainedFolders = folders.Entries.Select(f => f.Path).ToArray();
            string changedFile = Path.Combine(root, "Old empty", "new.txt"), existingFile = Path.Combine(root, "Has file", "keep.txt");
            byte[] changedBytes = File.ReadAllBytes(changedFile), existingBytes = File.ReadAllBytes(existingFile);
            bool Preserved() => retainedFolders.All(Directory.Exists) && File.Exists(changedFile) && File.Exists(existingFile)
                && File.ReadAllBytes(changedFile).SequenceEqual(changedBytes) && File.ReadAllBytes(existingFile).SequenceEqual(existingBytes);
            bool Recycle(string p) { taken.Add(p); return true; }
            var emptyRemoval = folders.Remove(selectedIds, Recycle, default);
            check(emptyRemoval is { Recycled: 0, Skipped: 5, Cancelled: false } && taken.Count == 0 && Preserved(), "empty folder review refuses all selections including an unchanged folder and unknown id; exact files and folders retained");
            check(folders.Remove([selectedIds[0], selectedIds[0]], Recycle, default) is { Recycled: 0, Skipped: 1, Cancelled: false } && taken.Count == 0 && Preserved(), "repeat/duplicate empty folder review remains read-only");
            check(folders.Remove(selectedIds, Recycle, cancelled.Token) is { Recycled: 0, Skipped: 5, Cancelled: true } && taken.Count == 0 && Preserved(), "cancelled empty folder review retains every folder and exact file bytes");
            check(!EmptyFolderScan.StillEmpty(Path.Combine(root, "Old empty"), root, DateTime.UtcNow) && EmptyFolderScan.StillEmpty(Path.Combine(root, "Old nested"), root, DateTime.UtcNow), "inspection still distinguishes nonempty and eligible empty folders");
            check(!EmptyFolderScan.StillEmpty(Path.Combine(work, "Menu"), root, DateTime.UtcNow) && !EmptyFolderScan.StillEmpty(root, Path.Combine(root, "Old nested"), DateTime.UtcNow), "re-checks refuse folders outside their root");
            check(EmptyFolderScan.Scan([(root, "Fixture")], DateTime.UtcNow, default).Entries.All(f => !f.Path.Equals(root, StringComparison.OrdinalIgnoreCase)), "the chosen root itself is never listed");
            bool refused = false; try { EmptyFolderScan.Scan([(root, "x")], DateTime.UtcNow, default, 0); } catch (ArgumentOutOfRangeException) { refused = true; }
            check(refused && EmptyFolderScan.Scan([(@"C:\", "Drive"), (@"\\server\share", "Network")], DateTime.UtcNow, default) is { Entries.Count: 0, Skipped: 2 }, "zero-day ages, whole drives and network paths are refused");
        }
        finally { try { foreach (var d in Directory.GetDirectories(work, "*", SearchOption.AllDirectories)) new DirectoryInfo(d).Attributes = FileAttributes.Directory; Directory.Delete(work, true); } catch (IOException) { } }

        // Windows component cleanup
        const string dism = "\r\nDeployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nComponent Store (WinSxS) information:\r\n\r\nWindows Explorer Reported Size of Component Store : 8.71 GB\r\n\r\nActual Size of Component Store : 8.52 GB\r\n\r\n    Shared with Windows : 5.98 GB\r\n    Backups and Disabled Features : 2.39 GB\r\n    Cache and Temporary Data :  148.11 MB\r\n\r\nDate of Last Cleanup : 2026-11-20 03:14:07\r\n\r\nNumber of Reclaimable Packages : 3\r\nComponent Store Cleanup Recommended : Yes\r\n\r\nThe operation completed successfully.\r\n";
        var report = ComponentCleanup.Parse(dism);
        check(report is { ActualSize: "8.52 GB", Reclaimable: "2.39 GB", ReclaimablePackages: 3, Recommended: true, Parsed: true }, "DISM's component store analysis is summarized");
        check(ComponentCleanup.Parse(dism.Replace(": Yes", ": No")).Recommended == false && !ComponentCleanup.Parse("Komponentenspeicher : 3").Parsed, "a No recommendation is read and other languages are not guessed");
        var text = ComponentCleanup.Describe(report, 1L << 30, new CleanupPreview(["a", "b"], 2048, 1, DateTime.UtcNow));
        check(text.Contains("cleanup recommended") && text.Contains("3 reclaimable packages") && text.Contains("1.00 GiB") && text.Contains("2 files") && text.Contains("1 skipped"), "the check result lists each item");
        check(ComponentCleanup.Describe(new(null, null, null, null), null, null).Contains("activity log") , "an unreadable analysis points to the activity log");
        check(ComponentCleanup.CleanupArguments.SequenceEqual(["/Online", "/Cleanup-Image", "/StartComponentCleanup"]) && ComponentCleanup.AnalyzeArguments.SequenceEqual(["/Online", "/Cleanup-Image", "/AnalyzeComponentStore"]), "DISM uses exact fixed arguments");
        var confirm = ComponentCleanup.Confirmation(new(true, true, true));
        check(!string.Join(' ', ComponentCleanup.CleanupArguments).Contains("ResetBase", StringComparison.OrdinalIgnoreCase) && confirm.Contains("no /ResetBase") && confirm.Contains("cannot be stopped") && confirm.Contains("Nothing runs on a schedule"), "component cleanup never uses /ResetBase and says it cannot be stopped");
        check(!ComponentCleanup.Confirmation(new(false, true, false)).Contains("DISM") && new ComponentChoice(false, false, false).IsEmpty, "the confirmation lists only the selected items");
        check(ComponentCleanup.DeliveryCacheDeleteScript == "DeliveryOptimization\\Delete-DeliveryOptimizationCache -Force" && ComponentCleanup.DeliveryCacheSizeScript.StartsWith("(DeliveryOptimization\\Get-DeliveryOptimizationPerfSnap"), "Delivery Optimization uses module-qualified Windows cmdlets only");
        var calm = new RestartStatus(false, false, true, false, TimeSpan.FromHours(1));
        check(ComponentCleanup.Blocked(calm) is null, "pending file renames alone do not block cleanup");
        check(ComponentCleanup.Blocked(calm with { ServicingRestart = true })!.Contains("restart") && ComponentCleanup.Blocked(calm with { UpdateRestart = true }) is not null && ComponentCleanup.Blocked(calm with { ServicingBusy = true })!.Contains("servicing"), "a pending Windows restart or busy servicing blocks cleanup");
        check(ComponentCleanup.DownloadAgeDays == 10, "only update downloads older than 10 days are eligible");
    }
}
