namespace RMPCS.Core;

// Read-only view of startup locations beyond the Run entries RMPCS can switch.
public sealed record StartupLocationItem(string Name, string Location, string Target, string State, StartupEditSnapshot? Edit = null)
{
    public bool Enabled => Edit?.Enabled ?? false;
    public bool CanEdit => Edit is { Allowed: true };
    public string SwitchLabel => Edit is { Allowed: true } ? Enabled ? "On" : "Off" : "Locked";
}

public sealed record StartupEditSnapshot(string Kind, string Scope, string Name, string Fingerprint, bool Enabled, string? Approval, bool Allowed = true);

public static class StartupEditorPolicy
{
    public static readonly string[] Locations = ["User64", "Machine64", "Machine32", "UserFolder", "CommonFolder", "Tasks", "Approvals"];
    public static string Id(StartupEditSnapshot item, string sid) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sid+"|"+item.Kind+"|"+item.Scope+"|"+item.Name+"|"+item.Fingerprint)));
    public static bool? ApprovalEnabled(byte[]? data) => data is null ? true : data.Length == 12 && data[1] == 0 && data[2] == 0 && data[3] == 0 ? data[0] switch { 2 or 6 => true, 3 or 7 => false, _ => null } : null;
    public static byte[] SetApproval(byte[]? before, bool enabled, long disabledAt)
    {
        if(ApprovalEnabled(before) is null)throw new InvalidOperationException("Windows startup state uses an unrecognized format; no change was made.");
        var result=before?.ToArray() ?? new byte[12];
        result[0]=(byte)((before is { Length: 12 } && before[0] is 6 or 7 ? 6 : 2)+(enabled?0:1));
        BitConverter.GetBytes(enabled?0:disabledAt).CopyTo(result,4);return result;
    }
    public static void Validate(StartupEditSnapshot item)
    {
        if(!item.Allowed || item.Fingerprint.Length!=64 || !item.Fingerprint.All(Uri.IsHexDigit))throw new InvalidOperationException("This startup entry cannot be changed safely. Refresh the list.");
        string stem=item.Name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        bool reserved=stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length==4 && (stem.StartsWith("COM",StringComparison.Ordinal)||stem.StartsWith("LPT",StringComparison.Ordinal)) && stem[3] is >= '1' and <= '9';
        if(item.Kind=="Folder" && !reserved && item.Scope is "UserFolder" or "CommonFolder" && item.Name.Length is >0 and <=255 && item.Name is not ("." or "..") && !item.Name.Any(char.IsControl) && !item.Name.EndsWith('.') && !item.Name.EndsWith(' ') && item.Name.IndexOfAny(['\\','/',':','"','<','>','|','?','*'])<0 && !item.Name.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase))return;
        if(item.Kind=="RunApproval" && item.Scope is "User64" or "Machine64" or "Machine32" && item.Name.Length is >0 and <=255 && !item.Name.Any(char.IsControl))return;
        if(item.Kind=="Task" && item.Scope=="Tasks" && item.Name.Length>1 && item.Name.StartsWith('\\') && !item.Name.EndsWith('\\') && !item.Name.Contains(@"\\",StringComparison.Ordinal) && !item.Name.Contains('/') && !item.Name.StartsWith(@"\Microsoft\",StringComparison.OrdinalIgnoreCase) && !item.Name.Contains("..",StringComparison.Ordinal) && !item.Name.Any(char.IsControl) && item.Name.Length<=1024 && !item.Name.Contains("RMPCS",StringComparison.OrdinalIgnoreCase))return;
        throw new InvalidOperationException("This is a protected or unsupported startup location.");
    }
}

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
