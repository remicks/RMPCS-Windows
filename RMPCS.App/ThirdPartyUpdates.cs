using System.IO;
using RMPCS.Core;

namespace RMPCS.App;

internal static class ThirdPartyUpdates
{
    internal static readonly string[] ReportArguments = ["list", "--upgrade-available", "--source", "winget", "--disable-interactivity"];
    internal sealed record Report(string Text, string Output);
    internal static async Task<Report> Read(CancellationToken cancel)
    {
        // Never search PATH or execute the writable per-user WindowsApps alias while elevated.
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        if (!Directory.Exists(root)) throw new IOException("Windows App Installer / WinGet is not available. Install or update App Installer through Microsoft Store, then retry.");
        SensorComponents.AssertProtected(root);
        var candidates = Directory.EnumerateDirectories(root, "Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe")
            .Take(32).Select(path => (Path: path, Version: Version.TryParse(Path.GetFileName(path).Split('_')[1], out var v) ? v : new Version()))
            .OrderByDescending(c => c.Version);
        foreach (var candidate in candidates)
        {
            cancel.ThrowIfCancellationRequested(); string executable = Path.Combine(candidate.Path, "winget.exe"); if (!File.Exists(executable)) continue;
            SensorComponents.AssertProtected(candidate.Path); SensorComponents.AssertProtected(executable);
            using var held = new FileStream(executable, FileMode.Open, FileAccess.Read, FileShare.Read);
            var result = await ReadOnlyProcess.Run(executable, ReportArguments, cancel, TimeSpan.FromSeconds(90));
            return new($"Checked {DateTime.Now:g}. WinGet {candidate.Version}; configured source: winget.\n\n" +
                result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error) +
                $"\nWinGet exit code: {result.ExitCode}.\n" +
                "This is WinGet's report, not an independent security or version assessment. Checking downloaded or updated nothing. An empty/failed report does not mean every app is current. Unmatched apps, unknown versions and pinned packages may be omitted. " +
                "If source agreements or App Installer setup are needed, complete them in your normal Windows session and retry. RMPCS does not accept agreements automatically.",
                // Only a report WinGet finished is passed on: a failed, refused or timed-out check says nothing about
                // which apps were updated. WinGet's "nothing found" exit code counts only with its own empty-report message.
                result.ExitCode == 0 || WingetReport.EmptyReport(result.ExitCode, result.Output) ? result.Output : "");
        }
        throw new IOException("A protected x64 Microsoft App Installer copy of WinGet was not found. User aliases and other executables are not run.");
    }
}
