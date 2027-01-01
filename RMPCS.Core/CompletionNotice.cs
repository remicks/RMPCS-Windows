namespace RMPCS.Core;

public enum CompletionNotice { Finished = 1, NeedsReview = 2, Stopped = 3, RestartPending = 4, Skipped = 5, Deferred = 6 }
public static class CompletionNotices
{
    public static CompletionNotice From(MaintenanceResult result) => result.RestartScheduled ? CompletionNotice.RestartPending : result.Failed > 0 || result.SkippedEntries > 0 ? CompletionNotice.NeedsReview : result.Stopped ? CompletionNotice.Stopped : CompletionNotice.Finished;
    public static string Text(CompletionNotice notice) => notice switch
    {
        CompletionNotice.Finished => "Maintenance tasks finished. Open RMPCS History and review the run summary and repair output.",
        CompletionNotice.NeedsReview => "Maintenance needs review: the run was incomplete, a task failed, entries were skipped, or logging was unavailable. Open RMPCS History/Activity.",
        CompletionNotice.Stopped => "Maintenance queue stopped before all planned operations finished. Open RMPCS History to review what finished.",
        CompletionNotice.RestartPending => "A restart countdown is active. Save your work, or open RMPCS to cancel the restart.",
        CompletionNotice.Skipped => "Scheduled maintenance was skipped because another maintenance session was active.",
        CompletionNotice.Deferred => "Scheduled maintenance was deferred by a safety check. Open History for the reason.",
        _ => ""
    };
}


// Scheduled runs pass no user stop callback, so Stopped here means a safety refusal.
public sealed record ScheduledCompletion(string Line, int ExitCode, CompletionNotice Notice)
{
    public static ScheduledCompletion From(MaintenanceResult result, bool mutationAdmitted)
    {
        string counts = $"{result.Failed} failed tasks; {result.SkippedEntries} file entries skipped.";
        int failedExit = result.Failed == 0 ? 0 : 1;
        if (!result.Stopped)
            return new($"Completed: {counts} Review repair command output.", failedExit, CompletionNotices.From(result));

        // Admission is evidence that an operation may have changed something, not
        // proof of a successful change. Do not call a conflicting or incomplete
        // result a clean deferral, nor claim that no changes took place.
        bool cleanDeferral = !mutationAdmitted && result.Failed == 0 && result.SkippedEntries == 0 &&
            !result.RestartScheduled && result.RepairNotes.Count == 0 &&
            result.Cleanup.All(item => item.Complete && item.Deleted == 0 && item.Bytes == 0 && item.Skipped == 0);
        if (cleanDeferral)
            return new($"Deferred: a safety check stopped this run before any guarded maintenance operation was admitted. {counts} Review the activity log.",
                0, CompletionNotice.Deferred);
        var notice = result.RestartScheduled ? CompletionNotice.RestartPending :
            !mutationAdmitted ? CompletionNotice.NeedsReview : CompletionNotices.From(result);
        return new($"Stopped: a safety check ended this run early. Changes may already have been made. {counts} Review the activity log.",
            1, notice);
    }
}
