using RMPCS.Core;
namespace RMPCS.App;

// Everything the scheduled-care sequence reads, acquires or reports. Named and
// required: several readers share a type, so a positional swap would compile.
internal sealed class ScheduledCareEnvironment
{
    public required Func<bool?> ReadPause { get; init; }
    public required Func<DateTime> Now { get; init; }
    public required Func<TimeSpan> Elapsed { get; init; }
    public required Func<TimeSpan, Task> Delay { get; init; }
    public required Func<Task<WorkloadSample>> Sample { get; init; }
    public required Func<WorkloadStartConditions> ReadStartConditions { get; init; }
    public required Func<bool?> ReadFullscreen { get; init; }
    public required Func<bool?> ReadPlayback { get; init; }
    public required Func<string?> RepairBlocked { get; init; }
    public required Func<IDisposable?> AcquireMaintenance { get; init; }
    public required Func<IDisposable?> AcquireAdmission { get; init; }
    public required Func<ScheduledMutationGuard, IMaintenanceOperations> CreateOperations { get; init; }
    public required Action<string> Log { get; init; }
    public required Action<ScheduledAdmissionDecision> Defer { get; init; }
    public required Action Busy { get; init; }
    public required Func<Task> Prepare { get; init; }
    // True means at least one guarded operation was admitted; not proof of a change.
    public required Func<MaintenanceResult, TimeSpan, bool, Task> Complete { get; init; }
}

internal static class ScheduledCareRun
{
    // Exceptions propagate to the caller after the leases are released. Do not add
    // ConfigureAwait(false): the maintenance mutex must be released on the thread that acquired it.
    internal static async Task RunAsync(ScheduleLaunch launch, ScheduledCareEnvironment env)
    {
        var preflight = await MayStartAsync(launch, env);
        if (!preflight.Allowed) { env.Defer(preflight); return; }
        using var lease = env.AcquireMaintenance();
        if (lease is null) { env.Busy(); return; }
        var plan = launch.Repair ? MaintenancePlan.Care : MaintenancePlan.Light;
        var timing = ScheduledAdmission.CheckTiming(launch, env.ReadPause, env.Now);
        if (!timing.Allowed) { env.Defer(timing); return; }
        if (launch.Repair && env.RepairBlocked() is string earlyBlock)
        { env.Defer(ScheduledAdmissionDecision.Defer("Skipped: " + earlyBlock + " No maintenance started.")); return; }
        await env.Prepare();
        env.Log("Selected maintenance plan (not started):\n" + plan.Describe());
        // Do not reuse the initial quiet sample: the condition
        // snapshot may have taken twenty seconds. Repeat the same
        // bounded probe with the original monotonic wait budget.
        var fresh = await ScheduledWorkloadAdmission.CaptureAsync(launch, env.Elapsed, env.Sample);
        timing = ScheduledAdmission.CheckTiming(launch, env.ReadPause, env.Now);
        if (!timing.Allowed) { env.Defer(timing); return; }
        if (!fresh.Decision.Allowed) { env.Defer(fresh.Decision); return; }
        var ready = ScheduledWorkloadAdmission.CheckEvidence(launch, fresh.Evidence, env.Elapsed);
        if (!ready.Allowed) { env.Defer(ready); return; }
        // Recheck pause, window, servicing, selected idle/AC and
        // recent workload evidence under the same short admission lease
        // used by the pause writer. No await under this lease.
        using (var admission = env.AcquireAdmission())
        {
            if (admission is null)
            {
                env.Defer(ScheduledAdmissionDecision.Defer("Skipped: automatic-care admission is busy. No maintenance started."));
                return;
            }
            var final = ScheduledAdmission.CheckFinal(launch, env.ReadPause, env.Now,
                env.RepairBlocked, env.Elapsed, fresh.Evidence, env.ReadStartConditions);
            if (!final.Allowed) { env.Defer(final); return; }
        }
        // Preflight is not permission to mutate. Release its lease on this
        // thread before any worker starts; each selected operation still checks
        // fresh signals under its own admission lease. The long maintenance
        // lease remains held until completion reporting finishes.
        var mutationGuard = new ScheduledMutationGuard(launch, readPause: env.ReadPause, now: env.Now,
            elapsed: env.Elapsed, sample: env.Sample, readConditions: env.ReadStartConditions,
            readFullscreen: env.ReadFullscreen, readPlayback: env.ReadPlayback,
            repairBlocked: env.RepairBlocked, acquire: env.AcquireAdmission);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = await MaintenanceRunner.RunAsync(plan, env.CreateOperations(mutationGuard), env.Log);
        clock.Stop();
        await env.Complete(result, clock.Elapsed, mutationGuard.MutationAdmitted);
    }

    private static async Task<ScheduledAdmissionDecision> MayStartAsync(ScheduleLaunch options, ScheduledCareEnvironment env)
    {
        while (true)
        {
            var timing = ScheduledAdmission.CheckTiming(options, env.ReadPause, env.Now);
            if (!timing.Allowed) return timing;
            if (options.DeferMinutes == 0) return ScheduledAdmissionDecision.Ready;
            var observation = await ScheduledWorkloadAdmission.CaptureAsync(options, env.Elapsed, env.Sample);
            timing = ScheduledAdmission.CheckTiming(options, env.ReadPause, env.Now);
            if (!timing.Allowed) return timing;
            if (!observation.Decision.Allowed) return observation.Decision;
            string? reason = WorkloadRules.DeferReason(observation.Evidence!.Sample, options.RequireIdle, options.RequireAc);
            var remaining = TimeSpan.FromMinutes(options.DeferMinutes) - env.Elapsed();
            if (remaining <= TimeSpan.Zero) return ScheduledAdmissionDecision.Defer("Skipped: workload deferral time expired during preflight. No maintenance started.");
            if (reason is null) { env.Log("Workload preflight allowed preparation only; conditions will be rechecked before maintenance starts. Signals are best effort."); return ScheduledAdmissionDecision.Ready; }
            env.Log("Deferring start; recheck in at most 60 seconds: " + reason);
            await env.Delay(remaining < TimeSpan.FromSeconds(60) ? remaining : TimeSpan.FromSeconds(60));
        }
    }
}
