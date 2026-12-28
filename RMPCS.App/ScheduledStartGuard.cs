using System.Diagnostics;
using RMPCS.Core;
namespace RMPCS.App;
internal static class ScheduledStartGuard
{
    public static async Task<ScheduledAdmissionDecision> MayStartAsync(ScheduleLaunch options, Action<string> log)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var timing = ScheduledAdmission.CheckTiming(options, SettingsStore.CarePaused, () => DateTime.Now);
            if (!timing.Allowed) return timing;
            if (options.DeferMinutes == 0) return ScheduledAdmissionDecision.Ready;
            WorkloadSample sample;
            try { sample = await WorkloadProbe.SampleAsync().WaitAsync(TimeSpan.FromSeconds(10)); }
            catch (TimeoutException)
            {
                timing = ScheduledAdmission.CheckTiming(options, SettingsStore.CarePaused, () => DateTime.Now);
                return !timing.Allowed ? timing : ScheduledAdmissionDecision.Defer("Skipped: workload preflight did not finish within 10 seconds. No maintenance started.");
            }
            catch { sample = new(null,null,null,null,null); }
            timing = ScheduledAdmission.CheckTiming(options, SettingsStore.CarePaused, () => DateTime.Now);
            if (!timing.Allowed) return timing;
            string? reason = WorkloadRules.DeferReason(sample, options.RequireIdle, options.RequireAc);
            if (clock.Elapsed >= TimeSpan.FromMinutes(options.DeferMinutes)) return ScheduledAdmissionDecision.Defer("Skipped: workload deferral time expired during preflight. No maintenance started.");
            if (reason is null) { log("Workload preflight allowed this start. Signals are best effort, not a guarantee that all games/calls/downloads are detected."); return ScheduledAdmissionDecision.Ready; }
            log("Deferring start; recheck in at most 60 seconds: " + reason);
            var remaining = TimeSpan.FromMinutes(options.DeferMinutes) - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) return ScheduledAdmissionDecision.Defer("Skipped: workload deferral time expired. No maintenance started.");
            await Task.Delay(remaining < TimeSpan.FromSeconds(60) ? remaining : TimeSpan.FromSeconds(60));
        }
    }
}
