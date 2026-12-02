using System.Text;

namespace RMPCS.Core;

// v0.15.2 broken shortcut finder. Shortcut (.lnk) files are parsed as data (MS-SHLLINK); nothing is
// resolved through the shell, launched, or "repaired". A shortcut is reported as broken only when its
// target is a plain local path on a connected fixed drive and Windows says that path does not exist.
public enum ShortcutKind { Path, Advertised, Network, ShellItem, Unreadable }

public sealed record ShortcutTarget(ShortcutKind Kind, string? Target = null, string? Arguments = null);

public static class ShortcutFile
{
    public const int MaximumBytes = 1024 * 1024;
    private static readonly Guid LinkClsid = new("00021401-0000-0000-C000-000000000046");
    private const uint HasIdList = 0x1, HasLinkInfo = 0x2, HasName = 0x4, HasRelativePath = 0x8, HasWorkingDir = 0x10, HasArguments = 0x20,
        HasIcon = 0x40, IsUnicode = 0x80, HasExpString = 0x200, HasDarwinId = 0x1000;

    public static ShortcutTarget Read(ReadOnlySpan<byte> data)
    {
        try { return Parse(data); }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or InvalidDataException or DecoderFallbackException) { return new(ShortcutKind.Unreadable); }
    }

    private static ShortcutTarget Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 76 || data.Length > MaximumBytes || U32(data, 0) != 0x4C || new Guid(data.Slice(4, 16)) != LinkClsid) return new(ShortcutKind.Unreadable);
        uint flags = U32(data, 20);
        int at = 76;
        if ((flags & HasIdList) != 0) at = Checked(data, at + 2 + U16(data, at));
        string? localPath = null; bool network = false;
        if ((flags & HasLinkInfo) != 0)
        {
            int start = at; uint size = U32(data, at); int end = Checked(data, start + (int)Math.Min(size, (uint)data.Length));
            if (size < 28) throw new InvalidDataException();
            uint headerSize = U32(data, at + 4), infoFlags = U32(data, at + 8);
            if ((infoFlags & 1) != 0)
            {
                string? basePath = null, suffix = null;
                if (headerSize >= 0x24)
                {
                    basePath = Utf16Z(data, start + (int)U32(data, at + 28), end);
                    suffix = Utf16Z(data, start + (int)U32(data, at + 32), end);
                }
                basePath ??= AsciiZ(data, start + (int)U32(data, at + 16), end);
                suffix ??= AsciiZ(data, start + (int)U32(data, at + 24), end);
                localPath = basePath is null ? null : basePath + (suffix ?? "");
            }
            network = (infoFlags & 2) != 0;
            at = end;
        }
        string? arguments = null;
        foreach (uint field in new[] { HasName, HasRelativePath, HasWorkingDir, HasArguments, HasIcon })
        {
            if ((flags & field) == 0) continue;
            int count = U16(data, at); at += 2;
            int bytes = (flags & IsUnicode) != 0 ? count * 2 : count;
            Checked(data, at + bytes);
            if (field == HasArguments) arguments = (flags & IsUnicode) != 0 ? Encoding.Unicode.GetString(data.Slice(at, bytes)) : Ascii(data.Slice(at, bytes));
            at += bytes;
        }
        string? expanded = null;
        while (at + 8 <= data.Length)
        {
            uint size = U32(data, at); if (size < 8) break;
            uint signature = U32(data, at + 4);
            int end = Checked(data, at + (int)Math.Min(size, (uint)data.Length));
            if (signature == 0xA0000006) return new(ShortcutKind.Advertised);
            if (signature == 0xA0000001 && size >= 0x314) expanded = Utf16Z(data, at + 268, end) ?? AsciiZ(data, at + 8, at + 268);
            at = end;
        }
        if ((flags & HasDarwinId) != 0) return new(ShortcutKind.Advertised);
        if ((flags & HasExpString) != 0 && !string.IsNullOrEmpty(expanded)) return new(ShortcutKind.Path, expanded, arguments);
        if (!string.IsNullOrEmpty(localPath)) return new(ShortcutKind.Path, localPath, arguments);
        if (network) return new(ShortcutKind.Network);
        return new(ShortcutKind.ShellItem);
    }

    private static uint U32(ReadOnlySpan<byte> d, int at) { Checked(d, at + 4); return BitConverter.ToUInt32(d.Slice(at, 4)); }
    private static int U16(ReadOnlySpan<byte> d, int at) { Checked(d, at + 2); return BitConverter.ToUInt16(d.Slice(at, 2)); }
    private static int Checked(ReadOnlySpan<byte> d, int end) => end < 0 || end > d.Length ? throw new InvalidDataException() : end;
    private static string? Utf16Z(ReadOnlySpan<byte> d, int at, int limit)
    {
        if (at <= 0 || at >= limit) return null;
        for (int i = at; i + 1 < limit; i += 2) if (d[i] == 0 && d[i + 1] == 0) return i == at ? null : Encoding.Unicode.GetString(d[at..i]);
        throw new InvalidDataException();
    }
    // ANSI strings are only trusted when they are plain ASCII; anything else depends on the code page that wrote them.
    private static string? AsciiZ(ReadOnlySpan<byte> d, int at, int limit)
    {
        if (at <= 0 || at >= limit) return null;
        int i = d[at..limit].IndexOf((byte)0); if (i <= 0) return null;
        return Ascii(d.Slice(at, i));
    }
    private static string Ascii(ReadOnlySpan<byte> bytes) => bytes.ContainsAnyInRange((byte)0x80, (byte)0xFF) ? throw new InvalidDataException() : Encoding.ASCII.GetString(bytes);
}

