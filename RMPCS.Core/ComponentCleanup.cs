using System.Globalization;
using System.Text.RegularExpressions;

namespace RMPCS.Core;

// v0.15.2 Windows component cleanup: fixed Windows commands only.
// - Component store: DISM /StartComponentCleanup. Never /ResetBase, so installed updates can still be uninstalled.
// - Delivery Optimization cache: Windows' own Delete-DeliveryOptimizationCache cmdlet.
// - Old update downloads: files older than 10 days in SoftwareDistribution\Download, through the
//   handle-checked TempCleaner (locked, linked and newer files are skipped; folders stay).
// Manual only, never scheduled, and refused while Windows is waiting for a restart or servicing is busy.
public sealed record ComponentChoice(bool ComponentStore, bool DeliveryCache, bool UpdateDownloads)
{
    public bool IsEmpty => !ComponentStore && !DeliveryCache && !UpdateDownloads;
}

public sealed record ComponentStoreReport(string? ActualSize, string? Reclaimable, int? ReclaimablePackages, bool? Recommended)
{
    public bool Parsed => ReclaimablePackages is not null || Recommended is not null;
}

public static partial class ComponentCleanup
{
    public const int DownloadAgeDays = 10;
    public static readonly string[] AnalyzeArguments = ["/Online", "/Cleanup-Image", "/AnalyzeComponentStore"];
    public static readonly string[] CleanupArguments = ["/Online", "/Cleanup-Image", "/StartComponentCleanup"];
    public const string DeliveryCacheSizeScript = "(DeliveryOptimization\\Get-DeliveryOptimizationPerfSnap -WarningAction SilentlyContinue).CacheSizeBytes";
    public const string DeliveryCacheDeleteScript = "DeliveryOptimization\\Delete-DeliveryOptimizationCache -Force";

    public static string? Blocked(RestartStatus status) =>
        status.RepairBlockingRestart ? "Windows is waiting for a restart to finish installing updates or system changes. Restart first, then run component cleanup." :
        status.ServicingBusy ? "Windows servicing work is queued or in progress. Wait for it to finish (a restart may be needed) before component cleanup." : null;

    // DISM prints English labels on English Windows; other languages fall back to showing the raw output in the activity log.
    public static ComponentStoreReport Parse(string output)
    {
        string? Value(string label) => LabelLine().Matches(output).Where(m => m.Groups[1].Value.Trim().Equals(label, StringComparison.OrdinalIgnoreCase)).Select(m => m.Groups[2].Value.Trim()).FirstOrDefault();
        int? packages = int.TryParse(Value("Number of Reclaimable Packages"), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
        bool? recommended = Value("Component Store Cleanup Recommended")?.ToLowerInvariant() switch { "yes" => true, "no" => false, _ => null };
        return new(Value("Actual Size of Component Store"), Value("Backups and Disabled Features"), packages, recommended);
    }

    public static string Describe(ComponentStoreReport report, long? deliveryBytes, CleanupPreview? downloads)
    {
        var lines = new List<string>();
        if (report.Parsed)
        {
            lines.Add("Component store: " + (report.Recommended switch { true => "cleanup recommended by Windows", false => "Windows does not recommend cleanup right now", _ => "recommendation not reported" })
                + (report.ReclaimablePackages is int p ? $"; {p} reclaimable package{(p == 1 ? "" : "s")}" : "") + ".");
            if (report.ActualSize is not null) lines.Add($"  Actual size {report.ActualSize}" + (report.Reclaimable is not null ? $"; backups and disabled features {report.Reclaimable} (only part of this is removable)." : "."));
        }
        else lines.Add("Component store: DISM's analysis is shown in the activity log (its summary could not be read in this Windows language).");
        lines.Add("Delivery Optimization cache: " + (deliveryBytes is long b ? DiskUsage.Size(b) : "size not reported") + ".");
        lines.Add(downloads is null ? "Old update downloads: could not be checked." : $"Old update downloads (older than {DownloadAgeDays} days): {downloads.Files.Count:N0} files, {DiskUsage.Size(downloads.Bytes)}" + (downloads.Skipped > 0 ? $"; {downloads.Skipped} skipped." : "."));
        return string.Join('\n', lines);
    }

    public static string Confirmation(ComponentChoice choice) => "Run Windows component cleanup?\n\n" + string.Join('\n', new[]
    {
        choice.ComponentStore ? "• Component store: DISM /Online /Cleanup-Image /StartComponentCleanup. Removes superseded Windows component versions. Installed updates can still be uninstalled (no /ResetBase). This can take 10 minutes or more and cannot be stopped once started." : null,
        choice.DeliveryCache ? "• Delivery Optimization cache: Windows' Delete-DeliveryOptimizationCache. Cached update and Store downloads are fetched again when needed." : null,
        choice.UpdateDownloads ? $"• Old update downloads: files older than {DownloadAgeDays} days in Windows\\SoftwareDistribution\\Download. Locked, linked and newer files are skipped; folders stay." : null
    }.OfType<string>()) + "\n\nNothing runs on a schedule. Windows may still ask for a restart afterward.";

    [GeneratedRegex(@"^\s*([A-Za-z][A-Za-z ]+?)\s*:\s*(.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex LabelLine();
}
