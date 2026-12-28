namespace RMPCS.Core;

// Null is an unavailable observation, never a negative answer. Each registry
// signal must be read independently; a positive or missing result elsewhere
// cannot short circuit another required signal.
public sealed record ServicingSignals(bool? CbsRebootPending, bool? CbsRebootInProgress, bool? WindowsUpdateRebootRequired, bool? CbsPackagesPending)
{
    public RestartStatus Status(bool? fileRenames, TimeSpan uptime) => new(
        CbsRebootPending == true || CbsRebootInProgress == true,
        WindowsUpdateRebootRequired == true, fileRenames == true, CbsPackagesPending == true, uptime,
        ServicingStateKnown: CbsRebootPending.HasValue && CbsRebootInProgress.HasValue && WindowsUpdateRebootRequired.HasValue && CbsPackagesPending.HasValue,
        FileRenameStateKnown: fileRenames.HasValue);
}

public static class ServicingAdmission
{
    public const string Unavailable = "Windows servicing and update status could not be verified. Retry the restart status check before repairing Windows or cleaning components.";

    public static bool? Observe(Func<bool> probe)
    {
        try { return probe(); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { return null; }
    }

    public static string? Blocked(RestartStatus status) =>
        status.RepairBlockingRestart ? "Windows is waiting for a restart to finish installing updates or system changes. Restart first." :
        status.ServicingBusy ? "Windows servicing work is queued or in progress. Wait for it to finish (a restart may be needed)." :
        !status.ServicingStateKnown ? Unavailable : null;

    // A failing reader must never imply that repair is safe.
    public static string? Check(Func<RestartStatus> read)
    {
        try { return Blocked(read()); }
        catch (Exception) { return Unavailable; }
    }
}
