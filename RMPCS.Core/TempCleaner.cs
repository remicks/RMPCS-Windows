namespace RMPCS.Core;

public sealed record CleanupPreview(IReadOnlyList<string> Files, long Bytes, int Skipped, DateTime CutoffUtc)
{
    // A preview fabricated from path strings alone cannot authorize deletion.
    internal IReadOnlyDictionary<string, string>? Identities { get; init; }
}
public sealed record CleanupMeasurement(long Items, long Bytes, int Skipped);
public sealed record CleanupResult(int Deleted, long Bytes, int Skipped) { public string? StopReason { get; init; } }

// Only the application's fixed temp roots may be supplied in production.
// Never follows junctions/symlinks, deletes directories, or clears read-only flags.
public sealed class TempCleaner
{
    private readonly string[] roots;
    private readonly int minimumAgeDays;
    private readonly Func<string, bool> include;
    public TempCleaner(IEnumerable<string> allowedRoots, int minimumAgeDays = 7, Func<string, bool>? include = null)
    {
        if (minimumAgeDays is < 0 or > 365) throw new ArgumentOutOfRangeException(nameof(minimumAgeDays));
        this.minimumAgeDays = minimumAgeDays;
        this.include = include ?? (_ => true);
        roots = allowedRoots.Select(Path.GetFullPath).Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (roots.Length == 0 || roots.Any(p => string.Equals(p, Path.GetPathRoot(p), StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A filesystem root cannot be a cleanup target.");
    }

    public CleanupPreview Scan(DateTime nowUtc)
    {
        var files = new List<string>();
        var cutoff = nowUtc.AddDays(-minimumAgeDays);
        var totals = Walk(cutoff, files, CancellationToken.None);
        var captured = CapturePreview(files, cutoff, CancellationToken.None);
        return captured with { Skipped = totals.Skipped + captured.Skipped };
    }

    // Accepts only paths within this cleaner's existing scope. Used by bounded
    // cache inventory to preserve its file-count limit and capture native proof.
    public CleanupPreview CapturePreview(IEnumerable<string> candidates, DateTime cutoff, CancellationToken cancel)
    {
        var files = new List<string>(); var identities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long bytes = 0; int skipped = 0;
        foreach (string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancel.ThrowIfCancellationRequested();
            try
            {
                var root = roots.FirstOrDefault(r => IsInside(path, r));
                if (root is null || !IsSafe(path, root) || !include(path)) { skipped++; continue; }
                var stamp = WindowsFile.CaptureCleanupIdentity(path, root, cutoff);
                if (stamp is null) { skipped++; continue; }
                files.Add(path); identities.Add(path, stamp.Value.Identity); bytes += stamp.Value.Bytes;
            }
            catch (Exception ex) when (IsFileError(ex)) { skipped++; }
        }
        return new CleanupPreview(files.AsReadOnly(), bytes, skipped, cutoff)
            { Identities = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(identities) };
    }

    public CleanupPreview SingleFile(CleanupPreview preview, string path)
    {
        // Preserve the original stamp while limiting the authorized set.
        return preview with { Files = new[] { path }, Bytes = 0, Skipped = 0 };
    }

    // Estimates use the same eligibility rules as preview without retaining the file list.
    public CleanupMeasurement Measure(DateTime nowUtc, CancellationToken cancel = default) =>
        Walk(nowUtc.AddDays(-minimumAgeDays), null, cancel);

    private CleanupMeasurement Walk(DateTime cutoff, List<string>? files, CancellationToken cancel)
    {
        long bytes = 0, items = 0;
        int skipped = 0;
        cancel.ThrowIfCancellationRequested();
        foreach (var root in roots)
        {
            cancel.ThrowIfCancellationRequested();
            if (!Directory.Exists(root)) continue;
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.TryPop(out var directory))
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    // The directory and all of its ancestors are verified once here. Entries inside it only
                    // need their own containment and reparse check, instead of re-walking every ancestor
                    // per file (the preview's dominant cost in large temp folders). Clean() still re-runs the
                    // full ancestor walk and handle-based final-path verification before any deletion.
                    if (!IsSafe(directory, root)) { skipped++; continue; }
                    // Attributes, times and size come from the directory read itself (no extra call per entry).
                    foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
                    {
                        cancel.ThrowIfCancellationRequested();
                        try
                        {
                            var path = entry.FullName;
                            if (!IsInside(path, root)) { skipped++; continue; }
                            var attributes = entry.Attributes;
                            if ((attributes & FileAttributes.ReparsePoint) != 0) { skipped++; continue; }
                            if ((attributes & FileAttributes.Directory) != 0) { pending.Push(path); continue; }
                            if (entry is not FileInfo info) { skipped++; continue; }
                            if (!include(path)) continue;
                            if (info.LastWriteTimeUtc >= cutoff || info.CreationTimeUtc >= cutoff) continue;
                            var length = info.Length;
                            files?.Add(path);
                            items++;
                            bytes += length;
                        }
                        catch (Exception ex) when (IsFileError(ex)) { skipped++; }
                    }
                }
                catch (Exception ex) when (IsFileError(ex)) { skipped++; }
            }
        }
        cancel.ThrowIfCancellationRequested();
        return new CleanupMeasurement(items, bytes, skipped);
    }

    public CleanupResult Clean(CleanupPreview preview, Func<IDisposable>? beforeDelete = null)
    {
        int deleted = 0, skipped = preview.Skipped;
        long bytes = 0;
        foreach (var path in preview.Files)
        {
            try
            {
                var root = roots.FirstOrDefault(r => IsInside(path, r));
                if (root is null || !IsSafe(path, root) || !include(path)) { skipped++; continue; }
                if (preview.Identities is null || !preview.Identities.TryGetValue(path, out string? identity)) { skipped++; continue; }
                var length = WindowsFile.DeleteEligible(path, root, preview.CutoffUtc, beforeDelete, identity);
                if (length is null) { skipped++; continue; }
                deleted++;
                bytes += length.Value;
            }
            catch (MaintenanceBoundaryRefusedException ex) { return new CleanupResult(deleted, bytes, skipped) { StopReason = ex.Message }; }
            catch (Exception ex) when (IsFileError(ex)) { skipped++; }
        }
        return new CleanupResult(deleted, bytes, skipped);
    }

    private static bool IsInside(string path, string root) => Path.GetFullPath(path).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    private static bool IsSafe(string path, string root)
    {
        var full = Path.GetFullPath(path);
        if (!string.Equals(full, root, StringComparison.OrdinalIgnoreCase) && !IsInside(full, root)) return false;
        // Inspect all ancestors too, including a root redirected by a junction.
        // An unreadable or missing ancestor is unsafe, as before (File.GetAttributes threw and the item was skipped).
        for (string? current = full; current is not null; current = Path.GetDirectoryName(current))
            if (WindowsFile.Attributes(current) is not FileAttributes attributes || (attributes & FileAttributes.ReparsePoint) != 0) return false;
        return true;
    }
    private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
