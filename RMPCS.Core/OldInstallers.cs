using System.Text.RegularExpressions;

namespace RMPCS.Core;

// v1.0.1 Downloads tidy-up: installers in the top level of Downloads, unchanged for 30 days, whose app is already
// installed. Matching uses the installer's product name when it has one, else its file name, against installed app
// names. Nothing is selected; selected files are checked again and moved to the Recycle Bin. Subfolders are not
// searched, so apps unpacked and run from Downloads are never listed.
public sealed record OldInstaller(string Id, string Path, long Bytes, DateTime ChangedUtc, string App, string How);

public sealed partial class OldInstallerScan
{
    public static readonly string[] Extensions = [".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle"];
    public const int AgeDays = 30, MaximumFiles = 100_000, MaximumResults = 500, MinimumKey = 4;
    private static readonly HashSet<string> Noise = new(StringComparer.Ordinal)
    { "setup", "installer", "install", "x64", "x86", "amd64", "arm64", "win64", "win32", "win", "windows", "64bit", "32bit", "bit", "user", "full", "offline", "online", "web", "latest", "release", "stable", "update", "en", "us", "enus", "msi", "exe", "the", "for" };
    private static readonly HashSet<string> GenericProducts = new(StringComparer.Ordinal)
    { "windowsoperatingsystem", "microsoftwindowsoperatingsystem", "setup", "installer", "installshield", "nullsoftinstallsystem", "innosetup", "wixtoolset", "setupfactory", "advancedinstaller" };
    private const FileAttributes Skip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline | (FileAttributes)0x400000 | (FileAttributes)0x40000;
    private readonly Dictionary<string, OldInstaller> found = new(StringComparer.Ordinal);
    private readonly string root;
    public IReadOnlyList<OldInstaller> Entries { get; }
    public int Installers { get; }

    private OldInstallerScan(string root, IReadOnlyList<OldInstaller> entries, int installers)
    {
        this.root = root; foreach (var e in entries) found[e.Id] = e; Entries = entries; Installers = installers;
    }

    public static string Key(string text) => new(text.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());

    [GeneratedRegex(@"[A-Z]?[a-z]+|[A-Z]+(?![a-z])|\d+")] private static partial Regex Words();
    // "VSCodeUserSetup-x64-1.95.3" -> "vscode"; "steam_installer" -> "steam"; version numbers and noise words are dropped.
    public static string FileKey(string fileName)
    {
        string stem = System.IO.Path.GetFileNameWithoutExtension(fileName);
        var words = Words().Matches(stem).Select(m => m.Value.ToLowerInvariant()).Where(w => w.Length > 1 && !Noise.Contains(w) && !w.All(char.IsAsciiDigit)).Take(3);
        return string.Concat(words);
    }

    public static IReadOnlyList<(string Name, string Key)> AppKeys(IEnumerable<InstalledApp> apps)
    {
        var keys = new List<(string, string)>();
        foreach (var app in apps)
        {
            string name = StartupInventory.Clean(app.Name, 120), key = Key(name);
            if (key.Length >= MinimumKey) keys.Add((name, key));
            string publisher = Key(app.Publisher.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
            if (publisher.Length >= 3 && key.StartsWith(publisher, StringComparison.Ordinal) && key.Length - publisher.Length >= MinimumKey) keys.Add((name, key[publisher.Length..]));
        }
        return keys;
    }

    public static (string App, string How)? Match(string fileName, string? productName, IReadOnlyList<(string Name, string Key)> apps)
    {
        // The installer's name may carry a version or "setup" after the app's name, but nothing else: "palworldsavetools"
        // is not "Palworld". A file-name match that fits several different apps ("epic") is too vague to offer.
        (string, string)? Find(string key, string how, bool unique)
        {
            if (key.Length < MinimumKey) return null;
            bool Extra(string rest) => rest.Length == 0 || rest.All(char.IsAsciiDigit) || Noise.Contains(rest);
            var hits = apps.Where(a => a.Key.StartsWith(key, StringComparison.Ordinal) || (key.StartsWith(a.Key, StringComparison.Ordinal) && Extra(key[a.Key.Length..]))).OrderByDescending(a => a.Key.Length).ToArray();
            if (hits.Length == 0 || (unique && hits.Select(h => h.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)) return null;
            return (hits[0].Name, how);
        }
        string product = Key(productName ?? "");
        bool generic = GenericProducts.Contains(product) || product.StartsWith("7zip", StringComparison.Ordinal) || product.StartsWith("winrar", StringComparison.Ordinal) || product.Contains("sfx", StringComparison.Ordinal);
        return (product.Length > 0 && !generic ? Find(product, "product name", false) : null) ?? Find(FileKey(fileName), "file name", true);
    }

    public static OldInstallerScan Scan(string downloads, IEnumerable<InstalledApp> installed, Func<string, string?> productName, DateTime nowUtc, CancellationToken cancel)
    {
        var apps = AppKeys(installed); var rows = new List<OldInstaller>(); int installers = 0, seen = 0;
        string folder = System.IO.Path.TrimEndingDirectorySeparator(downloads);
        SafeFileScope.NoLinks(folder);
        var options = new EnumerationOptions { RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = Skip };
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
        {
            if (++seen > MaximumFiles) break;
            if ((seen & 1023) == 0) cancel.ThrowIfCancellationRequested();
            if (!Extensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase)) continue;
            long length; DateTime changed;
            try { length = file.Length; changed = file.LastWriteTimeUtc; } catch (Exception ex) when (SafeFileScope.FileError(ex)) { continue; }
            if (nowUtc - changed < TimeSpan.FromDays(AgeDays)) continue;
            installers++;
            string? product = null;
            try { product = productName(file.FullName); } catch (Exception ex) when (SafeFileScope.FileError(ex) || ex is FormatException) { }
            if (Match(file.Name, product, apps) is { } hit) rows.Add(new(Guid.NewGuid().ToString("N"), file.FullName, length, changed, hit.App, hit.How));
        }
        cancel.ThrowIfCancellationRequested();
        return new(folder, rows.OrderByDescending(r => r.Bytes).Take(MaximumResults).ToArray(), installers);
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
                if (!string.Equals(System.IO.Path.GetDirectoryName(row.Path), root, StringComparison.OrdinalIgnoreCase) || !LargeFileScan.Unchanged(row.Path, root, row.Bytes, row.ChangedUtc)) { skipped++; continue; }
                if (recycle(row.Path)) recycled++; else skipped++;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { skipped++; }
        }
        return new(recycled, skipped, false);
    }
}
