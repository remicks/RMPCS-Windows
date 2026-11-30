using System.Text;

namespace RMPCS.Core;

// Windows-reported physical disk health (Storage Management API). Read-only; values a drive does not
// report stay null and are shown as "not reported" rather than guessed.
public sealed record DriveHealthInfo(string DeviceId, string Name, string Media, string Bus, long? SizeBytes, int HealthStatus, IReadOnlyList<int> Operational,
    int? WearPercent = null, int? TemperatureC = null, int? TemperatureMaxC = null, long? ReadErrorsTotal = null, long? ReadErrorsUncorrected = null,
    long? WriteErrorsUncorrected = null, long? PowerOnHours = null);

public static class DriveHealth
{
    public static string MediaName(int value) => value switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "Unspecified media" };
    public static string BusName(int value) => value switch { 1 => "SCSI", 3 => "ATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 11 => "SATA", 12 => "SD", 13 => "MMC", 15 => "File-backed virtual", 16 => "Storage Spaces", 17 => "NVMe", _ => "Other bus" };
    public static string StatusName(int value) => value switch { 0 => "Healthy", 1 => "Warning", 2 => "Unhealthy", _ => "Unknown" };
    private static string OperationalName(int value) => value switch
    {
        2 => "OK", 3 => "Degraded", 5 => "Predictive failure", 6 => "Error", 7 => "Non-recoverable error", 10 => "Stopped", 11 => "In service", 13 => "Lost communication",
        0xD002 => "Removing", 0xD004 => "Transient error", 0xD00A => "Failed media", 0xD010 => "Not usable", _ => "Status " + value
    };
    // Plain-language summary. "Needs attention" only for Windows-reported failures or uncorrected errors.
    public static string Verdict(DriveHealthInfo d)
    {
        bool failing = d.HealthStatus == 2 || d.Operational.Any(o => o is 5 or 6 or 7 or 0xD00A or 0xD010) || d.ReadErrorsUncorrected > 0 || d.WriteErrorsUncorrected > 0;
        if (failing) return "Needs attention";
        int hot = d.Media == "HDD" ? 55 : 70;
        if (d.HealthStatus == 1 || d.WearPercent >= 80 || d.TemperatureC >= hot || d.Operational.Any(o => o is 3 or 13 or 0xD004)) return "Watch";
        return d.HealthStatus == 0 ? "Healthy" : "Unknown";
    }
    public static string Describe(IReadOnlyList<DriveHealthInfo> drives, bool countersAvailable)
    {
        if (drives.Count == 0) return "Windows reported no physical drives.";
        var text = new StringBuilder();
        foreach (var d in drives.OrderBy(d => d.DeviceId, StringComparer.Ordinal))
        {
            text.AppendLine($"{d.Name} — {Verdict(d)}");
            text.AppendLine($"  {d.Media} · {d.Bus}{(d.SizeBytes is long size ? $" · {size / 1e9:N0} GB" : "")} · Windows health: {StatusName(d.HealthStatus)} · State: {(d.Operational.Count == 0 ? "not reported" : string.Join(", ", d.Operational.Select(OperationalName)))}");
            string Value<T>(T? value, string unit = "") where T : struct => value is null ? "not reported" : $"{value}{unit}";
            if (d.WearPercent is null && d.TemperatureC is null && d.TemperatureMaxC is null && d.PowerOnHours is null && d.ReadErrorsTotal is null && d.ReadErrorsUncorrected is null && d.WriteErrorsUncorrected is null)
                text.AppendLine("  Wear, temperature, error and powered-on counters: not reported.");
            else
            {
                text.AppendLine($"  Wear used: {Value(d.WearPercent, "%")} · Temperature: {Value(d.TemperatureC, " °C")} (highest recorded {Value(d.TemperatureMaxC, " °C")}) · Powered on: {(d.PowerOnHours is long h ? $"{h:N0} hours" : "not reported")}");
                text.AppendLine($"  Read errors: {Value(d.ReadErrorsTotal)} total, {Value(d.ReadErrorsUncorrected)} uncorrected · Uncorrected write errors: {Value(d.WriteErrorsUncorrected)}");
            }
            text.AppendLine();
        }
        if (!countersAvailable) text.AppendLine("Detailed counters (wear, temperature, errors) were not available from Windows for this session.");
        text.Append("Values come from Windows and each drive's own reporting; many drives leave some counters blank. \"Watch\" means high wear, heat or a Windows warning; \"Needs attention\" means Windows reports a failure or uncorrected errors. Back up important files before acting on any warning.");
        return text.ToString();
    }
}
