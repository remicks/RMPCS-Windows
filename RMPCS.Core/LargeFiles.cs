namespace RMPCS.Core;

// v0.15.5 large file finder for personal folders. Lists the biggest files over a chosen size, largest first;
// nothing is selected. Hidden, system, linked and cloud-only (not stored locally) files are skipped. Each selected
// file is checked again (same size and last change, still inside the scanned folder, no links) before it is moved
// to the Recycle Bin.
public sealed record LargeFile(string Id, string Path, string Location, long Bytes, DateTime ChangedUtc);

public sealed class LargeFileScan
{
    public const int MaximumFiles = 2_000_000, MaximumResults = 500;
    public static readonly long[] Sizes = [100L << 20, 500L << 20, 1L << 30, 5L << 30];
    private const FileAttributes Skip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline | (FileAttributes)0x400000 /* RecallOnDataAccess */ | (FileAttributes)0x40000 /* RecallOnOpen */;
    private readonly Dictionary<string, (LargeFile Entry, string Root)> found = new(StringComparer.Ordinal);
    public IReadOnlyList<LargeFile> Entries { get; }
    public int Files { get; }
    public int Matched { get; }
    public bool Limited { get; }
    public long MinimumBytes { get; }

    private LargeFileScan(List<(LargeFile, string)> rows, int files, int matched, bool limited, long minimum)
    {
        foreach (var row in rows) found[row.Item1.Id] = row;
        Entries = rows.Select(r => r.Item1).ToList().AsReadOnly(); Files = files; Matched = matched; Limited = limited; MinimumBytes = minimum;
    }

    public static LargeFileScan Scan(IEnumerable<(string Root, string Label)> roots, long minimumBytes, CancellationToken cancel)
    {
        if (minimumBytes < 1L << 20) throw new ArgumentOutOfRangeException(nameof(minimumBytes));
        var rows = new List<(LargeFile Entry, string Root)>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int files = 0, matched = 0; bool limited = false;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = Skip, ReturnSpecialDirectories = false };
        var list = roots.Where(r => r.Root.Length > 3).Select(r => (Root: System.IO.Path.TrimEndingDirectorySeparator(r.Root), r.Label)).ToArray();
        foreach (var (root, label) in list)
        {
            if (limited) break;
            // A known folder nested in another (Music inside Videos) is walked once, under the outer root.
            if (list.Any(o => !o.Root.Equals(root, StringComparison.OrdinalIgnoreCase) && SafeFileScope.Inside(root, o.Root))) continue;
            try { SafeFileScope.NoLinks(root); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { continue; }
            if (!Directory.Exists(root)) continue;
            try
            {
                foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", options))
                {
                    if (++files > MaximumFiles) { limited = true; break; }
                    if ((files & 4095) == 0) cancel.ThrowIfCancellationRequested();
                    long length; DateTime changed;
                    try { length = file.Length; changed = file.LastWriteTimeUtc; } catch (Exception ex) when (SafeFileScope.FileError(ex)) { continue; }
                    if (length < minimumBytes || !seen.Add(file.FullName)) continue;
                    matched++;
                    rows.Add((new LargeFile(Guid.NewGuid().ToString("N"), file.FullName, label, length, changed), root));
                }
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { }
        }
        cancel.ThrowIfCancellationRequested();
        return new LargeFileScan(rows.OrderByDescending(r => r.Entry.Bytes).ThenBy(r => r.Entry.Path, StringComparer.OrdinalIgnoreCase).Take(MaximumResults).ToList(), files, matched, limited, minimumBytes);
    }

    public static bool Unchanged(string path, string root, long bytes, DateTime changedUtc)
    {
        if (!SafeFileScope.Inside(path, root)) return false;
        SafeFileScope.NoLinks(path);
        var info = new FileInfo(path);
        return info.Exists && (info.Attributes & Skip) == 0 && info.Length == bytes && info.LastWriteTimeUtc == changedUtc;
    }

    public EmptyFolderRemoval Remove(IEnumerable<string> ids, Func<string, bool> recycle, CancellationToken cancel)
    {
        int recycled = 0, skipped = 0;
        foreach (string id in ids.Distinct(StringComparer.Ordinal).Take(MaximumResults))
        {
            if (cancel.IsCancellationRequested) return new(recycled, skipped, true);
            if (!found.Remove(id, out var row)) { skipped++; continue; }
            try
            {
                if (!Unchanged(row.Entry.Path, row.Root, row.Entry.Bytes, row.Entry.ChangedUtc)) { skipped++; continue; }
                if (recycle(row.Entry.Path)) recycled++; else skipped++;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
        }
        return new(recycled, skipped, false);
    }

    public static string SizeLabel(long bytes) => bytes >= 1L << 30 ? $"{bytes >> 30} GB" : $"{bytes >> 20} MB";
}