public enum ShortcutVerdict { Working, Broken, Skipped }

public sealed record ShortcutCheck(ShortcutVerdict Verdict, string Reason, string? Target = null);

public sealed record BrokenShortcut(string Id, string Path, string Location, string Target, long Bytes, DateTime WrittenUtc);

public sealed record ShortcutRemoval(int Recycled, int Skipped, bool Cancelled);

public static class BrokenShortcuts
{
    public const int MaximumFiles = 5000, MaximumDepth = 8;

    // exists: true = present, false = missing, null = could not tell. fixedDrive: the drive root is a ready local fixed drive.
    public static ShortcutCheck Check(ShortcutTarget target, Func<string, string> expand, Func<string, bool?> exists, Func<string, bool> fixedDrive)
    {
        switch (target.Kind)
        {
            case ShortcutKind.Advertised: return new(ShortcutVerdict.Skipped, "Windows Installer shortcut (resolved by Windows Installer)");
            case ShortcutKind.Network: return new(ShortcutVerdict.Skipped, "Network location");
            case ShortcutKind.ShellItem: return new(ShortcutVerdict.Skipped, "Windows shell item or app, not a file path");
            case ShortcutKind.Unreadable: return new(ShortcutVerdict.Skipped, "Shortcut could not be read");
        }
        string raw = target.Target!.Trim();
        string path = raw.Contains('%') ? expand(raw) : raw;
        if (path.Contains('%')) return new(ShortcutVerdict.Skipped, "Target uses an unknown variable", raw);
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return new(ShortcutVerdict.Skipped, "Network location", path);
        if (!LocalPath(path)) return new(ShortcutVerdict.Skipped, "Unusual target path", path);
        string full;
        try { full = Path.GetFullPath(path); } catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return new(ShortcutVerdict.Skipped, "Unusual target path", path); }
        if (!fixedDrive(full[..3])) return new(ShortcutVerdict.Skipped, "Target drive is not a connected local fixed drive", full);
        return exists(full) switch
        {
            true => new(ShortcutVerdict.Working, "Target exists", full),
            false => new(ShortcutVerdict.Broken, "Target is missing", full),
            _ => new(ShortcutVerdict.Skipped, "Target could not be checked", full)
        };
    }

    public static bool LocalPath(string path) => path.Length >= 4 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\' && path.IndexOf(':', 2) < 0
        && path.IndexOfAny(['?', '*', '"', '<', '>', '|']) < 0 && !path.Any(char.IsControl);

    public static ShortcutCheck CheckFile(byte[] data) => Check(ShortcutFile.Read(data), Environment.ExpandEnvironmentVariables, WindowsFile.Exists, FixedDrive);

    public static bool FixedDrive(string root)
    {
        try { var drive = new DriveInfo(root); return drive.DriveType == DriveType.Fixed && drive.IsReady; }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { return false; }
    }

    // Files a scan never opens: links, cloud placeholders and anything too large to be a shortcut.
    public static bool Unsupported(FileAttributes attributes) => (attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.Directory)) != 0 || ((uint)attributes & 0x440000) != 0;
}

