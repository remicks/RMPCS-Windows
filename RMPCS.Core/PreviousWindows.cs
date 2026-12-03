using System.Text;

namespace RMPCS.Core;

// v1.0.1 previous Windows installation and upgrade leftovers on the Windows drive. Read-only: RMPCS measures the
// folders and hands off to Windows' own Storage settings, which removes them safely. It never deletes them itself.
public sealed record PreviousWindowsFolder(string Path, string Kind, long Bytes, int Files, bool Partial, DateTime CreatedUtc);

public static class PreviousWindows
{
    public static readonly (string Name, string Kind)[] Candidates =
        [("Windows.old", "Previous Windows installation"), ("$WINDOWS.~BT", "Temporary Windows upgrade files"), ("$Windows.~WS", "Windows upgrade media files")];
    public const int RollbackDays = 10, MaximumFiles = 1_000_000;
    public const string SettingsUri = "ms-settings:storagesense";

    public static PreviousWindowsFolder? Measure(string path, string kind, CancellationToken cancel)
    {
        var folder = new DirectoryInfo(path);
        if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0) return null;
        long bytes = 0; int files = 0; bool partial = false;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint, ReturnSpecialDirectories = false };
        try
        {
            foreach (var file in folder.EnumerateFiles("*", options))
            {
                if (++files > MaximumFiles) { partial = true; break; }
                if ((files & 4095) == 0) cancel.ThrowIfCancellationRequested();
                try { bytes += file.Length; } catch (Exception ex) when (SafeFileScope.FileError(ex)) { partial = true; }
            }
        }
        catch (Exception ex) when (SafeFileScope.FileError(ex)) { partial = true; }
        cancel.ThrowIfCancellationRequested();
        return new(folder.FullName, kind, bytes, Math.Min(files, MaximumFiles), partial, folder.CreationTimeUtc);
    }

    public static string Summary(IReadOnlyList<PreviousWindowsFolder> folders, DateTime nowUtc)
    {
        if (folders.Count == 0) return "No previous Windows installation or upgrade files were found on the Windows drive. Nothing to clean up here.";
        var text = new StringBuilder($"Found {DiskUsage.Size(folders.Sum(f => f.Bytes))} of earlier Windows files:\n");
        foreach (var f in folders)
            text.AppendLine($"  • {f.Path}: {f.Kind}, {DiskUsage.Size(f.Bytes)} in {f.Files:N0} files{(f.Partial ? " (some parts couldn't be read, so the size may be higher)" : "")}, created {f.CreatedUtc.ToLocalTime():d}.");
        if (folders.FirstOrDefault(f => f.Kind == Candidates[0].Kind) is { } old && nowUtc - old.CreatedUtc < TimeSpan.FromDays(RollbackDays))
            text.AppendLine($"You may still be able to go back to your previous Windows version (Settings > System > Recovery) until about {old.CreatedUtc.AddDays(RollbackDays).ToLocalTime():d}. Removing Windows.old ends that option.");
        text.Append("RMPCS doesn't delete these folders. Open Windows' Storage settings, choose Temporary files, then select \"Previous Windows installation(s)\" and \"Temporary Windows installation files\". Windows also removes Windows.old on its own after about 10 days.");
        return text.ToString();
    }
}
