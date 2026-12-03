using System.Text;

namespace RMPCS.Core;

// v0.15.7 Wi-Fi details, read-only: signal, link rates, channel and band, Wi-Fi standard and driver date for each
// wireless adapter, with plain advice. The network name is deliberately not shown or stored.
public sealed record WifiInfo(string Adapter, bool Connected, int? SignalPercent, int? RssiDbm, long? ReceiveMbps, long? TransmitMbps, int? Channel, int? PhyType,
    DateTime? DriverDate, string? DriverVersion, string? Withheld = null);

public static class WifiReport
{
    public const int WeakSignal = 40, WeakRssi = -75, OldDriverYears = 2;

    public static string Standard(int? phy) => phy switch
    {
        4 => "802.11a", 5 => "802.11b", 6 => "802.11g", 7 => "Wi-Fi 4 (802.11n)", 8 => "Wi-Fi 5 (802.11ac)",
        10 => "Wi-Fi 6/6E (802.11ax)", 11 => "Wi-Fi 7 (802.11be)", _ => "unknown standard",
    };

    // Channel numbers repeat between 5 GHz and 6 GHz, so newer standards on those numbers are reported as either.
    public static string Band(int? channel, int? phy) => channel switch
    {
        null or <= 0 => "unknown band",
        <= 14 => "2.4 GHz",
        <= 177 when phy is null or < 10 => "5 GHz",
        <= 233 => "5 GHz or 6 GHz",
        _ => "unknown band",
    };

    public static string Describe(IReadOnlyList<WifiInfo> adapters, DateTime nowUtc)
    {
        if (adapters.Count == 0) return "No Wi-Fi adapter is turned on. Wired connections don't need this check.";
        var text = new StringBuilder();
        foreach (var a in adapters)
        {
            string adapter = StartupInventory.Clean(a.Adapter, 80) is { Length: > 0 } name ? name : "Wi-Fi adapter";
            string driver = a.DriverDate is DateTime date ? $"driver {date:d}" + (a.DriverVersion is { Length: > 0 } v ? $" (version {StartupInventory.Clean(v, 40)})" : "") : "driver date not reported";
            text.AppendLine($"{adapter}: {(a.Connected ? "connected" : "not connected")}; {driver}.");
            if (a.Withheld is { Length: > 0 } withheld) text.AppendLine("  " + withheld);
            if (a.Connected && a.Withheld is null)
            {
                string signal = a.SignalPercent is int s ? $"{s}%" : "not reported";
                text.AppendLine($"  Signal {signal}{(a.RssiDbm is int rssi ? $" ({rssi} dBm)" : "")} · {Standard(a.PhyType)} · channel {(a.Channel is int c ? c.ToString() : "unknown")}, {Band(a.Channel, a.PhyType)}"
                    + (a.ReceiveMbps is long rx ? $" · link {rx} Mbps down" + (a.TransmitMbps is long tx ? $" / {tx} Mbps up" : "") : ""));
                if (a.SignalPercent < WeakSignal || a.RssiDbm < WeakRssi) text.AppendLine("  Weak signal: moving closer to the router, or away from walls, metal and appliances, usually helps more than changing settings.");
                if (Band(a.Channel, a.PhyType) == "2.4 GHz") text.AppendLine("  Connected on 2.4 GHz, which reaches farther but is slower and busier. If your router also offers 5 GHz and you're near it, that network is usually faster.");
            }
            if (a.DriverDate is DateTime d && nowUtc - d > TimeSpan.FromDays(365.25 * OldDriverYears)) text.AppendLine($"  The driver is from {d:yyyy}; the PC or adapter maker may have a newer one that fixes connection problems.");
        }
        text.Append("Link rates are the speed negotiated with the router, not your internet speed. Run network tests above to check the connection itself.");
        return text.ToString();
    }
}
