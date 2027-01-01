namespace RMPCS.Core;

// Actual mutation refusal, not a task failure. Already completed work is retained;
// no later operation may start in the same scheduled run.
public sealed class MaintenanceBoundaryRefusedException(string message) : Exception(message);

// Initial admission allows preparation, not an indefinite right to mutate.
public sealed class ScheduledMutationGuard(ScheduleLaunch options, Func<bool?> readPause,
    Func<DateTime> now, Func<TimeSpan> elapsed, Func<Task<WorkloadSample>> sample,
    Func<WorkloadStartConditions> readConditions, Func<bool?> readFullscreen,
    Func<bool?> readPlayback, Func<string?> repairBlocked, Func<IDisposable?> acquire)
{
    private bool started;
    private ScheduledWorkloadEvidence? evidence;
    private TimeSpan epoch;
    private string? refusal;

    // Read after awaiting the run. True means a guard granted admission, not that a change succeeded.
    public bool MutationAdmitted => started;

    private void Refuse(string? reason)
    {
        refusal ??= reason ?? "The scheduled mutation could not be verified.";
        throw new MaintenanceBoundaryRefusedException(refusal);
    }

    // Bounded; a fault, timeout or missing signal is unknown, never quiet.
    private bool? ObservePlayback(TimeSpan timeout)
    {
        try { return Task.Run(readPlayback).WaitAsync(timeout).GetAwaiter().GetResult(); }
        catch { return null; }
    }

    public IDisposable Enter(bool repair = false)
    {
        if (refusal is not null) throw new MaintenanceBoundaryRefusedException(refusal);
        // Original start window and wait deadline bound the actual first mutation.
        // Ongoing runs are not forcibly terminated when the start window closes,
        // but each later operation still needs current safety signals.
        var effective = started ? options with { WindowMinutes = 0, Day = null } : options;
        var timing = ScheduledAdmission.CheckTiming(effective, readPause, now);
        if (!timing.Allowed) Refuse(timing.Reason);
        TimeSpan Clock() => started ? elapsed() - epoch : elapsed();
        if (effective.DeferMinutes != 0)
        {
            TimeSpan age;
            try { age = evidence is null ? TimeSpan.MaxValue : Clock() - evidence.StartedAt; }
            catch { Refuse("Workload timing is unavailable."); throw; }
            if (age < TimeSpan.Zero) Refuse("Workload timing moved backwards.");
            if (age >= TimeSpan.FromSeconds(3))
            {
                if (started) epoch = elapsed();
                var observation = Task.Run(() => ScheduledWorkloadAdmission.CaptureAsync(effective, Clock, sample)).GetAwaiter().GetResult();
                if (!observation.Decision.Allowed) Refuse(observation.Decision.Reason);
                evidence = observation.Evidence;
                var observed = ScheduledWorkloadAdmission.CheckEvidence(effective, evidence, Clock);
                if (!observed.Allowed) Refuse(observed.Reason);
                // Recheck playback after the broad sample: listening to media
                // requires no input activity. Bounded observation outside lease.
                if (ObservePlayback(TimeSpan.FromSeconds(1)) != false) Refuse("Audio playback is active or unknown.");
            }
        }
        IDisposable? lease = acquire();
        if (lease is null) Refuse("Automatic-care admission is busy.");
        try
        {
            if (effective.DeferMinutes != 0)
            {
                bool? fullscreen;
                try { fullscreen = readFullscreen(); } catch { fullscreen = null; }
                if (fullscreen != false) Refuse("Full-screen or presentation state is active or unknown.");
            }
            // Repair servicing may have changed since preflight. Recheck it
            // before the first admitted operation, even when that operation is cleanup.
            bool checkServicing = repair || (!started && options.Repair);
            var final = ScheduledAdmission.CheckFinal(effective with { Repair = checkServicing }, readPause, now, repairBlocked,
                Clock, evidence, readConditions);
            if (!final.Allowed) Refuse(final.Reason);
            if (effective.DeferMinutes != 0)
            {
                // Keep the short care-admission lease bounded below the pause writer's
                // 250ms wait. Unknown, fault and slow COM enumeration fail closed.
                if (ObservePlayback(TimeSpan.FromMilliseconds(150)) != false) Refuse("Audio playback is active or unknown.");
                bool? fullscreen;
                try { fullscreen = readFullscreen(); } catch { fullscreen = null; }
                if (fullscreen != false) Refuse("Full-screen or presentation state is active or unknown.");
                // Recheck cheap input, power, timing and evidence after the audio read;
                // avoid repeating the potentially slow servicing probe under the lease.
                final = ScheduledAdmission.CheckFinal(effective with { Repair = false }, readPause, now, repairBlocked,
                    Clock, evidence, readConditions);
                if (!final.Allowed) Refuse(final.Reason);
            }
            // Dispose this same-thread lease after native disposition or Process.Start,
            // never after await or while a command runs.
            if (!started)
            {
                epoch = elapsed();
                started = true;
                evidence = null;
            }
            return lease!;
        }
        catch { lease!.Dispose(); throw; }
    }
}
