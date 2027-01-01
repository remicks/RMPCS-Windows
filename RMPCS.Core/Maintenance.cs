namespace RMPCS.Core;

public enum CleanupArea { UserTemp, WindowsTemp, Prefetch, WindowsLogs, Thumbnails, ErrorArchives, CrashDumps, RecycleBin }
public enum SystemCommand { FlushDns, RepairImage, ScanSystemFiles, ReleaseDhcp, RenewDhcp, Restart10, Restart60, Restart300, AbortRestart }

public sealed record MaintenancePlan
{
    public bool UserTemp { get; init; }
    public bool WindowsTemp { get; init; }
    public bool Prefetch { get; init; }
    public bool WindowsLogs { get; init; }
    public bool Thumbnails { get; init; }
    public bool ErrorArchives { get; init; }
    public bool CrashDumps { get; init; }
    public bool RecycleBin { get; init; }
    public bool ResetSearch { get; init; }
    public bool FlushDns { get; init; }
    public bool RepairImage { get; init; }
    public bool ScanFiles { get; init; }
    public bool RenewDhcp { get; init; }
    public bool Restart { get; init; }
    public int RestartSeconds { get; init; } = 60;
    public int MinimumAgeDays { get; init; } = 7;
    public bool IsEmpty => !CleanupAreas().Any() && !ResetSearch && !FlushDns && !RepairImage && !ScanFiles && !RenewDhcp && !Restart;
    public static MaintenancePlan Light => new() { UserTemp = true, WindowsTemp = true, FlushDns = true };
    public static MaintenancePlan Care => Light with { RepairImage = true, ScanFiles = true };
    public static MaintenancePlan FullBatch => Care with { Prefetch = true, WindowsLogs = true, ResetSearch = true, RenewDhcp = true, Restart = true, MinimumAgeDays = 0 };
    public IEnumerable<CleanupArea> CleanupAreas()
    {
        if (UserTemp) yield return CleanupArea.UserTemp;
        if (WindowsTemp) yield return CleanupArea.WindowsTemp;
        if (Prefetch) yield return CleanupArea.Prefetch;
        if (WindowsLogs) yield return CleanupArea.WindowsLogs;
        if (Thumbnails) yield return CleanupArea.Thumbnails;
        if (ErrorArchives) yield return CleanupArea.ErrorArchives;
        if (CrashDumps) yield return CleanupArea.CrashDumps;
        if (RecycleBin) yield return CleanupArea.RecycleBin;
    }
    public void Validate()
    {
        if (MinimumAgeDays is not (0 or 1 or 7 or 30)) throw new ArgumentException("Unsupported cleanup age.");
        if (RestartSeconds is not (10 or 60 or 300)) throw new ArgumentException("Unsupported restart countdown.");
    }
    public string Describe(bool technical=false) => string.Join(Environment.NewLine,
        CleanupAreas().Select(x => x == CleanupArea.RecycleBin ? "• Permanently empty this user's Recycle Bins (all ages)" : $"• {FriendlyNames.Cleanup(x,technical)}: {(MinimumAgeDays==0?"all eligible ages":$"files older than {MinimumAgeDays} day(s)")}")
        .Concat(new[] { ResetSearch ? "• Rebuild Windows Search results" : null, FlushDns ? technical?"• Refresh website address cache (DNS)":"• Refresh website address cache" : null,
            RepairImage ? technical?"• Repair Windows components (DISM)":"• Repair Windows components" : null, ScanFiles ? technical?"• Check Windows system files (SFC)":"• Check Windows system files" : null,
            RenewDhcp ? "• Disconnect network adapters, then try to reconnect (DHCP release/renew)" : null, Restart ? $"• Restart after successful completion ({RestartSeconds}-second countdown)" : null }.OfType<string>()));
}

public interface IMaintenanceOperations
{
    Task<CleanupResult> CleanAsync(CleanupArea area, int minimumAgeDays);
    Task<int> RunAsync(SystemCommand command);
    // The real Windows operations implementation reads the latest servicing
    // status before each repair. In-memory fixture operations may return clear.
    string? RepairBlockReason();
    // Repairs use the captured output to explain their result; operations without output report only the exit code.
    async Task<(int ExitCode, string Output)> RunWithOutputAsync(SystemCommand command) => (await RunAsync(command), "");
    Task ResetSearchAsync();
}

public sealed record CleanupOutcome(CleanupArea Area, int Deleted, long Bytes, int Skipped, bool Complete);
public sealed record MaintenanceResult(int Failed, int SkippedEntries, bool Stopped, bool RestartScheduled)
{
    public IReadOnlyList<CleanupOutcome> Cleanup { get; init; } = Array.Empty<CleanupOutcome>();
    public IReadOnlyList<string> RepairNotes { get; init; } = Array.Empty<string>();
}

