using System.Collections;
using System.Runtime.InteropServices;
using RMPCS.Core;

namespace RMPCS.App;

// #5 drive health: Windows Storage Management API (root\Microsoft\Windows\Storage). Read-only queries;
// no device handles, SMART commands or drivers. Run off the UI thread with a timeout by the caller.
internal static class DriveHealthReader
{
    internal static (IReadOnlyList<DriveHealthInfo> Drives, bool Counters) Read(bool includeCounters)
    {
        var drives = new List<DriveHealthInfo>(); var objectIds = new List<string>(); bool counters = false; object? locator = null, service = null;
        try
        {
            locator = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("76A64158-CB41-11D1-8B02-00600806D9B6"), true)!);
            service = ((dynamic)locator!).ConnectServer(".", @"root\Microsoft\Windows\Storage");
            TemperatureProbe.Rows(service, "SELECT ObjectId, DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus, OperationalStatus FROM MSFT_PhysicalDisk", flags: 0, visit: row =>
            {
                if (drives.Count >= 32) return;
                objectIds.Add(Text(row, "ObjectId"));
                drives.Add(new(Text(row, "DeviceId"), StartupInventory.Clean(Text(row, "FriendlyName"), 80) is { Length: > 0 } name ? name : "Unnamed drive",
                    DriveHealth.MediaName(Int(row, "MediaType") ?? 0), DriveHealth.BusName(Int(row, "BusType") ?? 0), Long(row, "Size"),
                    Int(row, "HealthStatus") ?? 5, Ints(row, "OperationalStatus")));
            });
            if (includeCounters)
            {
                try
                {
                    void Apply(object row, int? known)
                    {
                        string id = Text(row, "DeviceId"); int index = known ?? drives.FindIndex(d => d.DeviceId == id);
                        if (index < 0 || index >= drives.Count) return;
                        drives[index] = drives[index] with { WearPercent = Bounded(Int(row, "Wear"), 0, 100), TemperatureC = Bounded(Int(row, "Temperature"), 1, 150), TemperatureMaxC = Bounded(Int(row, "TemperatureMax"), 1, 150),
                            ReadErrorsTotal = Long(row, "ReadErrorsTotal"), ReadErrorsUncorrected = Long(row, "ReadErrorsUncorrected"), WriteErrorsUncorrected = Long(row, "WriteErrorsUncorrected"), PowerOnHours = Long(row, "PowerOnHours") };
                        counters = true;
                    }
                    TemperatureProbe.Rows(service, "SELECT DeviceId, Wear, Temperature, TemperatureMax, ReadErrorsTotal, ReadErrorsUncorrected, WriteErrorsUncorrected, PowerOnHours FROM MSFT_StorageReliabilityCounter", flags: 0, visit: row => Apply(row, null));
                    // Many PCs only expose the counters through each disk's association (direct enumeration returns nothing).
                    if (!counters)
                        for (int i = 0; i < drives.Count; i++)
                        {
                            if (objectIds[i] is not { Length: > 0 } objectId) continue;
                            int index = i;
                            try { TemperatureProbe.Rows(service, $"ASSOCIATORS OF {{MSFT_PhysicalDisk.ObjectId=\"{objectId.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"}} WHERE AssocClass = MSFT_PhysicalDiskToStorageReliabilityCounter", flags: 0, visit: row => Apply(row, index)); }
                            catch (COMException) { }
                        }
                }
                catch (COMException) { } // Counters need administrator rights and driver support; basic health still shows.
            }
            return (drives, counters);
        }
        finally { TemperatureProbe.Release(service); TemperatureProbe.Release(locator); }
    }
    private static int? Bounded(int? value, int minimum, int maximum) => value is int v && v >= minimum && v <= maximum ? v : null;
    private static string Text(object row, string name) => Convert.ToString(TemperatureProbe.Get(row, name)) ?? "";
    private static long? Long(object row, string name) => TemperatureProbe.Get(row, name) switch { null => null, string s => long.TryParse(s, out long v) && v >= 0 ? v : null, IConvertible c => Positive(c), _ => null };
    private static long? Positive(IConvertible value) { try { long v = value.ToInt64(null); return v >= 0 ? v : null; } catch (Exception ex) when (ex is OverflowException or FormatException or InvalidCastException) { return null; } }
    private static int? Int(object row, string name) => Long(row, name) is long v && v <= int.MaxValue ? (int)v : null;
    private static IReadOnlyList<int> Ints(object row, string name) =>
        TemperatureProbe.Get(row, name) is IEnumerable values and not string ? values.Cast<object>().Take(8).Select(v => v is IConvertible c ? Positive(c) : null).Where(v => v is >= 0 and <= ushort.MaxValue).Select(v => (int)v!.Value).ToArray() : [];
}
