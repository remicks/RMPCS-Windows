using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

internal static class HealthScanner
{
    // appUpdates/appUpdatesCheckedUtc come from the Installed apps list the user already checked this session;
    // the scan itself never runs WinGet.
    public static async Task<string> ScanAsync(int? appUpdates = null, DateTime? appUpdatesCheckedUtc = null, string? historyFile = null)
    {
        var text = new StringBuilder($"Rusty's PC Toolkit health snapshot - {DateTimeOffset.Now:O}\n\n");
        text.AppendLine(await GlanceAsync(appUpdates, appUpdatesCheckedUtc, historyFile));
        text.AppendLine("DETAILS");
        try
        {
            if (!GetSystemTimes(out var idle0, out var kernel0, out var user0)) throw new IOException("CPU counters unavailable.");
            await Task.Delay(600);
            if (!GetSystemTimes(out var idle1, out var kernel1, out var user1)) throw new IOException("CPU counters unavailable.");
            ulong total = kernel1 + user1 - kernel0 - user0, idle = idle1 - idle0;
            if (total == 0) throw new IOException("CPU counters did not advance during this sample.");
            double cpu = total > 0 ? Math.Clamp(100d * (1d - (double)idle / total), 0, 100) : 0;
            text.AppendLine($"CPU: {cpu:N1}% over a short sample; {Environment.ProcessorCount} logical processors.");
            text.AppendLine(HealthRules.CpuAdvice(cpu));
        }
        catch (Exception ex) { text.AppendLine("CPU check unavailable: " + ex.Message); }
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory))
        {
            text.AppendLine($"\nRAM: {memory.Load}% used; {memory.AvailablePhysical / 1073741824d:N1} GB available of {memory.TotalPhysical / 1073741824d:N1} GB.");
            text.AppendLine(HealthRules.MemoryAdvice(memory.Load));
        }
        else text.AppendLine("RAM check unavailable.");
        text.AppendLine($"\nUptime: {TimeSpan.FromMilliseconds(Environment.TickCount64):d\\d\\ hh\\h\\ mm\\m}");
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            try
            {
                if (!drive.IsReady) continue;
                if (drive.TotalSize <= 0) throw new IOException("Drive capacity unavailable.");
                text.AppendLine($"\n{drive.Name}: {drive.AvailableFreeSpace / 1073741824d:N1} GB free / {drive.TotalSize / 1073741824d:N1} GB ({100d * drive.AvailableFreeSpace / drive.TotalSize:N1}% free).");
                text.AppendLine(HealthRules.StorageAdvice(drive.AvailableFreeSpace, drive.TotalSize));
            }
            catch (Exception ex) { text.AppendLine("Drive check unavailable: " + ex.Message); }
        }
        text.AppendLine("\nRESTART INDICATORS (common indicators; not an exhaustive test)");
        try
        {
            var flags = new List<string>();
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var servicing = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending");
            using var updates = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");
            using var session = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager");
            if (servicing is not null) flags.Add("Windows servicing requests a restart.");
            if (updates is not null) flags.Add("Windows Update requests a restart.");
            if (session?.GetValue("PendingFileRenameOperations") is string[] { Length: > 0 }) flags.Add("Pending file operations detected; a restart may be needed.");
            text.AppendLine(flags.Count > 0 ? string.Join('\n', flags) : "No common restart indicators found.");
        }
        catch (Exception ex) { text.AppendLine("Restart check unavailable: " + ex.Message); }
        text.AppendLine("\nRECENT RECORDED FAILURES (up to 10 per log, last 7 days)");
        await Task.Run(() =>
        {
            foreach (string name in new[] { "System", "Application" })
            {
                try
                {
                    string ids = name == "System" ? "(EventID=41 or EventID=6008 or EventID=1001)" : "(EventID=1000 or EventID=1001)";
                    var query = new EventLogQuery(name, PathType.LogName, $"*[System[{ids} and TimeCreated[timediff(@SystemTime) <= 604800000]]]") { ReverseDirection = true };
                    using var reader = new EventLogReader(query);
                    int count = 0;
                    for (; count < 10; count++)
                    {
                        using var record = reader.ReadEvent(TimeSpan.FromSeconds(2));
                        if (record is null) break;
                        text.AppendLine($"{name}: {record.TimeCreated:g} | {record.ProviderName} | event {record.Id}");
                    }
                    if (count == 0) text.AppendLine($"{name}: no matching records found.");
                }
                catch (Exception ex) { text.AppendLine(name + " log unavailable: " + ex.Message); }
            }
        });
        text.AppendLine("\nRecorded failures are clues, not a diagnosis. This scan makes no settings changes, performs no repairs, and does not assess physical disk health. Export the displayed report if you want to keep it.");
        return text.ToString();
    }
    // Each reader runs off the UI thread; a reader that does not answer in time is reported as "timed out".
    private static async Task<(T? Value, string? Error)> Within<T>(Func<T> read, int seconds)
    {
        try { return (await Task.Run(read).WaitAsync(TimeSpan.FromSeconds(seconds)), null); }
        catch (TimeoutException) { return (default, "timed out"); }
        catch (Exception ex) { return (default, ex.Message); }
    }

    // The findings behind the most recent At a glance text, for the Overview page's next-step buttons.
    internal static IReadOnlyList<HealthFinding> LastFindings { get; private set; } = [];

    private static async Task<string> GlanceAsync(int? appUpdates, DateTime? appUpdatesCheckedUtc, string? historyFile)
    {
        var findings = new List<HealthFinding>();
        var restartTask = Within(() => SystemHistoryReader.ReadRestart(true), 30);
        var driveTask = Within(() => DriveHealthReader.Read(true).Drives, 30); // counters feed the verdict and the drive trend
        var crashTask = Within(() => SystemHistoryReader.CollectCrashes(7), 45);
        var startupTask = Within(() => (int?)StartupInventoryReader.Read(false).Items.Count(i => i.State == "On"), 30);
        var antivirusTask = Within(ProtectionReader.ReadAntivirus, 20);
        var encryptionTask = Within(ProtectionReader.ReadEncryption, 20);
        var batteryTask = Within(ProtectionReader.ReadBatteries, 15);
        var (restart, restartError) = await restartTask;
        if (restart is null)
        {
            // The Windows Update history query is the slow part; fall back to the registry-only restart check.
            var (quick, quickError) = await Within(() => SystemHistoryReader.ReadRestart(false), 10);
            if (quick is not null) { restart = quick with { HistoryError = restartError }; restartError = null; }
            else restartError = quickError;
        }
        var (drives, driveError) = await driveTask;
        var (crashes, _) = await crashTask;
        var (startup, startupError) = await startupTask;
        var volumes = new List<VolumeSpace>(); string? spaceError = null;
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            try { if (drive.IsReady && drive.TotalSize > 0) volumes.Add(new(drive.Name, drive.AvailableFreeSpace, drive.TotalSize)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { spaceError = ex.Message; }
        }
        findings.AddRange(HealthSummary.Restart(restart, restartError, DateTime.UtcNow));
        findings.AddRange(HealthSummary.Drives(drives?.Select(d => (d.Name, DriveHealth.Verdict(d))).ToList(), driveError));
        findings.AddRange(HealthSummary.Space(volumes, spaceError));
        findings.AddRange(HealthSummary.Crashes(crashes.Events, 7, crashes.Warnings is { Count: > 0 }));
        findings.AddRange(HealthSummary.Startup(startup, startupError));
        var (antivirus, antivirusError) = await antivirusTask;
        findings.AddRange(SecurityChecks.Antivirus(antivirus.Defender, antivirus.Products, antivirusError ?? antivirus.Error));
        var (encryption, encryptionError) = await encryptionTask;
        findings.AddRange(SecurityChecks.Encryption(encryption, Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\", encryptionError));
        findings.AddRange(SecurityChecks.Battery((await batteryTask).Value));
        findings.AddRange(HealthSummary.AppUpdates(appUpdates, appUpdatesCheckedUtc, DateTime.UtcNow));
        if (historyFile is not null) findings.AddRange(await Task.Run(() => Remember(historyFile, HealthHistory.Snapshot(DateTime.UtcNow, volumes, drives, crashes.Warnings is { Count: > 0 } ? null : crashes.Events))));
        LastFindings = findings.AsReadOnly();
        return HealthSummary.Format(findings);
    }

    // Saves this check's snapshot (atomic write) and compares it with the one from about a week earlier.
    private static IReadOnlyList<HealthFinding> Remember(string file, HealthSnapshot snapshot)
    {
        try
        {
            string folder = Path.GetDirectoryName(file)!; Directory.CreateDirectory(folder); SessionLog.CheckPath(folder);
            var state = HealthHistory.Parse(File.Exists(file) ? File.ReadAllText(file) : null);
            var findings = HealthHistory.Compare(HealthHistory.Baseline(state, snapshot.AtUtc), snapshot).ToArray();
            string temp = file + ".tmp"; File.WriteAllText(temp, HealthHistory.Format(HealthHistory.Add(state, snapshot))); File.Move(temp, file, true);
            return findings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return [new(HealthHistory.TrendsArea, HealthLevel.Info, "Check history could not be saved: " + StartupInventory.Clean(ex.Message, 120))]; }
    }

    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus
    { public uint Length, Load; public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtended; }
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
}
