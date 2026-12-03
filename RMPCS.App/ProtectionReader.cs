using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.7 read-only readers: Microsoft Defender and Security Center antivirus status, drive encryption, battery
// capacity, Windows' drive optimization log and Wi-Fi link details. Nothing here changes a setting.
internal static class ProtectionReader
{
    private static void Query(string space, string query, Action<object> visit)
    {
        object? locator = null, service = null;
        try
        {
            locator = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("76A64158-CB41-11D1-8B02-00600806D9B6"), true)!);
            service = ((dynamic)locator!).ConnectServer(".", space);
            TemperatureProbe.Rows(service, query, visit, flags: 0);
        }
        finally { TemperatureProbe.Release(service); TemperatureProbe.Release(locator); }
    }
    private static string Text(object row, string name) => Convert.ToString(TemperatureProbe.Get(row, name), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    private static long? Long(object row, string name)
    {
        try { return TemperatureProbe.Get(row, name) is IConvertible c and not string ? c.ToInt64(System.Globalization.CultureInfo.InvariantCulture) : long.TryParse(Text(row, name), out long v) ? v : null; }
        catch (Exception ex) when (ex is OverflowException or FormatException or InvalidCastException) { return null; }
    }
    private static bool? Bool(object row, string name) => TemperatureProbe.Get(row, name) is bool b ? b : null;

    internal static (DefenderStatus? Defender, IReadOnlyList<AntivirusProduct> Products, string? Error) ReadAntivirus()
    {
        DefenderStatus? defender = null; var products = new List<AntivirusProduct>(); string? error = null;
        try
        {
            Query(@"root\Microsoft\Windows\Defender", "SELECT AMRunningMode, AntivirusEnabled, RealTimeProtectionEnabled, AntivirusSignatureAge, QuickScanAge, FullScanAge, IsTamperProtected FROM MSFT_MpComputerStatus", row =>
                defender ??= new(StartupInventory.Clean(Text(row, "AMRunningMode"), 40), Bool(row, "AntivirusEnabled"), Bool(row, "RealTimeProtectionEnabled"),
                    Long(row, "AntivirusSignatureAge"), Long(row, "QuickScanAge"), Long(row, "FullScanAge"), Bool(row, "IsTamperProtected")));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { error = ex.Message; }
        try
        {
            Query(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct", row =>
            { if (products.Count < 16 && Long(row, "productState") is long state and >= 0 and <= int.MaxValue) products.Add(new(Text(row, "displayName"), (int)state)); });
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { error ??= ex.Message; } // Security Center exists on client Windows only.
        return (defender, products, defender is null && products.Count == 0 ? error : null);
    }

    internal static IReadOnlyList<VolumeEncryption> ReadEncryption()
    {
        var volumes = new List<VolumeEncryption>();
        try
        {
            Query(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT DriveLetter, ProtectionStatus, ConversionStatus FROM Win32_EncryptableVolume", row =>
            { if (volumes.Count < 64 && Text(row, "DriveLetter") is { Length: > 0 } letter) volumes.Add(new(letter, (int)(Long(row, "ProtectionStatus") ?? 2), (int)(Long(row, "ConversionStatus") ?? -1))); });
        }
        catch (COMException ex) when ((uint)ex.HResult is 0x8004100E or 0x80041010) { } // namespace or class missing: the edition has no drive encryption
        return volumes;
    }

    internal static IReadOnlyList<BatteryHealth> ReadBatteries()
    {
        var design = new Dictionary<string, long>(); var full = new Dictionary<string, long>(); var cycles = new Dictionary<string, long>();
        void Read(string cls, string property, Dictionary<string, long> into)
        {
            try { Query(@"root\wmi", $"SELECT InstanceName, {property} FROM {cls}", row => { if (into.Count < 8 && Long(row, property) is long v and > 0) into[Text(row, "InstanceName")] = v; }); }
            catch (COMException) { } // desktops have no battery classes
        }
        Read("BatteryStaticData", "DesignedCapacity", design);
        if (design.Count == 0) return [];
        Read("BatteryFullChargedCapacity", "FullChargedCapacity", full);
        Read("BatteryCycleCount", "CycleCount", cycles);
        return design.Where(d => full.ContainsKey(d.Key)).Select(d => new BatteryHealth(d.Value, full[d.Key], cycles.TryGetValue(d.Key, out long c) && c < 100_000 ? (int)c : null)).ToArray();
    }

    internal static (IReadOnlyList<OptimizationRecord> Records, string? Error) ReadOptimizations()
    {
        var records = new List<OptimizationRecord>();
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(OptimizationHistory.Channel, PathType.LogName, OptimizationHistory.Filter) { ReverseDirection = true });
            for (int i = 0; i < OptimizationHistory.MaximumEvents; i++)
            {
                using var record = reader.ReadEvent(TimeSpan.FromSeconds(2));
                if (record is null) break;
                if (record.TimeCreated is not DateTime at) continue;
                var values = record.Properties.Take(2).Select(p => Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "").ToArray();
                if (OptimizationHistory.Parse(at.ToUniversalTime(), values) is OptimizationRecord parsed) records.Add(parsed);
            }
            return (records, null);
        }
        catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or InvalidOperationException) { return (records, ex.Message); }
    }

    internal static IReadOnlyList<WifiInfo> ReadWifi()
    {
        var adapters = new List<(Guid Id, string Description, bool Connected)>();
        if (WlanOpenHandle(2, IntPtr.Zero, out _, out var handle) != 0) return []; // WLAN service not running: no Wi-Fi hardware turned on
        var result = new List<WifiInfo>();
        try
        {
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out var list) != 0) return [];
            try
            {
                int count = Math.Min(Marshal.ReadInt32(list), 8);
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = list + 8 + i * 532;
                    var id = Marshal.PtrToStructure<Guid>(item);
                    adapters.Add((id, Marshal.PtrToStringUni(item + 16, 256).TrimEnd('\0'), Marshal.ReadInt32(item + 528) == 1));
                }
            }
            finally { WlanFreeMemory(list); }
            var drivers = DriverDates();
            foreach (var (id, description, connected) in adapters)
            {
                drivers.TryGetValue(description, out var driver);
                if (!connected) { result.Add(new(description, false, null, null, null, null, null, null, driver.Date, driver.Version)); continue; }
                Guid guid = id; int? signal = null, phy = null, channel = null, rssi = null; long? rx = null, tx = null; string? withheld = null;
                int status = WlanQueryInterface(handle, ref guid, 7, IntPtr.Zero, out int size, out var data, IntPtr.Zero);
                if (status == 0)
                {
                    try { if (size >= 588) { phy = Marshal.ReadInt32(data + 568); signal = Math.Clamp(Marshal.ReadInt32(data + 576), 0, 100); rx = (uint)Marshal.ReadInt32(data + 580) / 1000; tx = (uint)Marshal.ReadInt32(data + 584) / 1000; } }
                    finally { WlanFreeMemory(data); }
                }
                else if (status == 5) withheld = "Windows withholds connection details from desktop apps while location access is off (Settings > Privacy & security > Location > Let desktop apps access your location).";
                if (WlanQueryInterface(handle, ref guid, 8, IntPtr.Zero, out size, out data, IntPtr.Zero) == 0) { try { if (size >= 4) channel = Marshal.ReadInt32(data); } finally { WlanFreeMemory(data); } }
                if (WlanQueryInterface(handle, ref guid, 0x10000102, IntPtr.Zero, out size, out data, IntPtr.Zero) == 0) { try { if (size >= 4 && Marshal.ReadInt32(data) is int r and < 0 and > -120) rssi = r; } finally { WlanFreeMemory(data); } }
                result.Add(new(description, true, signal, rssi, rx, tx, channel is > 0 and < 256 ? channel : null, phy, driver.Date, driver.Version, withheld));
            }
        }
        finally { WlanCloseHandle(handle, IntPtr.Zero); }
        return result;
    }

    private static Dictionary<string, (DateTime? Date, string? Version)> DriverDates()
    {
        var drivers = new Dictionary<string, (DateTime?, string?)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            Query(@"root\cimv2", "SELECT Description, DriverDate, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass = 'NET'", row =>
            { if (drivers.Count < 64 && Text(row, "Description") is { Length: > 0 } name) drivers.TryAdd(name, (RestorePointList.ParseTime(Text(row, "DriverDate")), Text(row, "DriverVersion"))); });
        }
        catch (COMException) { }
        return drivers;
    }

    [DllImport("wlanapi.dll")] private static extern int WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr handle);
    [DllImport("wlanapi.dll")] private static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] private static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] private static extern int WlanQueryInterface(IntPtr handle, ref Guid interfaceGuid, int opCode, IntPtr reserved, out int dataSize, out IntPtr data, IntPtr opCodeValueType);
    [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(IntPtr memory);
}
