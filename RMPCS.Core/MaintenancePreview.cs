namespace RMPCS.Core;

public static class MaintenancePreview
{
    /// <summary>Describes a selection without touching the file system, registry, network, or repair commands.</summary>
    public static string Describe(MaintenancePlan plan, bool technical, bool administrator, bool restoreBeforeRepair)
    {
        plan.Validate();
        if (plan.IsEmpty) return "No maintenance tasks selected. Nothing has run.";
        var details = new List<string>
        {
            "Nothing has run. This preview reads only the selected options; it does not scan files or estimate results.",
            plan.Describe(technical),
            administrator ? "Run still requires explicit confirmation and an available maintenance slot."
                : "Run is blocked in this session because administrator access is required."
        };
        if (plan.CleanupAreas().Any(a => a != CleanupArea.RecycleBin))
            details.Add("Ineligible ages and file types, links, locked files, and protected files are skipped. Deletion is permanent.");
        if (plan.RecycleBin) details.Add("Recycle Bin cleanup is permanent and does not filter by age.");
        if (restoreBeforeRepair && (plan.RepairImage || plan.ScanFiles || plan.ResetSearch))
            details.Add("A restore point is requested before repairs. If it cannot be verified, continuation requires separate approval.");
        if (plan.RepairImage || plan.ScanFiles) details.Add("Windows servicing and update status must be verified clear before starting repairs and again before each repair.");
        if (plan.RepairImage && plan.ScanFiles) details.Add("System file repair is skipped if component repair fails, is blocked, or requires a restart.");
        if (plan.RenewDhcp) details.Add("Disconnecting adapters can interrupt VPN and remote sessions. Reconnection is not guaranteed.");
        if (plan.Restart) details.Add("Restart is skipped if an earlier task failed or the queue was stopped. Save your work before running.");
        return string.Join(Environment.NewLine + Environment.NewLine, details);
    }
}
