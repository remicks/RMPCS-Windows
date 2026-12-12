using System.Text.RegularExpressions;

namespace RMPCS.Core;

// v0.15.3 after-uninstall leftover review. After an app leaves the installed-apps list, RMPCS can look (on
// request) for folders named exactly after it in the standard program and app-data locations, plus its reported
// install folder. Nothing is selected for the user; selected folders are checked again and moved to the Recycle
// Bin. Registry keys named after the app are listed for review only: RMPCS never deletes registry keys.
public sealed record Leftover(string Id, string Path, string Kind, string Location, long Bytes, int Files, bool Removable, string Note);

public sealed partial class LeftoverScan
{
    public const int MaximumFiles = 200_000;
    private static readonly string[] Generic = ["microsoft", "windows", "common files", "microsoft shared", "packages", "temp", "tmp", "programs", "program files", "programdata", "cache", "data", "app", "apps", "bin", "bin32", "bin64", "x64", "x86", "lib", "common", "shared", "application", "users", "public", "default", "system", "drivers", "installer", "setup", "update", "updater", "uninstall", "logs", "crashpad", "crashdumps", "d3dscache", "nvidia", "amd", "intel", "google", "mozilla", "apple", "adobe", "steam", "rmpcs", "degeneratesinc", "degenerates inc", "windowsapps", "connecteddevicesplatform", "comms", "virtualstore", "history", "inetcache", "fonts"];
    private readonly Dictionary<string, (Leftover Entry, string Root, (int, long, long) Print)> found = new(StringComparer.Ordinal);
    public IReadOnlyList<Leftover> Entries { get; }
    public string AppName { get; }

    private LeftoverScan(string app, List<(Leftover, string, (int, long, long))> rows)
    {
        AppName = app;
        foreach (var row in rows) found[row.Item1.Id] = row;
        Entries = rows.Select(r => r.Item1).ToList().AsReadOnly();
    }

