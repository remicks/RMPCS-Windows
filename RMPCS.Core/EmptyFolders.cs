namespace RMPCS.Core;

// v0.15.2 empty folder finder for personal folders. A folder qualifies only when nothing at any depth
// below it is a file, link or hidden/system item, and it and every folder inside it were last changed
// before the age cutoff. Project folders (anything under a folder containing .git) are left alone.
// Only the top-most qualifying folder is listed; the selected root itself is never listed.
public sealed record EmptyFolder(string Id, string Path, string Location, int Subfolders, DateTime ChangedUtc);

public sealed record EmptyFolderRemoval(int Recycled, int Skipped, bool Cancelled);

public sealed class EmptyFolderScan
{
    public const int MaximumFolders = 100_000, MaximumResults = 2000, MaximumDepth = 32, DefaultAgeDays = 7;
    private const FileAttributes Protected = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline;
    private readonly Dictionary<string, (EmptyFolder Entry, string Root)> found = new(StringComparer.Ordinal);
    public IReadOnlyList<EmptyFolder> Entries { get; }
    public int Folders { get; }
    public int Skipped { get; }
    public bool Limited { get; }
    public DateTime CutoffUtc { get; }

    private EmptyFolderScan(List<(EmptyFolder, string)> rows, int folders, int skipped, bool limited, DateTime cutoff)
    {
        foreach (var row in rows) found[row.Item1.Id] = row;
        Entries = rows.Select(r => r.Item1).ToList().AsReadOnly(); Folders = folders; Skipped = skipped; Limited = limited; CutoffUtc = cutoff;
    }

    public static EmptyFolderScan Scan(IEnumerable<(string Root, string Label)> roots, DateTime nowUtc, CancellationToken cancel, int ageDays = DefaultAgeDays)
    {
        if (ageDays is < 1 or > 365) throw new ArgumentOutOfRangeException(nameof(ageDays));
        var cutoff = nowUtc.AddDays(-ageDays);
        var rows = new List<(EmptyFolder, string)>(); int folders = 0, skipped = 0; bool limited = false;
        var accepted = new List<(string Root, string Label)>();
        foreach (var (rawRoot, label) in roots)
        {
            try { accepted.Add((SafeFileScope.LocalFolder(rawRoot), label)); }
            catch (Exception ex) when (SafeFileScope.FileError(ex) || ex is ArgumentException) { skipped++; }
        }
        // Known folders can be nested (for example Music inside Videos); walk each tree once, from its outermost root.
        accepted = accepted.Where((r, i) => !accepted.Where((o, j) => j != i && (SafeFileScope.Inside(r.Root, o.Root) || (j < i && o.Root.Equals(r.Root, StringComparison.OrdinalIgnoreCase)))).Any()).ToList();
        foreach (var (root, label) in accepted)
        {
            // Post-order walk: a folder is empty only if every child folder is.
            (bool Empty, int Count, DateTime Changed) Visit(DirectoryInfo folder, int depth, bool isRoot)
            {
                cancel.ThrowIfCancellationRequested();
                if (++folders > MaximumFolders) { limited = true; return (false, 0, default); }
                if (depth > MaximumDepth) { skipped++; return (false, 0, default); }
                FileSystemInfo[] children;
                try { children = folder.GetFileSystemInfos(); }
                catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; return (false, 0, default); }
                if (children.Any(c => c.Name.Equals(".git", StringComparison.OrdinalIgnoreCase))) return (false, 0, default);
                bool empty = true; int count = 0; DateTime changed = folder.LastWriteTimeUtc;
                var emptyChildren = new List<(DirectoryInfo Folder, int Count, DateTime Changed)>();
                foreach (var child in children)
                {
                    if (limited) return (false, 0, default);
                    if (child is not DirectoryInfo sub || (child.Attributes & Protected) != 0) { empty = false; continue; }
                    var result = Visit(sub, depth + 1, false);
                    if (result.Empty) { emptyChildren.Add((sub, result.Count, result.Changed)); count += 1 + result.Count; if (result.Changed > changed) changed = result.Changed; }
                    else empty = false;
                }
                bool old = changed < cutoff;
                if (!isRoot && empty && old) return (true, count, changed);
                // This folder is kept (it holds something, is too new, or is the root): list its empty children.
                foreach (var (sub, subCount, subChanged) in emptyChildren)
                {
                    if (subChanged >= cutoff) continue;
                    if (rows.Count >= MaximumResults) { limited = true; break; }
                    rows.Add((new(Guid.NewGuid().ToString("N"), sub.FullName, label, subCount, subChanged), root));
                }
                return (false, 0, default);
            }
            try { Visit(new DirectoryInfo(root), 0, true); }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
            if (limited) break;
        }
        return new(rows, Math.Min(folders, MaximumFolders), skipped, limited, cutoff);
    }

    // Re-checks one folder tree right before removal: still inside its root, no links, still empty and still old.
    public static bool StillEmpty(string path, string root, DateTime cutoff)
    {
        if (!SafeFileScope.Inside(path, root)) return false;
        SafeFileScope.NoLinks(path);
        var pending = new Stack<(DirectoryInfo Folder, int Depth)>(); pending.Push((new DirectoryInfo(path), 0)); int seen = 0;
        while (pending.TryPop(out var item))
        {
            var (folder, depth) = item;
            if (++seen > MaximumFolders || depth > MaximumDepth || !folder.Exists || (folder.Attributes & Protected) != 0 || folder.LastWriteTimeUtc >= cutoff) return false;
            foreach (var child in folder.GetFileSystemInfos())
            {
                if (child is not DirectoryInfo sub || (child.Attributes & Protected) != 0) return false;
                pending.Push((sub, depth + 1));
            }
        }
        return true;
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
                if (!StillEmpty(row.Entry.Path, row.Root, CutoffUtc)) { skipped++; continue; }
                if (recycle(row.Entry.Path)) recycled++; else skipped++;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
        }
        return new(recycled, skipped, false);
    }
}
