namespace RMPCS.Core;

// Pure final admission policy. The UI's persistent pause writer and the
// scheduler take the same short named lease while reading/writing pause and
// dispatching the admitted run. After admission, pause affects future runs,
// not the current operation already in progress.
public sealed record ScheduledAdmissionDecision(bool Allowed, bool Quiet, string? Reason)
{
    public static ScheduledAdmissionDecision Ready { get; } = new(true, false, null);
    public static ScheduledAdmissionDecision Defer(string reason) => new(false, false, reason);
}

public static class ScheduledAdmission
{
    public static ScheduledAdmissionDecision CheckTiming(ScheduleLaunch options, Func<bool?> readPause, Func<DateTime> now)
    {
        bool? paused;
        try { paused = readPause(); }
        catch (Exception) { paused = null; }
        if (paused != false) return new(false, true, paused is null ? CarePause.UnreadableMessage : CarePause.SkippedMessage);
        try
        {
            if (!options.InWindow(now()))
                return ScheduledAdmissionDecision.Defer("Skipped: outside the authorized maintenance start window. No maintenance started.");
        }
        catch (Exception)
        {
            return ScheduledAdmissionDecision.Defer("Skipped: maintenance start window could not be verified. No maintenance started.");
        }
        return ScheduledAdmissionDecision.Ready;
    }

    // Called synchronously while the caller owns both the maintenance and
    // care-admission leases. Check again after the servicing probe, which can
    // take time. Never await while holding the short admission lease.
    public static ScheduledAdmissionDecision Check(ScheduleLaunch options, Func<bool?> readPause, Func<DateTime> now, Func<string?> repairBlocked)
    {
        var timing = CheckTiming(options, readPause, now);
        if (!timing.Allowed) return timing;
        if (options.Repair)
        {
            string? blocked;
            try { blocked = repairBlocked(); }
            catch (Exception) { blocked = ServicingAdmission.Unavailable; }
            timing = CheckTiming(options, readPause, now);
            if (!timing.Allowed) return timing;
            if (blocked is not null)
                return ScheduledAdmissionDecision.Defer("Skipped: " + blocked + " No maintenance started.");
            return timing;
        }
        return CheckTiming(options, readPause, now);
    }

    // The caller has already taken a new, bounded workload sample AFTER the
    // potentially slow run-conditions snapshot. Under the short admission
    // lease, verify timing/servicing, cheap input/power conditions and the
    // age of the evidence immediately before dispatch. No waiting for work
    // to become idle and no asynchronous workload probe under this lease.
    public static ScheduledAdmissionDecision CheckFinal(ScheduleLaunch options, Func<bool?> readPause,
        Func<DateTime> now, Func<string?> repairBlocked, Func<TimeSpan> elapsed,
        ScheduledWorkloadEvidence? evidence, Func<WorkloadStartConditions> readStartConditions)
    {
        var admission = Check(options, readPause, now, repairBlocked);
        if (!admission.Allowed) return admission;
        if (options.RequireIdle || options.RequireAc)
        {
            TimeSpan start;
            try { start = elapsed(); }
            catch (Exception) { return ScheduledWorkloadAdmission.ClockUnavailable; }
            WorkloadStartConditions conditions;
            try { conditions = readStartConditions(); }
            catch (Exception) { conditions = default; }
            admission = CheckTiming(options, readPause, now);
            if (!admission.Allowed) return admission;
            if (WorkloadRules.StartConditionsReason(conditions, options.RequireIdle, options.RequireAc) is string reason)
                return ScheduledWorkloadAdmission.Changed(reason);
            admission = ScheduledWorkloadAdmission.CheckAge(start, elapsed);
            if (!admission.Allowed) return admission;
        }
        return ScheduledWorkloadAdmission.CheckEvidence(options, evidence, elapsed);
    }

}

// A separate short-lived lock, never the long maintenance lease: the tray
// may pause future care during the current run. The actual call sites use only
// the fixed name; tests use unique fixture names and never touch live state.
public sealed class CareAdmissionLease : IDisposable
{
    public const string Name = @"Global\DegeneratesInc.RMPCS.CareAdmission";
    private Mutex? mutex;
    private CareAdmissionLease(Mutex mutex) { this.mutex = mutex; }
    public static CareAdmissionLease? TryAcquire(string name, int waitMilliseconds = 0)
    {
        if (waitMilliseconds is < 0 or > 250) throw new ArgumentOutOfRangeException(nameof(waitMilliseconds));
        Mutex mutex;
        try { mutex = new Mutex(false, name); }
        catch (UnauthorizedAccessException) { return null; }
        bool owned = false;
        try
        {
            try { owned = mutex.WaitOne(waitMilliseconds); }
            catch (AbandonedMutexException) { owned = true; }
            return owned ? new(mutex) : null;
        }
        finally { if (!owned) mutex.Dispose(); }
    }
    // Dispose synchronously on the thread that acquired the mutex.
    public void Dispose()
    {
        var held = Interlocked.Exchange(ref mutex, null);
        if (held is null) return;
        try { held.ReleaseMutex(); } finally { held.Dispose(); }
    }
}