public static class MaintenanceRunner
{
    public static async Task<MaintenanceResult> RunAsync(MaintenancePlan plan, IMaintenanceOperations operations, Action<string> log, Func<bool>? shouldStop = null)
    {
        plan.Validate();
        int failed = 0, skipped = 0;
        bool restart = false, boundaryStopped = false;
        void Refused(string reason) { boundaryStopped = true; log("Maintenance stopped at a safety boundary: " + reason); }
        var cleanup = new List<CleanupOutcome>(); var notes = new List<string>();
        async Task<int> Repair(SystemCommand command, Func<int, string, string> explain)
        {
            string? blocked;
            try { blocked = operations.RepairBlockReason(); }
            catch (Exception) { blocked = ServicingAdmission.Unavailable; }
            if (blocked is not null)
            {
                string skippedRepair = $"{command} skipped: {blocked}";
                notes.Add(skippedRepair); log(skippedRepair);
                return -1;
            }
            int exit; string output = "";
            try { (exit, output) = await operations.RunWithOutputAsync(command); }
            catch (MaintenanceBoundaryRefusedException ex) { Refused(ex.Message); return 0; }
            catch (Exception ex) { log($"{command} failed: {ex.Message}"); exit = -1; }
            string note = explain(exit, output); notes.Add(note); log("What this means: " + note);
            return exit;
        }
        bool Stop() => boundaryStopped || shouldStop?.Invoke() == true;
        async Task<int> Command(SystemCommand command)
        {
            try { return await operations.RunAsync(command); }
            catch (MaintenanceBoundaryRefusedException ex) { Refused(ex.Message); return 0; }
            catch (Exception ex) { log($"{command} failed: {ex.Message}"); return -1; }
        }
        foreach (var area in plan.CleanupAreas())
        {
            if (Stop()) break;
            try
            {
                var result = await operations.CleanAsync(area, plan.MinimumAgeDays);
                cleanup.Add(new(area, result.Deleted, result.Bytes, result.Skipped, true));
                skipped += result.Skipped;
                if (result.StopReason is string reason) Refused(reason);
                log($"{area}: {(area == CleanupArea.RecycleBin ? "estimated bin decrease" : "deleted entries / logical file size")} {result.Deleted:N0} entries, {result.Bytes:N0} bytes, skipped {result.Skipped:N0} entries.");
            }
            catch (Exception ex) { cleanup.Add(new(area, 0, 0, 0, false)); failed++; log($"{area} failed: {ex.Message}"); }
        }
        if (plan.FlushDns && !Stop()) if (await Command(SystemCommand.FlushDns) != 0) failed++;
        bool imageReady = true, imageRestartNeeded = false;
        if (plan.RepairImage && !Stop())
        {
            int exit = await Repair(SystemCommand.RepairImage, RepairOutcome.Dism);
            imageReady = exit == 0;
            imageRestartNeeded = exit == 3010;
            if (!imageReady && !imageRestartNeeded) failed++;
        }
        if (plan.ScanFiles && !Stop())
        {
            if (!imageReady)
            {
                failed++;
                string note = imageRestartNeeded ? "SFC skipped because DISM requires a restart." : "SFC skipped because DISM failed or was blocked.";
                notes.Add(note); log(note);
            }
            else if (await Repair(SystemCommand.ScanSystemFiles, RepairOutcome.Sfc) != 0) failed++;
        }
        if (plan.ResetSearch && !Stop())
        {
            try { await operations.ResetSearchAsync(); log("Search reset accepted. Windows rebuilds the index in the background; indexing is not yet complete."); }
            catch (Exception ex) { failed++; log("Search reset failed: " + ex.Message); }
        }
        if (plan.RenewDhcp && !Stop())
        {
            if (await Command(SystemCommand.ReleaseDhcp) != 0) failed++;
            // A release failure or Stop click must not bypass the reconnection attempt.
            if (await Command(SystemCommand.RenewDhcp) != 0) failed++;
        }
        if (plan.Restart && !Stop())
        {
            if (failed != 0) log("Automatic restart suppressed because a task failed.");
            else
            {
                int exit = await Command(plan.RestartSeconds switch { 10 => SystemCommand.Restart10, 300 => SystemCommand.Restart300, _ => SystemCommand.Restart60 });
                restart = exit == 0;
                if (!restart) failed++;
            }
        }
        return new(failed, skipped, Stop(), restart) { Cleanup = cleanup.ToArray(), RepairNotes = notes.ToArray() };
    }
}
