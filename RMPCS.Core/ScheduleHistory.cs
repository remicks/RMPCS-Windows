using System.Globalization;
using System.Text.RegularExpressions;

namespace RMPCS.Core;

// v0.15.4 scheduled care run history, read from RMPCS's own session logs (read-only), plus a plain-language
// notice built from Task Scheduler's last-run result and missed-run count.
public sealed record ScheduledRun(DateTimeOffset Started, string Kind, string Outcome, string Detail, string File);

public static partial class ScheduleHistory
{
    public const int Shown = 5, MaximumFiles = 400;
    private const int TaskHasNotRun = 0x41303, TaskRunning = 0x41301;

    // Returns null for logs that are not scheduled care runs.
    public static ScheduledRun? Parse(string file, string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return null;
        var header = lines[0].Split(" | ");
        if (header.Length < 3 || !header[0].StartsWith("RMPCS ", StringComparison.Ordinal)) return null;
        if (!DateTimeOffset.TryParse(header[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started)) return null;
        string label = header[1];
        string kind = label switch { "--scheduled-light" => "Light care", "--scheduled-repair" => "Care with repairs", "Scheduled startup failure" => "Scheduled care", _ => "" };
        if (kind.Length == 0) return null;
        var body = lines.Skip(1).Select(Strip).ToArray();
        if (label == "Scheduled startup failure")
            return new(started, kind, "Could not start", StartupInventory.Clean(body.FirstOrDefault() ?? "", 160), file);
        string? skipped = body.FirstOrDefault(l => l.StartsWith("Skipped", StringComparison.Ordinal));
        if (skipped is not null) return new(started, kind, "Skipped", StartupInventory.Clean(skipped["Skipped".Length..].TrimStart(':', ' '), 160), file);
        var completed = body.Select(l => Completed().Match(l)).FirstOrDefault(m => m.Success);
        if (completed is null) return new(started, kind, "Did not finish", "The log ends before the run finished (stopped, signed out or still running).", file);
        int failed = int.Parse(completed.Groups[1].Value, CultureInfo.InvariantCulture);
        var freed = body.Select(l => Freed().Match(l)).FirstOrDefault(m => m.Success);
        string space = freed is not null && long.TryParse(freed.Groups[1].Value.Replace(",", "").Replace(".", "").Replace(" ", "").Replace(" ", ""), NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) ? $"Removed about {DiskUsage.Size(bytes)} of files." : "";
        return new(started, kind, failed == 0 ? "Completed" : $"Completed, {failed} task{(failed == 1 ? "" : "s")} failed", space, file);
    }

    public static IReadOnlyList<ScheduledRun> Recent(IEnumerable<(string File, string Text)> logs, int count = Shown) =>
        logs.Select(l => Parse(l.File, l.Text)).OfType<ScheduledRun>().OrderByDescending(r => r.Started).Take(count).ToArray();

    // lastResult is IRegisteredTask.LastTaskResult; lastRun is null when Windows reports no run.
    public static string Notice(int missedRuns, DateTime? lastRun, int lastResult, IReadOnlyList<ScheduledRun> recent)
    {
        var parts = new List<string>();
        if (missedRuns > 0) parts.Add($"Windows reports {missedRuns} missed scheduled start{(missedRuns == 1 ? "" : "s")}, usually because the PC was off or asleep at the scheduled time.");
        if (lastResult == TaskHasNotRun || lastRun is null) parts.Add("The schedule hasn't run yet.");
        else if (lastResult == TaskRunning) parts.Add("Scheduled care is running now.");
        else if (lastResult != 0) parts.Add($"The last scheduled start on {lastRun:g} ended with code 0x{lastResult:X8}; check its log on the History page.");
        var last = recent.FirstOrDefault();
        if (last is { Outcome: "Skipped" or "Could not start" or "Did not finish" }) parts.Add($"Last run ({last.Started.LocalDateTime:g}): {last.Outcome.ToLowerInvariant()}. {last.Detail}".Trim());
        return parts.Count == 0 ? "No missed or skipped runs reported." : string.Join(" ", parts);
    }

    private static string Strip(string line) => line.Length > 11 && line[0] == '[' && line[9] == ']' ? line[11..] : line;
    [GeneratedRegex(@"^Completed: (\d+) failed tasks")] private static partial Regex Completed();
    [GeneratedRegex(@"logical size: ([\d,.  ]+) bytes")] private static partial Regex Freed();
}