public sealed class ShortcutScan
{
    private readonly Dictionary<string, (BrokenShortcut Entry, string Root)> found = new(StringComparer.Ordinal);
    public IReadOnlyList<BrokenShortcut> Entries { get; }
    public int Checked { get; }
    public IReadOnlyDictionary<string, int> SkippedReasons { get; }
    public bool Limited { get; }

    private ShortcutScan(List<(BrokenShortcut, string)> rows, int checkedCount, Dictionary<string, int> skipped, bool limited)
    {
        foreach (var row in rows) found[row.Item1.Id] = row;
        Entries = rows.Select(r => r.Item1).ToList().AsReadOnly(); Checked = checkedCount; SkippedReasons = skipped; Limited = limited;
    }

    public static ShortcutScan Scan(IEnumerable<(string Root, string Label)> roots, CancellationToken cancel)
    {
        var rows = new List<(BrokenShortcut, string)>(); var skipped = new Dictionary<string, int>(); int count = 0; bool limited = false;
        void Skip(string reason) => skipped[reason] = skipped.GetValueOrDefault(reason) + 1;
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = BrokenShortcuts.MaximumDepth, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var (rawRoot, label) in roots)
        {
            string root;
            try { root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rawRoot)); SafeFileScope.NoLinks(root); if (!Directory.Exists(root)) continue; }
            catch (Exception ex) when (SafeFileScope.FileError(ex) || ex is ArgumentException) { Skip("Folder could not be checked"); continue; }
            IEnumerator<FileInfo> files;
            try { files = new DirectoryInfo(root).EnumerateFiles("*.lnk", options).GetEnumerator(); }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { Skip("Folder could not be checked"); continue; }
            using var _ = files;
            while (true)
            {
                try { if (!files.MoveNext()) break; }
                catch (Exception ex) when (SafeFileScope.FileError(ex)) { Skip("Folder could not be checked"); break; }
                var file = files.Current;
                cancel.ThrowIfCancellationRequested();
                if (++count > BrokenShortcuts.MaximumFiles) { limited = true; break; }
                try
                {
                    if (!file.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) continue;
                    if (BrokenShortcuts.Unsupported(file.Attributes) || file.Length > ShortcutFile.MaximumBytes) { Skip("Linked, cloud-only or oversized shortcut"); continue; }
                    var check = BrokenShortcuts.CheckFile(File.ReadAllBytes(file.FullName));
                    if (check.Verdict == ShortcutVerdict.Skipped) Skip(check.Reason);
                    else if (check.Verdict == ShortcutVerdict.Broken)
                        rows.Add((new(Guid.NewGuid().ToString("N"), file.FullName, label, check.Target!, file.Length, file.LastWriteTimeUtc), root));
                }
                catch (Exception ex) when (SafeFileScope.FileError(ex)) { Skip("Shortcut could not be read"); }
            }
            if (limited) break;
        }
        return new(rows, Math.Min(count, BrokenShortcuts.MaximumFiles), skipped, limited);
    }

    // Each selected shortcut is re-read and must still be unchanged and still broken; recycle() sends it to the Recycle Bin.
    public ShortcutRemoval Remove(IEnumerable<string> ids, Func<string, bool> recycle, CancellationToken cancel)
    {
        int recycled = 0, skipped = 0;
        foreach (string id in ids.Distinct(StringComparer.Ordinal).Take(BrokenShortcuts.MaximumFiles))
        {
            if (cancel.IsCancellationRequested) return new(recycled, skipped, true);
            if (!found.Remove(id, out var row)) { skipped++; continue; }
            try
            {
                var (entry, root) = row;
                SafeFileScope.NoLinks(entry.Path);
                if (!SafeFileScope.Inside(entry.Path, root)) { skipped++; continue; }
                var info = new FileInfo(entry.Path);
                if (!info.Exists || BrokenShortcuts.Unsupported(info.Attributes) || info.Length != entry.Bytes || info.LastWriteTimeUtc != entry.WrittenUtc) { skipped++; continue; }
                var check = BrokenShortcuts.CheckFile(File.ReadAllBytes(entry.Path));
                if (check.Verdict != ShortcutVerdict.Broken || !string.Equals(check.Target, entry.Target, StringComparison.OrdinalIgnoreCase)) { skipped++; continue; }
                if (recycle(entry.Path)) recycled++; else skipped++;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
        }
        return new(recycled, skipped, false);
    }
}
