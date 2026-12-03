using System.Globalization;

namespace RMPCS.Core;

// v0.15.4 read-only list of existing restore points (WMI root\default SystemRestore). RMPCS never restores,
// deletes or changes restore points; Open System Restore starts Windows' own wizard, which asks for
// administrator approval itself.
public sealed record RestorePointInfo(long Sequence, DateTime? CreatedUtc, string Description, string Type);

public static class RestorePointList
{
    public const int MaximumPoints = 2048;
    public static readonly string Query = "SELECT SequenceNumber, Description, CreationTime, RestorePointType FROM SystemRestore";

    // WMI CIM_DATETIME, e.g. 20261203140512.000000-000 (offset in minutes).
    public static DateTime? ParseTime(string? value)
    {
        if (value is null || value.Length < 25 || !DateTime.TryParseExact(value[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)) return null;
        if (!int.TryParse(value[21..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int offset) || Math.Abs(offset) > 24 * 60) return null;
        return DateTime.SpecifyKind(local.AddMinutes(-offset), DateTimeKind.Utc);
    }

    public static string TypeLabel(long type) => type switch
    {
        0 => "App install", 1 => "App uninstall", 6 => "Restore", 7 => "Checkpoint", 10 => "Driver install", 12 => "Settings change", 13 => "Cancelled operation", _ => "Other"
    };

    public static string Summary(IReadOnlyList<RestorePointInfo> points, DateTime nowUtc)
    {
        if (points.Count == 0) return "No restore points were found. System Protection may be off for the Windows drive, or Windows removed older points to save space.";
        var newest = points.Where(p => p.CreatedUtc is not null).MaxBy(p => p.CreatedUtc);
        string age = newest?.CreatedUtc is DateTime created ? Age(nowUtc - created) : "unknown";
        return $"{points.Count} restore point{(points.Count == 1 ? "" : "s")}; the newest is {age} old." + (newest?.CreatedUtc is DateTime c && nowUtc - c > TimeSpan.FromDays(30) ? " Consider creating one before your next big change." : "")
            + " To use one, choose Open System Restore: Windows' own wizard shows what will change and asks before it restarts.";
    }

    private static string Age(TimeSpan span) => span.TotalDays >= 2 ? $"{(int)span.TotalDays} days" : span.TotalHours >= 2 ? $"{(int)span.TotalHours} hours" : "less than 2 hours";
}
