using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

internal static class InstalledAppsReader
{
    internal sealed record Result(IReadOnlyList<InstalledApp> Apps, int Skipped, int UnreadableLocations, bool Limited, string PackageNote)
    {
        internal bool Complete => InstalledAppMemory.Complete(Skipped, UnreadableLocations, Limited);
    }
    internal static async Task<Result> Read(CancellationToken cancel)
    {
        var apps = new List<InstalledApp>(); int skipped = 0, unreadableLocations = 0; bool limited = false;
        await Task.Run(() =>
        {
            foreach (var (hive, scope) in new[] { (RegistryHive.CurrentUser, LeftoverScan.UserScope), (RegistryHive.LocalMachine, "All users") })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var uninstall = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall", false);
                    if (uninstall is null) continue;
                    var names = uninstall.GetSubKeyNames(); limited |= names.Length > 2000;
                    foreach (string name in names.Take(2000))
                    {
                        cancel.ThrowIfCancellationRequested();
                        try
                        {
                            using var key = uninstall.OpenSubKey(name, false); if (key is null) continue;
                            string Value(string value) => StartupInventory.Clean(key.GetValue(value, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string, 1024);
                            string display = Value("DisplayName");
                            if (display.Length == 0 || key.GetValue("SystemComponent") is int system && system == 1 || Value("ParentKeyName").Length > 0) continue;
                            long? size = key.GetValue("EstimatedSize") is int kb && kb >= 0 ? kb * 1024L : null;
                            string date = DateOnly.TryParseExact(Value("InstallDate"), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var installed) ? installed.ToString("yyyy-MM-dd") : "Not reported";
                            apps.Add(new(display, Value("DisplayVersion"), Value("Publisher"), scope, "Desktop / " + (view == RegistryView.Registry64 ? "64-bit registry" : "32-bit registry"), Value("InstallLocation"), size, $"{hive}/{view}/{name}", date));
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { skipped++; }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { unreadableLocations++; }
            }
        }, cancel);
        string note;
        try
        {
            // Current identity only, not other users. No Win32_Product query (which can trigger MSI repair).
            var result = await ReadOnlyProcess.PowerShell("ConvertTo-Json -Compress -InputObject @(Appx\\Get-AppxPackage -ErrorAction Stop | Where-Object { -not $_.IsFramework -and -not $_.IsResourcePackage } | Select-Object -First 2001 Name,@{Name='Version';Expression={$_.Version.ToString()}},Publisher,InstallLocation,PackageFullName)", cancel);
            if (result.ExitCode != 0) throw new IOException("Packaged-app inventory is unavailable. " + StartupInventory.Clean(result.Error, 600));
            using var document = JsonDocument.Parse(result.Output);
            var elements = document.RootElement.ValueKind == JsonValueKind.Array ? document.RootElement.EnumerateArray().ToArray() : document.RootElement.ValueKind == JsonValueKind.Object ? [document.RootElement] : throw new JsonException("Unexpected package inventory shape.");
            limited |= elements.Length > 2000;
            foreach (var element in elements.Take(2000))
            {
                cancel.ThrowIfCancellationRequested();
                string Text(string key) => element.TryGetProperty(key, out var value) ? StartupInventory.Clean(value.ToString(), 1024) : "";
                if (element.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(Text("PackageFullName")) || string.IsNullOrWhiteSpace(Text("Name"))) { skipped++; continue; }
                apps.Add(new(Text("Name"), Text("Version"), Text("Publisher"), "This Windows user", "Packaged app (MSIX / Store)", Text("InstallLocation"), null, Text("PackageFullName")));
            }
            note = "Packaged apps cover this Windows identity; framework/resource packages are excluded.";
        }
        catch (Exception ex) when (ex is IOException or JsonException or System.ComponentModel.Win32Exception) { unreadableLocations++; note = "Packaged apps could not be read. Desktop entries are still shown. " + ex.Message; }
        return new(apps.DistinctBy(a => a.Identity).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray(), skipped, unreadableLocations, limited, note);
    }
}
