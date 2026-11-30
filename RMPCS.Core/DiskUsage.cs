using System.Text;

namespace RMPCS.Core;

// #7 read-only disk space breakdown. Never follows folder links (junctions/symlinks), skips unreadable
// folders, and stops at bounded entry and time limits (results are then marked partial).
public sealed record DiskUsageResult(string Root, long TotalBytes, long Files, long Folders, IReadOnlyList<(string Name, long Bytes, long Files)> TopFolders,
    IReadOnlyList<(string Type, long Bytes, long Files)> TopTypes, IReadOnlyList<(string Path, long Bytes)> LargestFiles, long LooseBytes, int Skipped, bool Limited);

public static class DiskUsage
{
    public const int MaximumEntries = 2_000_000;
    public static readonly TimeSpan MaximumTime = TimeSpan.FromMinutes(3);

    // A local fixed-drive folder or a whole local fixed drive (read-only, so drive roots are allowed here).
    public static string Folder(string path)
    {
        if (!OperatingSystem.IsWindows() || path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\' || path.IndexOf(':', 2) >= 0)
            throw new IOException("Choose a folder or drive on a local fixed disk.");
        string full = Path.GetFullPath(path);
        if (!Directory.Exists(full) || new DriveInfo(Path.GetPathRoot(full)!).DriveType != DriveType.Fixed) throw new IOException("Choose a folder or drive on a local fixed disk.");
        SafeFileScope.NoLinks(full);
        return full;
    }

    public static DiskUsageResult Scan(string path, CancellationToken cancel, IProgress<long>? progress = null)
    {
        string root = Folder(path);
        var folders = new Dictionary<string, (long Bytes, long Files)>(StringComparer.OrdinalIgnoreCase);
        var types = new Dictionary<string, (long Bytes, long Files)>(StringComparer.OrdinalIgnoreCase);
        var largest = new PriorityQueue<(string Path, long Bytes), long>();
        long total = 0, files = 0, dirs = 0, loose = 0, entries = 0; int skipped = 0; bool limited = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var pending = new Stack<(string Path, string? Top)>(); pending.Push((root, null));
        var options = new EnumerationOptions { RecurseSubdirectories = false, IgnoreInaccessible = false, AttributesToSkip = 0, ReturnSpecialDirectories = false };
        while (pending.TryPop(out var folder))
        {
            cancel.ThrowIfCancellationRequested();
            if (entries > MaximumEntries || clock.Elapsed > MaximumTime) { limited = true; break; }
            try
            {
                foreach (var item in new DirectoryInfo(folder.Path).EnumerateFileSystemInfos("*", options))
                {
                    if (++entries > MaximumEntries) { limited = true; break; }
                    if ((entries & 4095) == 0) { cancel.ThrowIfCancellationRequested(); progress?.Report(entries); if (clock.Elapsed > MaximumTime) { limited = true; break; } }
                    var attributes = item.Attributes;
                    if ((attributes & FileAttributes.ReparsePoint) != 0) { skipped++; continue; } // links and cloud placeholders are not followed or counted
                    if ((attributes & FileAttributes.Directory) != 0) { dirs++; pending.Push((item.FullName, folder.Top ?? item.Name)); continue; }
                    if (item is not FileInfo file) continue;
                    long size = file.Length; total += size; files++;
                    if (folder.Top is string top) { var f = folders.GetValueOrDefault(top); folders[top] = (f.Bytes + size, f.Files + 1); } else loose += size;
                    string type = file.Extension.Length is > 1 and <= 12 ? file.Extension.ToLowerInvariant() : "(no extension)";
                    var t = types.GetValueOrDefault(type); types[type] = (t.Bytes + size, t.Files + 1);
                    largest.Enqueue((file.FullName, size), size); if (largest.Count > 15) largest.Dequeue();
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { skipped++; }
            if (limited) break;
        }
        var biggest = new List<(string, long)>(); while (largest.TryDequeue(out var item, out _)) biggest.Add(item); biggest.Reverse();
        return new(root, total, files, dirs, folders.OrderByDescending(f => f.Value.Bytes).Take(15).Select(f => (f.Key, f.Value.Bytes, f.Value.Files)).ToArray(),
            types.OrderByDescending(t => t.Value.Bytes).Take(12).Select(t => (t.Key, t.Value.Bytes, t.Value.Files)).ToArray(), biggest, loose, skipped, limited);
    }

    public static string Size(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):N2} GiB" : bytes >= 1L << 20 ? $"{bytes / (double)(1L << 20):N1} MiB" : $"{bytes / 1024d:N0} KiB";
    public static string Format(DiskUsageResult r, TimeSpan elapsed)
    {
        var text = new StringBuilder();
        text.AppendLine($"{r.Root}: {Size(r.TotalBytes)} in {r.Files:N0} files and {r.Folders:N0} folders ({elapsed.TotalSeconds:N1} s).");
        if (r.Limited) text.AppendLine($"Partial result: the scan stopped at its {MaximumEntries:N0}-entry or {MaximumTime.TotalMinutes:N0}-minute limit. Choose a smaller folder for a complete breakdown.");
        if (r.Skipped > 0) text.AppendLine($"{r.Skipped:N0} links, cloud placeholders or unreadable folders were skipped and are not counted.");
        string Share(long bytes) => r.TotalBytes > 0 ? $"{bytes * 100d / r.TotalBytes:N1}%" : "0%";
        text.AppendLine();
        text.AppendLine("LARGEST FOLDERS");
        foreach (var (name, bytes, count) in r.TopFolders) text.AppendLine($"  {Size(bytes),12}  {Share(bytes),6}  {name}  ({count:N0} files)");
        if (r.LooseBytes > 0) text.AppendLine($"  {Size(r.LooseBytes),12}  {Share(r.LooseBytes),6}  (files directly in this folder)");
        if (r.TopFolders.Count == 0 && r.LooseBytes == 0) text.AppendLine("  none");
        text.AppendLine();
        text.AppendLine("LARGEST FILE TYPES");
        foreach (var (type, bytes, count) in r.TopTypes) text.AppendLine($"  {Size(bytes),12}  {Share(bytes),6}  {type}  ({count:N0} files)");
        text.AppendLine();
        text.AppendLine("LARGEST FILES");
        foreach (var (file, bytes) in r.LargestFiles) text.AppendLine($"  {Size(bytes),12}  {file}");
        text.Append("Read only: nothing was moved or deleted. Sizes are file lengths; compressed or sparse files can use less space on disk.");
        return text.ToString();
    }
}

// #4 installed-files check against RMPCS.files.txt (SHA-256 list written at build time next to RMPCS.exe).
public sealed record IntegrityResult(int Checked, IReadOnlyList<string> Missing, IReadOnlyList<string> Changed);

public static class InstallIntegrity
{
    public const string ListName = "RMPCS.files.txt";
    // Must match RMPCS.Packaging PackageVersion.UpgradeCode (a core check compares them).
    public const string UpgradeCode = "{C19B49F3-55BC-4427-AE35-3E1E27B732A5}";
    public static IntegrityResult Check(string folder, CancellationToken cancel)
    {
        string list = Path.Combine(folder, ListName);
        if (!File.Exists(list)) throw new FileNotFoundException("This copy has no file list (" + ListName + "), so it cannot be checked. Development builds do not include one.");
        var expected = UpdatePackage.ParseSums(File.ReadAllText(list));
        if (expected.Count == 0) throw new InvalidDataException("The file list is empty.");
        var missing = new List<string>(); var changed = new List<string>();
        foreach (var (name, hash) in expected.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase))
        {
            cancel.ThrowIfCancellationRequested();
            string path = Path.Combine(folder, name);
            if (!File.Exists(path)) { missing.Add(name); continue; }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).Equals(hash, StringComparison.OrdinalIgnoreCase)) changed.Add(name);
        }
        return new(expected.Count, missing, changed);
    }
    public static string Format(IntegrityResult r, bool installed) =>
        r.Missing.Count == 0 && r.Changed.Count == 0
            ? $"All {r.Checked} RMPCS files match the list shipped with this version."
            : $"{r.Missing.Count + r.Changed.Count} of {r.Checked} RMPCS files {(r.Missing.Count + r.Changed.Count == 1 ? "does" : "do")} not match the list shipped with this version." +
              (r.Missing.Count > 0 ? "\nMissing: " + string.Join(", ", r.Missing.Take(20)) : "") +
              (r.Changed.Count > 0 ? "\nChanged: " + string.Join(", ", r.Changed.Take(20)) : "") +
              (installed ? "\nChoose Repair installation to have Windows reinstall RMPCS's files." : "\nExtract the portable ZIP again to restore the original files.");
}
