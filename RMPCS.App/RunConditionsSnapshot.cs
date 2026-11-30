using System.IO;
using RMPCS.Core;

namespace RMPCS.App;

// #10: temp-file totals and Windows drive health recorded around a maintenance run. Read-only and
// bounded (file-listing limits and a 20-second overall timeout); any part that fails reads as "not available".
internal static class RunConditionsSnapshot
{
    internal static async Task<RunConditions> CaptureAsync(CancellationToken cancel)
    {
        try { return await Task.Run(() => Capture(cancel), cancel).WaitAsync(TimeSpan.FromSeconds(20), cancel); }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) { return new(null, null, false, []); }
    }
    private static RunConditions Capture(CancellationToken cancel)
    {
        int? files = 0; long? bytes = 0; bool limited = false;
        foreach (string folder in new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!Directory.Exists(folder)) continue;
                var listed = FileInventory.Scan(folder, false, cancel);
                files += listed.Files.Count; bytes += listed.Entries?.Sum(e => e.Length) ?? 0; limited |= listed.Limited;
            }
            catch (Exception ex) when (SafeFileScope.FileError(ex)) { files = null; bytes = null; }
        }
        IReadOnlyList<(string, string)> drives = [];
        try { drives = DriveHealthReader.Read(false).Drives.Select(d => (d.Name, DriveHealth.Verdict(d))).ToArray(); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException or ArgumentException) { }
        return new(files, bytes, limited, drives);
    }
}
