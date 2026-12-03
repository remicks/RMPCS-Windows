using System.Text;
using System.Text.RegularExpressions;

namespace RMPCS.Core;

// v0.15.7 drive optimization history, read-only, from Windows' own Application log (Microsoft-Windows-Defrag event 258:
// "The storage optimizer successfully completed <operation> on <volume>"). Shows when Windows last trimmed or
// defragmented each drive so people don't optimize again needlessly.
public sealed record OptimizationRecord(DateTime AtUtc, string Operation, string Volume);

public static partial class OptimizationHistory
{
    public const string Channel = "Application";
    public const string Filter = "*[System[Provider[@Name='Microsoft-Windows-Defrag'] and EventID=258]]";
    public const int MaximumEvents = 500, OverdueDays = 35;

    public static OptimizationRecord? Parse(DateTime atUtc, IReadOnlyList<string> values)
    {
        if (values.Count < 2) return null;
        string operation = StartupInventory.Clean(values[0], 40), volume = StartupInventory.Clean(values[1], 80);
        return operation.Length == 0 || volume.Length == 0 ? null : new(atUtc, operation, volume);
    }

    public static string OperationName(string operation) => operation.Trim().ToLowerInvariant() switch
    {
        "retrim" => "Trim",
        "defragmentation" => "Defragmentation",
        "boot optimization" => "Boot optimization",
        "slab consolidation" => "Slab consolidation",
        "tier optimization" => "Tier optimization",
        "slab analysis" or "analysis" => "Analysis",
        var other => other.Length > 0 ? char.ToUpperInvariant(other[0]) + other[1..] : "Optimization",
    };

    [GeneratedRegex(@"\(([A-Za-z]:)\)\s*$")] private static partial Regex DriveLetter();
    // "4TB-SSD-GAMES (E:)" -> "E:"; volumes without a letter keep their label.
    public static string Drive(string volume) => DriveLetter().Match(volume) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : volume;
    public static string Label(string volume) => DriveLetter().Replace(volume, "").Trim();

    public static string Summary(IReadOnlyList<OptimizationRecord> records, DateTime nowUtc)
    {
        if (records.Count == 0) return "Windows hasn't recorded any completed drive optimization in its Application log. Windows normally optimizes drives weekly while the PC is idle; the log may have been cleared.";
        string Ago(DateTime at) { int days = (int)Math.Floor((nowUtc - at).TotalDays); return days <= 0 ? "today" : days == 1 ? "yesterday" : $"{days} days ago"; }
        var text = new StringBuilder($"Windows recorded {records.Count} completed optimization{(records.Count == 1 ? "" : "s")} between {records.Min(r => r.AtUtc).ToLocalTime():d} and {records.Max(r => r.AtUtc).ToLocalTime():d}.\n");
        var overdue = new List<string>();
        foreach (var drive in records.GroupBy(r => Drive(r.Volume), StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var latest = drive.MaxBy(r => r.AtUtc)!;
            string label = Label(latest.Volume);
            var operations = drive.GroupBy(r => OperationName(r.Operation)).Select(g => g.MaxBy(r => r.AtUtc)!).OrderByDescending(r => r.AtUtc)
                .Select(r => $"{OperationName(r.Operation)} {Ago(r.AtUtc)} ({r.AtUtc.ToLocalTime():d})");
            text.AppendLine($"  • {drive.Key}{(label.Length > 0 && label != drive.Key ? $" ({label})" : "")}: {string.Join("; ", operations)}");
            if ((nowUtc - latest.AtUtc).TotalDays > OverdueDays) overdue.Add(drive.Key);
        }
        text.Append(overdue.Count == 0
            ? "Windows' own schedule is keeping these drives optimized, so there's no need to optimize them by hand."
            : $"{string.Join(", ", overdue)} {(overdue.Count == 1 ? "hasn't" : "haven't")} been optimized in over {OverdueDays} days. The drive may be connected only occasionally, or Windows' optimization schedule may be off (Optimize Drives > Change settings).");
        return text.ToString();
    }
}