    public static IReadOnlyList<string> NameVariants(string name)
    {
        string clean = name.Trim();
        var list = new List<string> { clean };
        string noArch = ArchitectureSuffix().Replace(clean, "").Trim();
        string noVersion = VersionSuffix().Replace(noArch, "").Trim();
        list.Add(noArch); list.Add(noVersion);
        return list.Where(Usable).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<string> PublisherVariants(string publisher)
    {
        string clean = publisher.Trim();
        string bare = CompanySuffix().Replace(clean, "").Trim().TrimEnd(',', '.').Trim();
        return new[] { clean, bare }.Where(Usable).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool Usable(string name) =>
        name.Length is >= 3 and <= 120 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && name.Trim('.', ' ').Length == name.Length && !Generic.Contains(name.ToLowerInvariant());

    // Scope of apps registered under HKEY_CURRENT_USER. Any program running as the user can write those entries,
    // including InstallLocation and the display name, so they are looked for only in the user's own folders.
    public const string UserScope = "This Windows user";

    // roots: standard folders with their labels. otherApps: names, publishers and install folders of apps that are
    // still installed; anything matching or containing one of them is never offered. keyExists probes registry
    // paths (read-only). protectedPaths: folders that must never be offered or contain an offer (RMPCS itself).
    // userRoots: the user's own profile folders (AppData). For a per-user app (UserScope) only roots inside these are
    // searched, so a per-user uninstall entry can never point the elevated app at Program Files, ProgramData or Windows.
    public static LeftoverScan Scan(InstalledApp app, IEnumerable<(string Root, string Label)> roots, IReadOnlyCollection<InstalledApp> otherApps,
        Func<string, bool> keyExists, IEnumerable<string> protectedPaths, CancellationToken cancel, IReadOnlyCollection<string>? userRoots = null)
    {
        var names = NameVariants(app.Name); var publishers = PublisherVariants(app.Publisher);
        var taken = new HashSet<string>(otherApps.SelectMany(a => NameVariants(a.Name).Concat(PublisherVariants(a.Publisher))), StringComparer.OrdinalIgnoreCase);
        var otherLocations = otherApps.Select(a => a.Location).Where(l => l.Length > 3 && Path.IsPathFullyQualified(l)).Select(l => Path.TrimEndingDirectorySeparator(l)).ToArray();
        var guarded = protectedPaths.Where(p => p.Length > 3).Select(p => Path.TrimEndingDirectorySeparator(p)).ToArray();
        var rootList = roots.Where(r => r.Root.Length > 3 && Path.IsPathFullyQualified(r.Root)).Select(r => (Root: Path.TrimEndingDirectorySeparator(r.Root), r.Label)).ToArray();
        if (app.Scope == UserScope)
        {
            var own = (userRoots ?? Array.Empty<string>()).Where(u => u.Length > 3 && Path.IsPathFullyQualified(u)).Select(u => Path.TrimEndingDirectorySeparator(u)).ToArray();
            rootList = rootList.Where(r => own.Any(u => r.Root.Equals(u, StringComparison.OrdinalIgnoreCase) || SafeFileScope.Inside(r.Root, u))).ToArray();
        }
        var rows = new List<(Leftover, string, (int, long, long))>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Consider(string path, string root, string label, string note)
        {
            cancel.ThrowIfCancellationRequested();
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (!seen.Add(path) || !Directory.Exists(path)) return;
            if (path.Equals(root, StringComparison.OrdinalIgnoreCase) || !SafeFileScope.Inside(path, root)) return;
            string leaf = Path.GetFileName(path);
            if (!Usable(leaf) || taken.Contains(leaf)) return;
            if (otherLocations.Any(o => o.Equals(path, StringComparison.OrdinalIgnoreCase) || SafeFileScope.Inside(o, path) || SafeFileScope.Inside(path, o))) return;
            if (guarded.Any(g => g.Equals(path, StringComparison.OrdinalIgnoreCase) || SafeFileScope.Inside(g, path) || SafeFileScope.Inside(path, g))) return;
            try { SafeFileScope.NoLinks(path); } catch (Exception ex) when (SafeFileScope.FileError(ex)) { return; }
            var print = Measure(path, cancel);
            if (print is null) return;
            rows.Add((new Leftover(Guid.NewGuid().ToString("N"), path, "Folder", label, print.Value.Bytes, print.Value.Files, true, note), root, print.Value));
        }

        // The reported install folder, when it sits inside a standard location and nothing else uses it.
        if (app.Location.Length > 3 && Path.IsPathFullyQualified(app.Location))
            foreach (var (root, label) in rootList)
                if (SafeFileScope.Inside(Path.TrimEndingDirectorySeparator(app.Location), root)) { Consider(app.Location, root, label, "Reported install folder"); break; }

        foreach (var (root, label) in rootList)
            foreach (string name in names.Where(n => !taken.Contains(n)))
            {
                Consider(Path.Combine(root, name), root, label, "Named after the app");
                foreach (string publisher in publishers) Consider(Path.Combine(root, publisher, name), root, label, "Named after the app, in its publisher's folder");
            }

        // Registry keys: listed for review only.
        var hives = new[] { (@"HKEY_CURRENT_USER\Software", "Registry (you)"), (@"HKEY_LOCAL_MACHINE\SOFTWARE", "Registry (all users)"), (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node", "Registry (all users, 32-bit)") };
        foreach (var (hive, label) in hives)
            foreach (string name in names.Where(n => !taken.Contains(n)))
                foreach (string key in publishers.Select(p => $@"{hive}\{p}\{name}").Prepend($@"{hive}\{name}"))
                    if (seen.Add(key) && keyExists(key))
                        rows.Add((new Leftover(Guid.NewGuid().ToString("N"), key, "Registry key", label, 0, 0, false, "Review only; RMPCS doesn't delete registry keys"), "", default));
        return new LeftoverScan(app.Name, rows);
    }

    private static (int Files, long Bytes, long Latest)? Measure(string path, CancellationToken cancel)
    {
        int files = 0; long bytes = 0, latest = Directory.GetLastWriteTimeUtc(path).Ticks;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint, ReturnSpecialDirectories = false };
        try
        {
            foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
            {
                if (++files > MaximumFiles) return null;
                if ((files & 1023) == 0) cancel.ThrowIfCancellationRequested();
                if (info is FileInfo file) bytes += file.Length;
                latest = Math.Max(latest, info.LastWriteTimeUtc.Ticks);
            }
        }
        catch (Exception ex) when (SafeFileScope.FileError(ex)) { return null; }
        return (files, bytes, latest);
    }

    public EmptyFolderRemoval Remove(IEnumerable<string> ids, Func<string, bool> recycle, CancellationToken cancel)
    {
        int recycled = 0, skipped = 0;
        foreach (string id in ids.Distinct(StringComparer.Ordinal))
        {
            if (cancel.IsCancellationRequested) return new(recycled, skipped, true);
            if (!found.Remove(id, out var row) || !row.Entry.Removable) { skipped++; continue; }
            try
            {
                SafeFileScope.NoLinks(row.Entry.Path);
                if (!Directory.Exists(row.Entry.Path) || !SafeFileScope.Inside(row.Entry.Path, row.Root) || Measure(row.Entry.Path, cancel) != row.Print) { skipped++; continue; }
                if (recycle(row.Entry.Path)) recycled++; else skipped++;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
        }
        return new(recycled, skipped, false);
    }

    [GeneratedRegex(@"\s*\((x64|x86|64-bit|32-bit|64 bit|32 bit|remove only|user)\)\s*$", RegexOptions.IgnoreCase)] private static partial Regex ArchitectureSuffix();
    [GeneratedRegex(@"\s+v?\d+(\.\d+)+[a-z0-9.\-]*$", RegexOptions.IgnoreCase)] private static partial Regex VersionSuffix();
    [GeneratedRegex(@"[,\s]+(inc\.?|incorporated|corp\.?|corporation|llc|ltd\.?|limited|gmbh|co\.?|s\.a\.|b\.v\.|pty ltd)$", RegexOptions.IgnoreCase)] private static partial Regex CompanySuffix();
}
