using System.Text;

namespace RMPCS.Core;

// #6 pending restart and Windows Update status, from standard read-only locations.
public sealed record RestartStatus(bool ServicingRestart, bool UpdateRestart, bool FileRenames, bool ServicingBusy, TimeSpan Uptime,
    DateTime? LastUpdateInstalled = null, string? LastUpdateTitle = null, int? LastUpdateResult = null, string? HistoryError = null,
    bool ServicingStateKnown = true, bool FileRenameStateKnown = true)
{
    // File renames alone are common (installers, drivers) and are not treated as a Windows servicing restart.
    public bool RepairBlockingRestart => ServicingRestart || UpdateRestart;
}

public static class RestartReport
{
    public static string ResultName(int? code) => code switch { 0 => "not started", 1 => "in progress", 2 => "succeeded", 3 => "succeeded with errors", 4 => "failed", 5 => "cancelled", _ => "unknown" };
    public static string Format(RestartStatus s, DateTime now)
    {
        var text = new StringBuilder();
        text.AppendLine(s.RepairBlockingRestart ? "Restart needed: Windows is waiting for a restart to finish installing updates or system changes." :
            !s.ServicingStateKnown ? "Windows servicing or update restart status could not be verified." :
            s.ServicingBusy ? "Windows servicing work is queued or in progress." :
            s.FileRenames ? "No Windows update restart is pending. Some files are queued to be replaced at the next restart (common after installing apps or drivers)." :
            !s.FileRenameStateKnown ? "No Windows update restart is pending; queued file replacement status could not be read." :
            "No restart is pending.");
        if (!s.ServicingStateKnown) text.AppendLine("Some Windows servicing or Windows Update signals are unavailable. Repair and component cleanup are blocked until they can be checked.");
        if (s.ServicingRestart) text.AppendLine("  • Windows servicing (component store) has a restart pending.");
        if (s.UpdateRestart) text.AppendLine("  • Windows Update reports a restart is required.");
        if (s.FileRenames && s.RepairBlockingRestart) text.AppendLine("  • Files are also queued to be replaced at the next restart.");
        if (s.ServicingBusy) text.AppendLine("Windows servicing work is queued or in progress. Avoid running DISM or SFC until it finishes and the PC has restarted.");
        text.AppendLine($"Time since Windows started: {(int)s.Uptime.TotalDays}d {s.Uptime.Hours}h {s.Uptime.Minutes}m.");
        if (s.LastUpdateInstalled is DateTime when)
        {
            var age = now - when;
            text.AppendLine($"Most recent Windows Update installation: {when.ToLocalTime():g} ({(age.TotalDays >= 1 ? $"{(int)age.TotalDays} days ago" : "today")}), {ResultName(s.LastUpdateResult)}.");
            if (!string.IsNullOrWhiteSpace(s.LastUpdateTitle)) text.AppendLine("  " + StartupInventory.Clean(s.LastUpdateTitle, 160));
            if (age.TotalDays > 45) text.AppendLine("No update has installed in over 45 days. Open Windows Update in Settings to check.");
        }
        else text.AppendLine("Windows Update history: " + (s.HistoryError is null ? "no installations recorded." : "not available (" + s.HistoryError + ")."));
        if (s.RepairBlockingRestart) text.AppendLine("Restart before running DISM or SFC repairs; pending servicing changes can make them fail or report misleading results.");
        text.Append("Read only: RMPCS does not restart Windows or start updates from here.");
        return text.ToString();
    }
}

// #8 crash and blue-screen details: local event-log properties (app and module names, stop codes) only.
public sealed record CrashEvent(DateTime At, string Kind, string Name, string Detail);

