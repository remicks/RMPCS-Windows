using RMPCS.Core;
namespace RMPCS.App;
internal static class ScheduledStartGuard
{
    // Run the entire read-only workload probe outside the UI thread and the
    // admission lease. The core timeout also bounds its synchronous prefix.
    internal static Task<ScheduledWorkloadProbeResult> CaptureAsync(ScheduleLaunch options, Func<TimeSpan> elapsed)
        => ScheduledWorkloadAdmission.CaptureAsync(options, elapsed, () => Task.Run(WorkloadProbe.SampleAsync));

    public static async Task<ScheduledAdmissionDecision> MayStartAsync(ScheduleLaunch options, Action<string> log, Func<TimeSpan> elapsed)
    {
        while (true)
        {
            var timing = ScheduledAdmission.CheckTiming(options, SettingsStore.CarePaused, () => DateTime.Now);
            if (!timing.Allowed) return timing;
            if (options.DeferMinutes == 0) return ScheduledAdmissionDecision.Ready;
            var observation = await CaptureAsync(options, elapsed);
            timing = ScheduledAdmission.CheckTiming(options, SettingsStore.CarePaused, () => DateTime.Now);
            if (!timing.Allowed) return timing;
            if (!observation.Decision.Allowed) return observation.Decision;
            string? reason = WorkloadRules.DeferReason(observation.Evidence!.Sample, options.RequireIdle, options.RequireAc);
            var remaining = TimeSpan.FromMinutes(options.DeferMinutes) - elapsed();
            if (remaining <= TimeSpan.Zero) return ScheduledAdmissionDecision.Defer("Skipped: workload deferral time expired during preflight. No maintenance started.");
            if (reason is null) { log("Workload preflight allowed preparation only; conditions will be rechecked before maintenance starts. Signals are best effort."); return ScheduledAdmissionDecision.Ready; }
            log("Deferring start; recheck in at most 60 seconds: " + reason);
            await Task.Delay(remaining < TimeSpan.FromSeconds(60) ? remaining : TimeSpan.FromSeconds(60));
        }
    }
}
