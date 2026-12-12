using System.Text;

namespace RMPCS.Core;

// Recent app actions kept in memory for problem reports. Bounded and thread-safe; never written on its own.
public sealed class Breadcrumbs(int capacity = 15)
{
    private readonly Queue<string> items = new();
    private readonly object gate = new();
    public void Add(string text)
    {
        string line = $"{DateTime.Now:HH:mm:ss} {Clean(text)}";
        lock (gate) { items.Enqueue(line); while (items.Count > capacity) items.Dequeue(); }
    }
    public string[] Snapshot() { lock (gate) return items.ToArray(); }
    private static string Clean(string text)
    {
        var flat = new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return flat.Length > 200 ? flat[..200] + "…" : flat;
    }
}

// Local-only problem reports (unexpected errors and UI freezes). Nothing is uploaded.
public static class ProblemReport
{
    public const string Prefix = "RMPCS-problem-";
    // Matches the History list's RMPCS-*.txt pattern and the logs folder's 30-day retention.
    public static string FileName(DateTime now) => $"{Prefix}{now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}.txt";
    public static string Format(string version, string kind, string? page, IEnumerable<string> recent, string details, DateTimeOffset at)
    {
        var text = new StringBuilder();
        text.AppendLine($"RMPCS {version} | Problem report: {kind} | {at:O}");
        text.AppendLine($"Windows {Environment.OSVersion.Version} | .NET {Environment.Version} | {(Environment.Is64BitProcess ? "64-bit" : "32-bit")}");
        text.AppendLine("Page: " + (string.IsNullOrWhiteSpace(page) ? "unknown" : page));
        text.AppendLine();
        text.AppendLine("RECENT ACTIONS (oldest first)");
        bool any = false; foreach (string line in recent) { text.AppendLine("  " + line); any = true; }
        if (!any) text.AppendLine("  none recorded");
        text.AppendLine();
        text.AppendLine("DETAILS");
        text.AppendLine(details.Length > 20000 ? details[..20000] + "\n[truncated]" : details);
        text.AppendLine();
        text.AppendLine("This report was saved only on this PC. It is not sent anywhere. Include it if you report the problem.");
        return text.ToString();
    }
}

// Decides what the app does after an exception reaches the UI thread's last-chance handler.
// Fatal: the process state can't be trusted (or errors keep repeating), so RMPCS saves a report and closes.
// Recoverable: RMPCS keeps running, and the window releases its busy state if no maintenance lease is held.
public sealed class ErrorTriage(int burstLimit = 3, TimeSpan? window = null)
{
    private readonly Queue<DateTime> recent = new();
    private readonly TimeSpan span = window ?? TimeSpan.FromMinutes(1);
    public static bool IsFatalType(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
            if (current is OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException or System.Runtime.InteropServices.SEHException
                or InvalidProgramException or BadImageFormatException or TypeInitializationException or TypeLoadException or MissingMemberException)
                return true;
        return false;
    }
    // Same thread only (the dispatcher). A burst of errors means the app is stuck in a failing loop.
    public bool IsFatal(Exception ex, DateTime nowUtc)
    {
        while (recent.Count > 0 && nowUtc - recent.Peek() > span) recent.Dequeue();
        recent.Enqueue(nowUtc);
        return IsFatalType(ex) || recent.Count > burstLimit;
    }
}
