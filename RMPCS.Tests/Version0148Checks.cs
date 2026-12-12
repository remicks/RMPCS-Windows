using System.Net;
using System.Security.Cryptography;
using System.Text;
using RMPCS.Core;

// v0.14.8: problem reports, verified update download, drive health, startup inventory, run comparison.
internal static class Version0148Checks
{
    private sealed class FakeServer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { Requests.Add(request.RequestUri!); return Task.FromResult(answer(request)); }
    }
    internal static void Run(Action<bool, string> check)
    {
        // Problem reports
        var crumbs = new Breadcrumbs();
        for (int i = 0; i < 40; i++) crumbs.Add("step " + i + "\r\nwith\tcontrol");
        var recent = crumbs.Snapshot();
        check(recent.Length == 15 && recent[^1].Contains("step 39") && !recent.Any(r => r.Contains('\n') || r.Contains('\t')), "problem-report breadcrumbs keep the newest 15 single-line actions");
        string report = ProblemReport.Format("0.15.0", "Unexpected error", "Settings", recent, "System.InvalidOperationException: boom", DateTimeOffset.Now);
        check(report.Contains("RMPCS 0.15.0") && report.Contains("Unexpected error") && report.Contains("Page: Settings") && report.Contains("step 39") && report.Contains("boom") && report.Contains("not sent anywhere"), "problem reports record version, kind, page, recent actions and details");
        string name = ProblemReport.FileName(new DateTime(2026, 11, 29, 21, 5, 9));
        check(name.StartsWith("RMPCS-problem-20261129-210509-", StringComparison.Ordinal) && name.EndsWith(".txt", StringComparison.Ordinal) && name.Length == "RMPCS-problem-20261129-210509-".Length + 8 + 4, "problem report names match the History log pattern");
        check(ProblemReport.Format("0.15.0", "x", null, [], new string('d', 30000), DateTimeOffset.Now).Contains("[truncated]"), "oversized problem details are truncated");

        // Update package rules
        check(UpdatePackage.SetupName("v0.15.0") == "RMPCS-Setup-0.15.0-x64.exe", "setup name follows the release tag");
        bool badTag = false; try { UpdatePackage.SetupName("0.15.0"); } catch (ArgumentException) { badTag = true; } check(badTag, "release tags without the v prefix are refused");
        check(UpdatePackage.AllowedHost(new("https://github.com/x")) && UpdatePackage.AllowedHost(new("https://release-assets.githubusercontent.com/a")) && UpdatePackage.AllowedHost(new("https://objects.githubusercontent.com/a")), "GitHub and its release-asset hosts are allowed");
        check(!UpdatePackage.AllowedHost(new("http://github.com/x")) && !UpdatePackage.AllowedHost(new("https://github.com.evil.example/x")) && !UpdatePackage.AllowedHost(new("https://evilgithubusercontent.com/x")) && !UpdatePackage.AllowedHost(new("https://gist.githubusercontent.com/x")) && !UpdatePackage.AllowedHost(new("https://raw.githubusercontent.com/x")) &&
              !UpdatePackage.AllowedHost(new("https://github.com:8443/x")) && !UpdatePackage.AllowedHost(new("https://user@github.com/x")), "plain HTTP, look-alike hosts, other ports and credentials are refused");
        string hashA = new('a', 64), hashB = new('B', 64);
        var sums = UpdatePackage.ParseSums($"{hashA}  RMPCS-Setup-0.15.0-x64.exe\r\n{hashB} *RUNTIMES.md\r\n\r\n");
        check(sums.Count == 2 && sums["RMPCS-Setup-0.15.0-x64.exe"] == hashA && sums["RUNTIMES.md"] == hashB.ToLowerInvariant(), "release checksum lists parse (CRLF, text and binary markers)");
        foreach (string bad in new[] { "abc  file.exe", hashA + "  ..\\evil.exe", hashA + "  C:evil.exe", hashA + "  sub/evil.exe", new string('z', 64) + "  file.exe", hashA + "  a.exe\n" + hashA + "  A.exe" })
        { bool refused = false; try { UpdatePackage.ParseSums(bad); } catch (InvalidDataException) { refused = true; } check(refused, "malformed, path-like or repeated checksum entries are refused"); }

        // Release feed assets: only exact release-download URLs for the tag are kept.
        string json = "[{\"draft\":false,\"prerelease\":true,\"tag_name\":\"v0.15.0\",\"html_url\":\"" + ProductInfo.Releases + "/tag/v0.15.0\",\"body\":\"notes\",\"assets\":[" +
            "{\"name\":\"RMPCS-Setup-0.15.0-x64.exe\",\"size\":1000,\"browser_download_url\":\"" + UpdatePackage.AssetUrl("v0.15.0", "RMPCS-Setup-0.15.0-x64.exe") + "\"}," +
            "{\"name\":\"SHA256SUMS.txt\",\"size\":200,\"browser_download_url\":\"https://evil.example/SHA256SUMS.txt\"}," +
            "{\"name\":\"RUNTIMES.md\",\"size\":0,\"browser_download_url\":\"" + UpdatePackage.AssetUrl("v0.15.0", "RUNTIMES.md") + "\"}]}]";
        var offer = UpdateChecker.Select(Encoding.UTF8.GetBytes(json), true)!;
        check(offer.Assets!.Count == 1 && offer.Assets[0].Name == "RMPCS-Setup-0.15.0-x64.exe", "release assets with foreign URLs or no size are ignored");
        bool noSums = false; try { UpdatePackage.Select(offer); } catch (InvalidDataException) { noSums = true; } check(noSums, "a release without its own checksum list cannot be downloaded");

        // Downloader against a fake server
        byte[] payload = Encoding.UTF8.GetBytes(new string('x', 5000)); string payloadHash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        string assetUrl = UpdatePackage.AssetUrl("v0.15.0", "RMPCS-Setup-0.15.0-x64.exe");
        HttpResponseMessage Redirect(string to) { var r = new HttpResponseMessage(HttpStatusCode.Found); r.Headers.Location = new Uri(to); return r; }
        var good = new FakeServer(r => r.RequestUri!.Host == "github.com" ? Redirect("https://release-assets.githubusercontent.com/x") : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
        using (var client = new HttpClient(good))
        {
            using var sink = new MemoryStream();
            string hash = new UpdateDownloader(client, "RMPCS/test").DownloadAsync(assetUrl, sink, payload.Length, null, default).GetAwaiter().GetResult();
            check(hash == payloadHash && sink.Length == payload.Length && good.Requests.Count == 2, "downloads follow GitHub's asset redirect and return the SHA-256 of the exact bytes");
        }
        bool Refused(FakeServer server, string url, long size)
        {
            using var client = new HttpClient(server); using var sink = new MemoryStream();
            try { new UpdateDownloader(client, "RMPCS/test").DownloadAsync(url, sink, size, null, default).GetAwaiter().GetResult(); return false; }
            catch (InvalidDataException) { return true; }
        }
        check(Refused(new FakeServer(_ => Redirect("https://evil.example/setup.exe")), assetUrl, payload.Length), "redirects outside GitHub are refused");
        check(Refused(new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) }), assetUrl, payload.Length - 1), "downloads larger than the published size are refused");
        check(Refused(new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) }), assetUrl, payload.Length + 1), "incomplete downloads are refused");
        check(Refused(new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.OK)), "https://github.com/other/repo/releases/download/v1/x.exe", 10), "downloads outside this project's releases are refused");
        check(Refused(new FakeServer(_ => Redirect(assetUrl)), assetUrl, payload.Length), "redirect loops are refused");

        // Drive health
        DriveHealthInfo Disk(int health = 0, int[]? op = null, string media = "SSD") => new("0", "Test drive", media, "NVMe", 1_000_000_000, health, op ?? [2]);
        check(DriveHealth.Verdict(Disk()) == "Healthy" && DriveHealth.Verdict(Disk(health: 5)) == "Unknown", "drives Windows reports healthy read as Healthy; unknown stays Unknown");
        check(DriveHealth.Verdict(Disk(health: 2)) == "Needs attention" && DriveHealth.Verdict(Disk(op: [2, 5])) == "Needs attention" && DriveHealth.Verdict(Disk() with { ReadErrorsUncorrected = 1 }) == "Needs attention", "Windows failures and uncorrected errors need attention");
        check(DriveHealth.Verdict(Disk() with { WearPercent = 85 }) == "Watch" && DriveHealth.Verdict(Disk() with { TemperatureC = 72 }) == "Watch" && DriveHealth.Verdict(Disk(media: "HDD") with { TemperatureC = 56 }) == "Watch" && DriveHealth.Verdict(Disk() with { TemperatureC = 60 }) == "Healthy", "high wear or heat (by media type) reads as Watch");
        string health = DriveHealth.Describe([Disk(), Disk() with { DeviceId = "1", Name = "Second", WearPercent = 3, TemperatureC = 40, PowerOnHours = 1200 }], true);
        check(health.Contains("Test drive — Healthy") && health.Contains("counters: not reported") && health.Contains("Wear used: 3%") && health.Contains("1,200 hours"), "drive health text shows reported counters and collapses missing ones");
        check(DriveHealth.Describe([], false).Contains("no physical drives"), "an empty drive list is reported, not hidden");

        // Startup inventory
        check(StartupInventory.ApprovalState(null) == "On" && StartupInventory.ApprovalState([2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]) == "On" && StartupInventory.ApprovalState([6]) == "On", "missing or even StartupApproved values mean on");
        check(StartupInventory.ApprovalState([3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]) == "Turned off in Windows" && StartupInventory.ApprovalState([7]) == "Turned off in Windows" && StartupInventory.ApprovalState([]) == "Unknown", "odd StartupApproved values mean turned off in Windows");
        check(StartupInventory.IsStartupTrigger(8) && StartupInventory.IsStartupTrigger(9) && !StartupInventory.IsStartupTrigger(1) && StartupInventory.IsWindowsTask(@"\Microsoft\Windows\X") && !StartupInventory.IsWindowsTask(@"\ASUS\X"), "only boot and sign-in triggers count; Microsoft tasks are identified");
        check(StartupInventory.Clean("a\r\nb" + new string('c', 500)).Length <= 401 && !StartupInventory.Clean("a\r\nb").Contains('\n'), "startup text is single-line and bounded");

        // Before and after
        var before = new RunConditions(3412, 1_258_291_200, false, [("Disk A", "Healthy")]);
        var after = new RunConditions(210, 41_943_040, true, [("Disk A", "Watch")]);
        string comparison = RunComparison.Format(before, after);
        check(comparison.Contains("3,412 files (1,200.0 MiB) → at least 210 files (40.0 MiB)") && comparison.Contains("Disk A: Healthy → Watch (changed: review Drive care)"), "run comparison shows temp-file and drive-health changes");
        check(RunComparison.Format(new(null, null, false, []), new(null, null, false, [])).Contains("not available"), "missing observations read as not available, not zero");
    }
}