public static class CrashHistory
{
    private static readonly Dictionary<uint, string> StopCodes = new()
    {
        [0x0A] = "IRQL_NOT_LESS_OR_EQUAL", [0x19] = "BAD_POOL_HEADER", [0x1A] = "MEMORY_MANAGEMENT", [0x1E] = "KMODE_EXCEPTION_NOT_HANDLED",
        [0x3B] = "SYSTEM_SERVICE_EXCEPTION", [0x50] = "PAGE_FAULT_IN_NONPAGED_AREA", [0x7E] = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED",
        [0x9F] = "DRIVER_POWER_STATE_FAILURE", [0xC2] = "BAD_POOL_CALLER", [0xD1] = "DRIVER_IRQL_NOT_LESS_OR_EQUAL", [0xEF] = "CRITICAL_PROCESS_DIED",
        [0x101] = "CLOCK_WATCHDOG_TIMEOUT", [0x109] = "CRITICAL_STRUCTURE_CORRUPTION", [0x116] = "VIDEO_TDR_FAILURE", [0x124] = "WHEA_UNCORRECTABLE_ERROR",
        [0x133] = "DPC_WATCHDOG_VIOLATION", [0x139] = "KERNEL_SECURITY_CHECK_FAILURE", [0x154] = "UNEXPECTED_STORE_EXCEPTION",
    };
    // v1.0.7: what each common stop code usually points to, in plain language. A starting point, not a diagnosis.
    private static readonly Dictionary<uint, string> Meanings = new()
    {
        [0x0A] = "A driver used memory it wasn't allowed to. Usually a faulty or outdated driver; update recently changed drivers first.",
        [0x19] = "Windows' memory pool was damaged, usually by a driver. Update drivers; if it repeats, test the RAM with Windows Memory Diagnostic.",
        [0x1A] = "A memory management error. Often faulty RAM or an overclock; run Windows Memory Diagnostic and remove any memory overclock.",
        [0x1E] = "A driver hit an error Windows couldn't handle. Update the driver named in the crash dump, or recently installed drivers.",
        [0x3B] = "A system call failed, often in a graphics, antivirus or other driver. Update the graphics driver and security software.",
        [0x50] = "Windows read memory that wasn't there. Common causes are faulty RAM, a bad driver or antivirus; check RAM and update drivers.",
        [0x7E] = "A system thread hit an unhandled error, usually in a driver. Update drivers, starting with recently installed ones.",
        [0x9F] = "A driver didn't respond when the PC slept, woke or changed power state. Update chipset, graphics, Wi-Fi and USB drivers.",
        [0xC2] = "A driver made a bad memory request. Update or remove recently installed drivers and security software.",
        [0xD1] = "A driver accessed memory at the wrong time. Very often a network, Wi-Fi or graphics driver; update those first.",
        [0xEF] = "A process Windows needs stopped. Run Repair Windows components (DISM) and Check Windows system files (SFC) in Clean up & repair.",
        [0x101] = "A CPU core stopped responding. Often an overclock, overheating or a BIOS issue; remove overclocks and check temperatures and BIOS updates.",
        [0x109] = "Windows detected that its core code or data was changed. Often a faulty driver, RAM, or software that patches Windows; check RAM and remove such tools.",
        [0x116] = "The graphics driver stopped responding and couldn't recover. Install the current graphics driver from the GPU or PC maker; check GPU temperatures.",
        [0x124] = "The hardware reported an error it couldn't fix (CPU, memory or motherboard). Check temperatures, remove overclocks and check for BIOS updates.",
        [0x133] = "A driver took too long to respond. Often a storage (SSD or chipset) or graphics driver; update the SSD firmware, chipset and graphics drivers.",
        [0x139] = "Windows found damaged internal data, usually from a driver or memory. Update drivers, run SFC and test the RAM.",
        [0x154] = "A storage error while reading memory that was compressed or paged. Check drive health in Drive care and update storage drivers.",
    };
    public static string? StopMeaning(string? stopCode)
    {
        string first = (stopCode ?? "").Trim().Split(' ')[0];
        return first.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && uint.TryParse(first[2..], System.Globalization.NumberStyles.HexNumber, null, out uint code) && Meanings.TryGetValue(code, out var meaning) ? meaning : null;
    }
    // Accepts "0x0000009f (0x...)" (WER BugCheck event) or a plain number (Kernel-Power event 41).
    public static string StopCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "unknown stop code";
        string first = raw.Trim().Split(' ', '(')[0];
        bool parsed = first.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? uint.TryParse(first[2..], System.Globalization.NumberStyles.HexNumber, null, out uint code)
            : uint.TryParse(first, out code);
        if (!parsed || code == 0) return "unknown stop code";
        return $"0x{code:X8}" + (StopCodes.TryGetValue(code, out var name) ? " " + name : "");
    }
    public static string Format(IReadOnlyList<CrashEvent> events, IReadOnlyList<(string Name, DateTime At, long Bytes)> dumps, int days, IReadOnlyList<string> warnings)
    {
        var text = new StringBuilder($"CRASH DETAILS — last {(days == 1 ? "24 hours" : days + " days")}\n");
        void Section(string kind, string title, bool showDetail)
        {
            var rows = events.Where(e => e.Kind == kind).OrderByDescending(e => e.At).ToArray();
            text.AppendLine($"{title}: {rows.Length}");
            foreach (var group in rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenByDescending(g => g.First().At).Take(8))
            {
                string common = showDetail ? group.GroupBy(r => r.Detail, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).First().Key : "";
                text.AppendLine($"  • {group.Key} ×{group.Count()} — latest {group.First().At.ToLocalTime():g}{(common.Length > 0 ? " — " + common : "")}");
                if (kind == "bluescreen" && StopMeaning(group.Key) is string meaning) text.AppendLine("    What it usually means: " + meaning);
            }
        }
        Section("bluescreen", "Blue screens (stop errors)", false);
        Section("shutdown", "Unexpected shutdowns or restarts", false);
        Section("crash", "App crashes (most common faulting module shown)", true);
        Section("hang", "Apps that stopped responding", false);
        text.Append(CrashPatterns.Format(events));
        text.AppendLine($"Crash dump files: {(dumps.Count == 0 ? "none found" : string.Join("; ", dumps.OrderByDescending(d => d.At).Take(5).Select(d => $"{d.Name} ({d.At.ToLocalTime():g}, {d.Bytes / 1048576d:N1} MiB)")))}");
        foreach (string warning in warnings) text.AppendLine("Note: " + warning);
        text.Append("Only app and module names, stop codes and times are read; no event message text or dump contents. Repeated crashes in the same module usually point to that program or driver. Stop codes are a starting point, not a diagnosis.");
        return text.ToString();
    }
}
