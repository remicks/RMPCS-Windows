using System.Net;
using RMPCS.Core;

internal static class AuditPicksChecks
{
    internal static async Task RunAsync(Action<bool, string> check)
    {
        var defaults = new AppPreferences();
        foreach (var malformed in new object[] { "null", "[]", "{", new string('a', 65_537), 42, new byte[] { 1, 2 } })
        {
            var corrupt = StoredPreferences.Read(malformed);
            check(corrupt.State == PreferencesState.Corrupt && corrupt.Preferences == defaults && corrupt.NeedsWrite(defaults),
                "explicit default Save must replace corrupt preferences (" + malformed.GetType().Name + " " + (malformed as string)?.Length + ")");
        }
        var missing = StoredPreferences.Read(null);
        check(missing.State == PreferencesState.Missing && missing.NeedsWrite(defaults), "first explicit default Save creates a missing record");
        var valid = StoredPreferences.Read(defaults.ToJson());
        check(valid.State == PreferencesState.Valid && !valid.NeedsWrite(defaults), "unchanged valid settings are not replaced");
        check(valid.NeedsWrite(defaults with { ConfirmExit = true }), "changed valid settings must be persisted");

        var preview = MaintenancePreview.Describe(MaintenancePlan.FullBatch, true, false, true);
        check(preview.Contains("Nothing has run") && preview.Contains("administrator") && preview.Contains("restore point") &&
            preview.Contains("skipped if component repair fails") && preview.Contains("VPN") && preview.Contains("Restart is skipped"),
            "maintenance preview describes system scope, blocking preconditions, and prerequisites without invoking operations");
        string basic = MaintenancePreview.Describe(new() { UserTemp = true }, false, true, false);
        check(!basic.Contains("restore point") && !basic.Contains("VPN") && basic.Contains("locked files") && basic.Contains("explicit confirmation"),
            "simple cleanup preview does not claim advanced work will run");

        using var handler = new BlockedResponse();
        using var client = new HttpClient(handler);
        using var stop = new CancellationTokenSource();
        var request = new UpdateChecker(client).CheckAsync("2.0.4", false, stop.Token);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        stop.Cancel();
        bool stopped = false;
        try { await request.WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (OperationCanceledException) { stopped = true; }
        check(stopped && handler.Requests == 1, "canceling a release check stops its real HTTP entry point without retrying or starting setup");

        using var metadataHandler = new BlockedResponse();
        using var metadataClient = new HttpClient(metadataHandler);
        using var metadataStop = new CancellationTokenSource();
        var metadata = new UpdateDownloader(metadataClient, "RMPCS/2.0.4").FetchBytesAsync(
            UpdatePackage.AssetUrl("v2.0.4", "SHA256SUMS.txt"), UpdatePackage.MaximumSumsBytes, metadataStop.Token);
        await metadataHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        metadataStop.Cancel();
        stopped = false;
        try { await metadata.WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (OperationCanceledException) { stopped = true; }
        check(stopped && metadataHandler.Requests == 1, "canceling signed metadata fetch stops the existing downloader before any artifact work");
    }

    private sealed class BlockedResponse : HttpMessageHandler
    {
        internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Requests { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
