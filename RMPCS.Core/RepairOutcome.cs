namespace RMPCS.Core;

// v1.0.1 plain-language repair results. DISM's exit code is reliable; System File Checker's exit code is not, so its
// own closing message is matched (English wording; other languages fall back to pointing at SFC's message in the
// log). Each explanation names the Windows log that holds the details.
public static class RepairOutcome
{
    public const string DismLog = @"%windir%\Logs\DISM\dism.log";
    public const string CbsLog = @"%windir%\Logs\CBS\CBS.log (System File Checker's lines start with [SR])";

    private static bool Has(string output, string text) => output.Contains(text, StringComparison.OrdinalIgnoreCase);

    public static string Dism(int exitCode, string output) => unchecked((uint)exitCode) switch
    {
        0 when Has(output, "No component store corruption detected") => "Repair Windows components: Windows' component store is healthy; nothing needed repairing.",
        0 when Has(output, "corruption was repaired") => "Repair Windows components: DISM found damaged Windows components and repaired them. Restart when convenient.",
        0 => "Repair Windows components: DISM finished without errors, so Windows' component store is in good shape.",
        3010 => "Repair Windows components: DISM repaired components and needs a restart to finish.",
        0x800F081F or 0x800F0906 or 0x800F0950 => $"Repair Windows components: DISM couldn't get the repair files it needed from Windows Update. Check the internet connection and that Windows Update works (Settings > Windows Update), then try again. Details: {DismLog}.",
        0x800F0907 => $"Repair Windows components: a policy on this PC stops DISM from downloading repair files from Windows Update. On a work PC, ask your IT administrator. Details: {DismLog}.",
        0x800F0922 or 0x800F0821 => $"Repair Windows components: DISM couldn't finish because Windows was busy or a pending update blocked it. Restart, then try again. Details: {DismLog}.",
        0x800706BE or 0x800706BA or 1726 or 1910 => "Repair Windows components: the Windows servicing service stopped unexpectedly. Restart, then try again.",
        0xFFFFFFFF => "Repair Windows components: DISM couldn't be started.",
        _ => $"Repair Windows components: DISM ended with code 0x{exitCode:X8}. The details are in {DismLog}.",
    };

    public static string Sfc(int exitCode, string output)
    {
        if (exitCode == -1) return "Check Windows system files: System File Checker couldn't be started.";
        if (Has(output, "did not find any integrity violations")) return "Check Windows system files: no damaged system files were found.";
        if (Has(output, "found corrupt files and successfully repaired them")) return $"Check Windows system files: System File Checker found damaged system files and repaired them. Restart to make sure the repaired files are in use. Details: {CbsLog}.";
        if (Has(output, "found corrupt files but was unable to fix some of them")) return $"Check Windows system files: some damaged system files couldn't be repaired. Run Repair Windows components (DISM) first, restart, then check system files again. Details: {CbsLog}.";
        if (Has(output, "system repair pending")) return "Check Windows system files: a repair is waiting for a restart. Restart, then check again.";
        if (Has(output, "could not perform the requested operation") || Has(output, "could not start the repair service")) return "Check Windows system files: System File Checker couldn't run its check. Restart and try again.";
        return exitCode == 0
            ? $"Check Windows system files: System File Checker finished. Its own message in the log above says whether anything was repaired. Details: {CbsLog}."
            : $"Check Windows system files: System File Checker ended with code {exitCode}. Details: {CbsLog}.";
    }
}
