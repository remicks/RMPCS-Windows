using RMPCS.Core;

// v1.0.12 quick wins: GitHub issue links for problem reports, cleanup estimates, update history and settings search.
internal static class Version1012Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Report on GitHub
        string report = ProblemReport.Format("1.0.12", "Unexpected error", "Maintenance", ["10:00:00 Opened Maintenance"],
            @"System.IO.IOException at C:\Users\Rusty\AppData\Local\x.txt on RUSTYPC by rusty" + "\n```fake fence```", DateTimeOffset.Now);
        check(ProblemIssue.IsReport(ProblemReport.FileName(DateTime.Now)) && !ProblemIssue.IsReport("RMPCS-20261213-101010.txt") && !ProblemIssue.IsReport("RMPCS-problem-x.log"), "only RMPCS problem report files can be reported");
        string redacted = ProblemIssue.Redact(report, @"C:\Users\Rusty", "Rusty", "RUSTYPC");
        check(!redacted.Contains("Rusty", StringComparison.OrdinalIgnoreCase) && redacted.Contains(@"%USERPROFILE%\AppData") && redacted.Contains("on <pc> by <user>"), "the user name, profile path and PC name are replaced");
        check(ProblemIssue.Redact("RMPCS 1.0 Rustyland", null, "Rusty", null).Contains("Rustyland") && ProblemIssue.Redact("a", "", " ", "x") == "a", "names are replaced only as whole words, and blank names change nothing");
        check(ProblemIssue.Title(report) == "Problem report: Unexpected error (RMPCS 1.0.12)" && ProblemIssue.Title("junk\nmore") == "Problem report from RMPCS", "the issue title names the problem and version");
        var url = ProblemIssue.NewIssueUrl;
        var draft = ProblemIssue.Draft(report, @"C:\Users\Rusty", "Rusty", "RUSTYPC");
        check(url.Scheme == "https" && url.Host == "github.com" && url.AbsolutePath == "/" + ProductInfo.Repository + "/issues/new" && url.Query == "" && url.Fragment == "", "the form uses a fixed blank issue URL, with no report data");
        check(draft.Body.Contains("```text\n") && !draft.Body.Contains("```fake") && !draft.Body.Contains("Rusty", StringComparison.OrdinalIgnoreCase), "the local draft goes in one code block, with private names removed");
        check(draft.Title == "Problem report: Unexpected error (RMPCS 1.0.12)", "the proposed title is available locally");
        var big = ProblemIssue.Draft(report + new string('x', 40000), null, null, null);
        check(big.Body.Contains(new string('x', 40000)) && big.Body.Contains("RECENT ACTIONS"), "local review preserves long reports without URL truncation");

        // Estimated cleanup space
        check(CleanupEstimate.Size(0) == "0 MB" && CleanupEstimate.Size(500) == "less than 1 MB" && CleanupEstimate.Size(5L << 20) == "5 MB" && CleanupEstimate.Size(3L << 30) == $"{3.0:N1} GB", "sizes read naturally");
        check(CleanupEstimate.Text(0, 0, 0, false).Contains("nothing to remove"), "an empty selection says there's nothing to remove");
        check(!CleanupEstimate.Text(0, 0, 1, false).Contains("nothing to remove") && CleanupEstimate.Text(0, 0, 0, false, true).Contains("Some entries were skipped"), "partial estimates don't confuse unreadable files with no eligible files");
        string estimate = CleanupEstimate.Text(2L << 30, 1, 1, true);
        check(estimate.Contains("about") && estimate.Contains("1 item.") && estimate.Contains("Recycle Bin") && estimate.Contains("1 task couldn't"), "the estimate says it's approximate and names the Recycle Bin and unmeasured tasks");

        // Updates started from RMPCS
        var start = DateTimeOffset.Now.AddMinutes(-10);
        var history = AppUpdateHistory.Add([], new("App A", "Vendor.A", "1.0", "2.0"), start);
        history = AppUpdateHistory.Add(history, new("App B", "Vendor.B", "3.0", "4.0"), start);
        history = AppUpdateHistory.Add(history, new("App C\nfake", "Vendor.C", "5.0", "6.0"), start);
        check(history.Count == 3 && history.All(e => e.Outcome == AppUpdateHistory.Waiting) && history[0].Name == "App Cfake", "each started update is recorded as waiting, newest first, without control characters");
        var now = DateTimeOffset.Now;
        var report1 = new WingetUpdate[] { new("App B", "vendor.b", "3.0", "4.0"), new("App C", "Vendor.C", "5.5", "6.0") };
        var done = AppUpdateHistory.Reconcile(history, report1, 0, now);
        check(done.Single(e => e.Id == "Vendor.A").Outcome.StartsWith("Updated:") && done.Single(e => e.Id == "Vendor.B").Outcome == "Not updated: still 3.0"
              && done.Single(e => e.Id == "Vendor.C").Outcome.StartsWith("Updated to 5.5") && done.All(e => e.Checked == now), "the next WinGet report decides each result");
        check(AppUpdateHistory.Reconcile(history, [], 2, now).Single(e => e.Id == "Vendor.A").Outcome == AppUpdateHistory.Waiting, "an app missing from a report with unreadable rows stays waiting");
        check(AppUpdateHistory.Reconcile(history, [], 0, start.AddMinutes(-1)).All(e => e.Outcome == AppUpdateHistory.Waiting), "reports taken before the update started change nothing");
        var later = AppUpdateHistory.Reconcile(done, [], 0, now.AddMinutes(5));
        check(later.Single(e => e.Id == "Vendor.B").Outcome.StartsWith("Updated:") && later.Single(e => e.Id == "Vendor.A").Checked == now, "a 'not updated' result can still turn into 'updated', but finished results stay");
        var round = AppUpdateHistory.Parse(AppUpdateHistory.Format(done));
        check(round.Count == 3 && round.Select(e => e.Outcome).SequenceEqual(done.OrderByDescending(e => e.Started).Select(e => e.Outcome)), "the history survives saving and reading");
        check(AppUpdateHistory.Parse("not json").Count == 0 && AppUpdateHistory.Parse(null).Count == 0 && AppUpdateHistory.Parse("[{\"Id\":\"x\"}]").Count == 0
              && AppUpdateHistory.Parse(new string(' ', AppUpdateHistory.MaximumBytes + 1)).Count == 0, "damaged, incomplete or oversized history is ignored");
        var many = Enumerable.Range(0, 60).Aggregate((IReadOnlyList<AppUpdateEntry>)[], (list, i) => AppUpdateHistory.Add(list, new($"App {i}", $"V.{i}", "1", "2"), now));
        check(many.Count == AppUpdateHistory.Kept && AppUpdateHistory.Add(history, new("New", "V.N", "1", "2"), start.AddDays(200)).Count == 1, "history keeps the latest 40 entries from the last 180 days");

        check(SettingsCatalog.Find("start in tray").FirstOrDefault()?.Name == "Start in tray" &&
            SettingsCatalog.Find("unmatched-synthetic-setting").Count == 0 && SettingsCatalog.Find(" ").Count == 0,
            "offline settings search prioritizes exact name words and does not guess on empty or unmatched input");
        string projected = StartupRegistrationPreview.Describe(false, true, false, false, true,
            AppStartupScope.CurrentUser, true, false, true, true);
        check(projected.Contains("Other Windows users lose") && projected.Contains("in the tray") && projected.Contains("administrator approval"),
            "startup preview discloses scope reduction, next sign-in and elevation");
        string blocked = StartupRegistrationPreview.Describe(false, false, false, false, true,
            AppStartupScope.AllUsers, null, false, true, false);
        check(blocked.Contains("not available") && !blocked.Contains("next sign-in, RMPCS requests"),
            "startup preview never promises a protected all-user registration from a portable copy");
        string legacy = StartupRegistrationPreview.Describe(false, false, true, true, true,
            AppStartupScope.CurrentUser, null, true, false, false);
        check(legacy.Contains("legacy sign-in task") && legacy.Contains("stays as-is") && legacy.Contains("in the tray"),
            "startup preview preserves legacy sign-in tray behavior without changing registration");
        string repair = StartupRegistrationPreview.Describe(true, true, true, true, true,
            AppStartupScope.AllUsers, null, true, false, true, reviewingRepair: true);
        check(repair.Contains("Current registration: this Windows user, all Windows users, legacy sign-in task") &&
            repair.Contains("After repair: all Windows users") && repair.Contains("Redundant RMPCS startup entries will be removed"),
            "registration repair previews current duplicates and the single retained scope, without touching Windows");
        // Settings in Help search
        var tray = HelpCatalog.Search("minimize tray");
        check(tray.Count > 1 && tray[0].Section == "WindowSection" && tray[0].Title.StartsWith(SettingsCatalog.TitlePrefix), "a setting whose name matches is listed first");
        check(HelpCatalog.Search("").All(a => a.Section is null) && HelpCatalog.Search("").Count == HelpCatalog.Articles.Count, "with no search, Help lists only its articles");
        check(HelpCatalog.Search("preview releases").Any(a => a.Section == "UpdatesSection") && HelpCatalog.Search("backup").Any(a => a.Section == "BackupSection"), "settings are found by name");
        check(SettingsCatalog.All.Select(s => s.Name).Distinct().Count() == SettingsCatalog.All.Count && SettingsCatalog.Articles.All(a => a.Body.StartsWith("Where: Settings > ")), "each setting is listed once and says where it is");
    }
}
