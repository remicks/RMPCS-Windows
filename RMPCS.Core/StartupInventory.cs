namespace RMPCS.Core;

// Read-only view of startup locations beyond the Run entries RMPCS can switch.
public sealed record StartupLocationItem(string Name, string Location, string Target, string State);

public static class StartupInventory
{
    // Explorer's StartupApproved values: 12 bytes; an odd first byte means the user (or Task Manager)
    // turned the item off. A missing value means Windows applies no override.
    public static string ApprovalState(byte[]? data) =>
        data is null ? "On" : data.Length < 1 ? "Unknown" : (data[0] & 1) == 1 ? "Turned off in Windows" : "On";
    public static bool IsStartupTrigger(int triggerType) => triggerType is 8 or 9; // TASK_TRIGGER_BOOT, TASK_TRIGGER_LOGON
    public static string TriggerLocation(bool boot, bool logon) =>
        boot && logon ? "Scheduled task (at startup and sign-in)" : boot ? "Scheduled task (at startup)" : "Scheduled task (at sign-in)";
    public static bool IsWindowsTask(string path) => path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);
    public static string Clean(string? text, int maximum = 400)
    {
        var flat = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return flat.Length > maximum ? flat[..maximum] + "…" : flat;
    }
}

// #10: conditions recorded before and after a maintenance run.
public sealed record RunConditions(int? TempFiles, long? TempBytes, bool TempLimited, IReadOnlyList<(string Name, string Verdict)> Drives);

public static class RunComparison
{
    public static string Format(RunConditions before, RunConditions after)
    {
        var text = new System.Text.StringBuilder("BEFORE AND AFTER\n");
        string Temp(RunConditions c) => c.TempFiles is int files && c.TempBytes is long bytes ? $"{(c.TempLimited ? "at least " : "")}{files:N0} files ({bytes / 1048576d:N1} MiB)" : "not available";
        text.AppendLine($"Temporary files (your temp folder and Windows\\Temp): {Temp(before)} → {Temp(after)}.");
        if (before.Drives.Count == 0 && after.Drives.Count == 0) text.AppendLine("Drive health: not available.");
        foreach (var drive in before.Drives.Select(d => d.Name).Union(after.Drives.Select(d => d.Name)).OrderBy(n => n, StringComparer.Ordinal))
        {
            string b = before.Drives.FirstOrDefault(d => d.Name == drive).Verdict ?? "not available", a = after.Drives.FirstOrDefault(d => d.Name == drive).Verdict ?? "not available";
            text.AppendLine($"Drive health, {drive}: {b} → {a}{(b != a && b != "not available" && a != "not available" ? " (changed: review Drive care)" : "")}.");
        }
        text.AppendLine("Counts include files other programs create or remove during the run.");
        return text.ToString();
    }
}
