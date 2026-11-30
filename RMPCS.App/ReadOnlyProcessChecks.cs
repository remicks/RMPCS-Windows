using System.IO;

namespace RMPCS.App;
internal static class ReadOnlyProcessChecks
{
    internal static async Task<string> Run()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new InvalidDataException(message); checks++; }
        var echo = await ReadOnlyProcess.PowerShell("'fixture output'", default);
        Check(echo.ExitCode == 0 && echo.Output.Trim() == "fixture output", "Fixed read command returns bounded output");
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        try { await ReadOnlyProcess.PowerShell("throw 'must not run'", cancelled.Token); throw new InvalidDataException("Pre-cancelled process was launched"); }
        catch (OperationCanceledException) { checks++; }
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try { await ReadOnlyProcess.Run(powershell, ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 30"], default, TimeSpan.FromMilliseconds(500)); throw new InvalidDataException("Reader ignored its deadline"); }
        catch (IOException) { Check(clock.Elapsed < TimeSpan.FromSeconds(10), "Deadline actually terminates the child rather than leaving background work running"); }
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        try { await ReadOnlyProcess.Run(powershell, ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 30"], stop.Token, TimeSpan.FromMinutes(1)); throw new InvalidDataException("Reader ignored cancellation"); }
        catch (OperationCanceledException) { checks++; }
        try { await ReadOnlyProcess.PowerShell("[Console]::Write(('x'*1000001))", default); throw new InvalidDataException("Reader ignored output bound"); }
        catch (IOException) { checks++; }
        Check(ThirdPartyUpdates.ReportArguments.SequenceEqual(new[] { "list", "--upgrade-available", "--source", "winget", "--disable-interactivity" }), "Update report command contains no installer or agreement-acceptance arguments");
        return $"{checks} read-only reader checks passed (fixed fixture command, pre-cancel, real deadline termination, cancellation, output bound and report-only WinGet arguments).";
    }
}
