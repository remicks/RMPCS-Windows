using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace RMPCS.Core;

// v0.15.3 read-only driver inventory and backup. The list comes from Windows' own PnP Utility
// (pnputil /enum-drivers /format xml), which lists the third-party driver packages in the driver store.
// RMPCS never installs, removes or changes a driver. The backup asks pnputil to copy every third-party
// package (/export-driver *) into a new folder the user chose; reinstalling from it is done in Device Manager.
public sealed record DriverPackage(string PublishedName, string OriginalName, string Provider, string ClassName, string Version, DateTime? Date, string Signer, bool OlderCopy);

public static class DriverInventory
{
    public const int MaximumPackages = 5000;
    public static readonly string[] ListArguments = ["/enum-drivers", "/format", "xml"];

    // Returns null when the text is not pnputil's XML (older Windows versions without /format support).
    public static IReadOnlyList<DriverPackage>? Parse(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml)) return null;
        int start = xml.IndexOf("<?xml", StringComparison.Ordinal);
        if (start < 0) start = xml.IndexOf("<PnpUtil", StringComparison.Ordinal);
        if (start < 0) return null;
        XDocument document;
        try { document = XDocument.Load(XmlReader.Create(new StringReader(xml[start..]), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })); }
        catch (XmlException) { return null; }
        if (document.Root?.Name.LocalName != "PnpUtil") return null;
        var raw = new List<(string Published, string Original, string Provider, string Class, string Version, DateTime? Date, string Signer)>();
        foreach (var driver in document.Root.Elements("Driver").Take(MaximumPackages))
        {
            string Text(string name) => StartupInventory.Clean(driver.Element(name)?.Value ?? "", 200);
            string published = StartupInventory.Clean(driver.Attribute("DriverName")?.Value ?? "", 80);
            if (published.Length == 0) continue;
            var (date, version) = SplitVersion(Text("DriverVersion"));
            raw.Add((published, Text("OriginalName"), Text("ProviderName"), Text("ClassName"), version, date, Text("SignerName")));
        }
        // An "older copy" is a package with the same original .inf and provider as a newer one. Windows keeps
        // these for rollback and some may still be in use, so they are only labelled, never removed.
        var newest = raw.GroupBy(d => (d.Original.ToLowerInvariant(), d.Provider.ToLowerInvariant()))
            .ToDictionary(g => g.Key, g => g.Max(d => (VersionKey(d.Version), d.Date ?? DateTime.MinValue)));
        return raw.Select(d => new DriverPackage(d.Published, d.Original, d.Provider, d.Class, d.Version, d.Date, d.Signer,
                d.Original.Length > 0 && (VersionKey(d.Version), d.Date ?? DateTime.MinValue).CompareTo(newest[(d.Original.ToLowerInvariant(), d.Provider.ToLowerInvariant())]) < 0))
            .OrderBy(d => d.ClassName, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Provider, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.OriginalName, StringComparer.OrdinalIgnoreCase).ThenByDescending(d => VersionKey(d.Version))
            .ToArray();
    }

    // pnputil writes "MM/dd/yyyy 1.2.3.4" regardless of display language.
    public static (DateTime? Date, string Version) SplitVersion(string text)
    {
        int space = text.IndexOf(' ');
        if (space > 0 && DateTime.TryParseExact(text[..space], "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return (date, text[(space + 1)..].Trim());
        return (null, text.Trim());
    }

    public static Version VersionKey(string version) => System.Version.TryParse(version, out var parsed) ? parsed : new Version(0, 0);

    public static string Summary(IReadOnlyList<DriverPackage> drivers)
    {
        int older = drivers.Count(d => d.OlderCopy);
        return $"{drivers.Count} third-party driver package{(drivers.Count == 1 ? "" : "s")} in the driver store, from {drivers.Select(d => d.Provider).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count()} providers."
            + (older > 0 ? $" {older} {(older == 1 ? "is an older copy" : "are older copies")} of a newer package; Windows keeps these for rollback and RMPCS leaves them alone." : "")
            + " Drivers built into Windows are not listed and don't need a backup.";
    }

    public static string BackupFolderName(DateTime local) => "RMPCS driver backup " + local.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture);

    public static string[] ExportArguments(string target)
    {
        if (!Path.IsPathFullyQualified(target) || target.Any(c => char.IsControl(c) || c == '"')) throw new ArgumentException("Invalid backup folder.");
        return ["/export-driver", "*", target];
    }

    public static string BackupConfirmation(string target, int packages) =>
        $"Back up {(packages > 0 ? packages.ToString(CultureInfo.CurrentCulture) + " " : "")}third-party driver packages?\n\nWindows' PnP Utility copies them into a new folder:\n{target}\n\nNothing is installed, removed or changed. Expect roughly a few hundred megabytes, depending on your graphics and audio drivers. To reinstall a driver later, use Device Manager > Update driver > Browse my computer and pick this folder.";
}
