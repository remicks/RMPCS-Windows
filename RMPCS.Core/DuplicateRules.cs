namespace RMPCS.Core;

// v1.0.7 duplicate finder helpers. They only tick boxes in the review list: the retained copy is still fixed by the
// scan, nothing is removed without the usual confirmation, and every removal is re-checked.
public static class DuplicateRules
{
    // Extra copies that sit inside the given folder (for example Downloads). The kept copy is never selected.
    public static bool InFolder(string extraPath, string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return false;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(extraPath).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    // "Keep the oldest": select an extra copy only when it is newer than the copy that will be kept. Unreadable times
    // leave the row unselected.
    public static bool NewerThanKept(string extraPath, string keptPath, Func<string, DateTime?> changedUtc)
    {
        DateTime? extra = changedUtc(extraPath), kept = changedUtc(keptPath);
        return extra is not null && kept is not null && extra > kept;
    }

    public static DateTime? ChangedUtc(string path)
    {
        try { var info = new FileInfo(path); return info.Exists ? info.LastWriteTimeUtc : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }
}
