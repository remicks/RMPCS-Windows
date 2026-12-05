using RMPCS.Core;

// v1.0.7 quick wins: update notice text, stop-code meanings, confirmation headings and duplicate keep-rules.
// Duplicate checks use a private temporary folder; nothing else is touched.
internal static class Version107Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Update notice
        string notice = UpdateNotice.Text("v1.0.8");
        check(notice.Contains("v1.0.8") && notice.Contains("Click") && notice.Length < 256, "the update notice names the release, says to click, and fits a Windows notice");
        check(!UpdateNotice.Text("v1.0.8\r\nfake").Contains('\n'), "release tags can't add lines to the notice");

        // Blue screen stop codes
        check(CrashHistory.StopMeaning("0x00000133 DPC_WATCHDOG_VIOLATION") is string dpc && dpc.Contains("driver") && CrashHistory.StopMeaning(CrashHistory.StopCode("0x00000116 (0x1, 0x2)")) is string tdr && tdr.Contains("graphics"), "common stop codes have plain-English meanings");
        check(CrashHistory.StopMeaning("0x0000DEAD") is null && CrashHistory.StopMeaning("unknown stop code") is null && CrashHistory.StopMeaning(null) is null, "unknown or missing stop codes add no guess");
        var now = DateTime.UtcNow;
        string details = CrashHistory.Format([new(now, "bluescreen", "0x00000133 DPC_WATCHDOG_VIOLATION", ""), new(now, "crash", "a.exe", "module b.dll")], [], 7, []);
        check(details.Contains("What it usually means:") && details.IndexOf("What it usually means:", StringComparison.Ordinal) > details.IndexOf("DPC_WATCHDOG", StringComparison.Ordinal), "crash details explain each blue screen under its stop code");
        check(!CrashHistory.Format([new(now, "crash", "a.exe", "module b.dll")], [], 7, []).Contains("What it usually means"), "app crashes get no stop-code text");

        // Confirmation headings
        check(ConfirmText.Split("Move 3 files to the Recycle Bin?\n\nEach file is checked again.") == ("Move 3 files to the Recycle Bin?", "Each file is checked again."), "the question becomes the heading and the rest the explanation");
        check(ConfirmText.Split("Exit RMPCS?") == ("Exit RMPCS?", ""), "a question alone needs no body");
        check(ConfirmText.Split("Line one\nline two\n\nMore") is (ConfirmText.FallbackHeading, _) && ConfirmText.Split(new string('x', 200) + "?\n\nBody").Heading == ConfirmText.FallbackHeading, "multi-line or very long first paragraphs keep a generic heading and the full text");

        // Duplicate keep-rules
        string temp = Path.Combine(Path.GetTempPath(), "RMPCS-107-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            string downloads = Path.Combine(temp, "Downloads"), photos = Path.Combine(temp, "Photos");
            Directory.CreateDirectory(downloads); Directory.CreateDirectory(photos); Directory.CreateDirectory(downloads + "-old");
            string kept = Path.Combine(photos, "a.jpg"), newer = Path.Combine(downloads, "a.jpg"), older = Path.Combine(downloads + "-old", "a.jpg");
            foreach (string p in new[] { kept, newer, older }) File.WriteAllBytes(p, [1, 2, 3]);
            File.SetLastWriteTimeUtc(kept, now.AddDays(-10)); File.SetLastWriteTimeUtc(newer, now.AddDays(-1)); File.SetLastWriteTimeUtc(older, now.AddDays(-30));
            check(DuplicateRules.InFolder(newer, downloads) && !DuplicateRules.InFolder(older, downloads) && !DuplicateRules.InFolder(kept, downloads) && !DuplicateRules.InFolder(newer, ""), "Downloads rule matches only files inside Downloads, not a folder that merely starts with its name");
            check(DuplicateRules.NewerThanKept(newer, kept, DuplicateRules.ChangedUtc) && !DuplicateRules.NewerThanKept(older, kept, DuplicateRules.ChangedUtc), "Keep the oldest ticks only copies newer than the kept one");
            check(!DuplicateRules.NewerThanKept(Path.Combine(temp, "missing.jpg"), kept, DuplicateRules.ChangedUtc) && DuplicateRules.ChangedUtc(Path.Combine(temp, "missing.jpg")) is null, "unreadable times leave a copy unticked");
        }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
    }
}
