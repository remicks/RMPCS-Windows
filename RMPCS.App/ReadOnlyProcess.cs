using System.Diagnostics;
using System.IO;
using System.Text;

namespace RMPCS.App;

// Fixed internal read-only commands only. Never accepts a registry command line. Cancellation,
// deadline and output overflow terminate the child tree and wait for it before releasing the UI gate.
internal static class ReadOnlyProcess
{
    internal const int MaximumCharacters = 1_000_000;
    internal sealed record Result(int ExitCode, string Output, string Error);
    internal static async Task<Result> Run(string executable, IEnumerable<string> arguments, CancellationToken cancel,
        TimeSpan timeout, IReadOnlyDictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System) };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        // Do not import user PowerShell modules or read a user profile in an administrator process.
        start.Environment["PSModulePath"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\Modules");
        if (environment is not null) foreach (var pair in environment) start.Environment[pair.Key] = pair.Value;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel); deadline.CancelAfter(timeout);
        cancel.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("The Windows reader could not start.");
        async Task<string> Read(StreamReader reader)
        {
            var text = new StringBuilder(); var buffer = new char[4096];
            int count; while ((count = await reader.ReadAsync(buffer.AsMemory(), deadline.Token)) > 0)
            {
                if (text.Length + count > MaximumCharacters) { deadline.Cancel(); throw new IOException("The reader exceeded its output limit; the report is incomplete."); }
                text.Append(buffer, 0, count);
            }
            return text.ToString();
        }
        using var stop = deadline.Token.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } });
        var output = Read(process.StandardOutput); var error = Read(process.StandardError);
        try
        {
            await Task.WhenAll(output, error, process.WaitForExitAsync(deadline.Token));
            deadline.Token.ThrowIfCancellationRequested();
            return new(process.ExitCode, await output, await error);
        }
        catch
        {
            try { if (!process.HasExited) process.Kill(true); await process.WaitForExitAsync(CancellationToken.None); } catch (InvalidOperationException) { }
            // Observe both pipes even on failure.
            try { await Task.WhenAll(output, error); } catch { }
            if (deadline.IsCancellationRequested && !cancel.IsCancellationRequested) throw new IOException("The Windows reader stopped at its time or output limit. No apps were changed.");
            throw;
        }
    }
    internal static Task<Result> PowerShell(string script, CancellationToken cancel, IReadOnlyDictionary<string, string>? environment = null) =>
        Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe"),
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); $ErrorActionPreference='Stop'; " + script], cancel, TimeSpan.FromSeconds(45), environment);
}
