namespace RMPCS.Core;

// The elapsed clock belongs to the complete scheduled admission attempt, not
// an individual probe. Start timestamps include the sampling interval and
// any time spent obtaining slow signals, so a late continuation is not fresh.
public sealed record ScheduledWorkloadEvidence(TimeSpan StartedAt, WorkloadSample Sample);
public sealed record ScheduledWorkloadProbeResult(ScheduledAdmissionDecision Decision, ScheduledWorkloadEvidence? Evidence);

public static class ScheduledWorkloadAdmission
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaximumEvidenceAge = TimeSpan.FromSeconds(5);
    internal static ScheduledAdmissionDecision ClockUnavailable =>
        ScheduledAdmissionDecision.Defer("Skipped: workload timing could not be verified. No maintenance started.");
    private static ScheduledAdmissionDecision DeadlineExpired =>
        ScheduledAdmissionDecision.Defer("Skipped: workload deferral time expired. No maintenance started.");
    private static ScheduledAdmissionDecision TimedOut =>
        ScheduledAdmissionDecision.Defer("Skipped: workload preflight did not finish within its time limit. No maintenance started.");
    internal static ScheduledAdmissionDecision Changed(string reason) =>
        ScheduledAdmissionDecision.Defer("Skipped: workload or start conditions no longer allow maintenance. " + reason + " No maintenance started.");

    public static async Task<ScheduledWorkloadProbeResult> CaptureAsync(ScheduleLaunch options, Func<TimeSpan> elapsed,
        Func<Task<WorkloadSample>> probe)
    {
        static ScheduledWorkloadProbeResult Refused(ScheduledAdmissionDecision decision) => new(decision, null);
        // Workload deferral off means no broad workload probe and no deadline.
        // Explicit idle/power rules are handled separately at final admission.
        if (options.DeferMinutes == 0) return new(ScheduledAdmissionDecision.Ready, null);
        TimeSpan started;
        try { started = elapsed(); }
        catch (Exception) { return Refused(ClockUnavailable); }
        if (started < TimeSpan.Zero) return Refused(ClockUnavailable);
        var deadline = TimeSpan.FromMinutes(options.DeferMinutes);
        if (started >= deadline) return Refused(DeadlineExpired);
        var timeout = deadline - started < ProbeTimeout ? deadline - started : ProbeTimeout;
        WorkloadSample sample;
        try { sample = await probe().WaitAsync(timeout); }
        catch (TimeoutException) { return Refused(TimedOut); }
        catch (Exception) { sample = new(null, null, null, null, null); }

        TimeSpan finished;
        try { finished = elapsed(); }
        catch (Exception) { return Refused(ClockUnavailable); }
        if (finished < started) return Refused(ClockUnavailable);
        if (finished >= deadline) return Refused(DeadlineExpired);
        if (finished - started >= ProbeTimeout) return Refused(TimedOut);
        return new(ScheduledAdmissionDecision.Ready, new(started, sample ?? new(null, null, null, null, null)));
    }

    // The bounded observation must still be quiet, within the SAME monotonic
    // budget and recent at actual dispatch, after all other admission work.
    public static ScheduledAdmissionDecision CheckEvidence(ScheduleLaunch options,
        ScheduledWorkloadEvidence? evidence, Func<TimeSpan> elapsed)
    {
        if (options.DeferMinutes == 0) return ScheduledAdmissionDecision.Ready;
        if (evidence is null) return Changed("A fresh workload observation is unavailable.");
        var age = CheckAge(evidence.StartedAt, elapsed, TimeSpan.FromMinutes(options.DeferMinutes));
        if (!age.Allowed) return age;
        return WorkloadRules.DeferReason(evidence.Sample, options.RequireIdle, options.RequireAc) is string reason
            ? Changed(reason) : ScheduledAdmissionDecision.Ready;
    }

    internal static ScheduledAdmissionDecision CheckAge(TimeSpan started, Func<TimeSpan> elapsed, TimeSpan? deadline = null)
    {
        TimeSpan current;
        try { current = elapsed(); }
        catch (Exception) { return ClockUnavailable; }
        if (started < TimeSpan.Zero || current < started) return ClockUnavailable;
        if (deadline is TimeSpan limit && current >= limit) return DeadlineExpired;
        if (current - started >= MaximumEvidenceAge)
            return Changed("The start-condition observation is stale.");
        return ScheduledAdmissionDecision.Ready;
    }
}
