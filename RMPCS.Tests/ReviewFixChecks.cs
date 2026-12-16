using System.Collections;
using RMPCS.Core;

// Fixes from the 1.0.10 code review: loader environment refusal for the elevated app and the error handler's
// fatal/recoverable triage.
internal static class ReviewFixChecks
{
    internal static void Run(Action<bool, string> check)
    {
        check(LoaderEnvironment.Blocked("DOTNET_STARTUP_HOOKS") && LoaderEnvironment.Blocked("dotnet_additional_deps") && LoaderEnvironment.Blocked("DOTNET_SHARED_STORE"), "startup hooks and extra dependency files are refused");
        check(LoaderEnvironment.Blocked("COMPlus_EnableDiagnostics") && LoaderEnvironment.Blocked("DOTNET_gcServer") && LoaderEnvironment.Blocked("CORECLR_PROFILER_PATH") && LoaderEnvironment.Blocked("COR_PROFILER") && LoaderEnvironment.Blocked("COREHOST_TRACEFILE"), "runtime knobs, profilers and host trace files are refused");
        check(!LoaderEnvironment.Blocked("DOTNET_ROOT") && !LoaderEnvironment.Blocked("DOTNET_CLI_TELEMETRY_OPTOUT") && !LoaderEnvironment.Blocked("DOTNET_NOLOGO") && !LoaderEnvironment.Blocked("PATH") && !LoaderEnvironment.Blocked("") && !LoaderEnvironment.Blocked("MY_DOTNET_THING"), "SDK-only and unrelated variables are allowed");
        var environment = new Hashtable { ["PATH"] = @"C:\Windows", ["DOTNET_STARTUP_HOOKS"] = @"C:\Users\x\hook.dll", ["COMPlus_ReadyToRun"] = "0", ["DOTNET_ADDITIONAL_DEPS"] = "", ["DOTNET_NOLOGO"] = "1" };
        var blocked = LoaderEnvironment.BlockedVariables(environment);
        check(blocked.SequenceEqual(["COMPlus_ReadyToRun", "DOTNET_STARTUP_HOOKS"]), "only set loader variables are reported, sorted by name");
        string message = LoaderEnvironment.Message(blocked);
        check(message.Contains("DOTNET_STARTUP_HOOKS") && !message.Contains("hook.dll"), "the refusal names variables but never shows their values");

        check(ErrorTriage.IsFatalType(new OutOfMemoryException()) && ErrorTriage.IsFatalType(new InvalidOperationException("wrapper", new TypeLoadException())), "out-of-memory and broken-type errors are fatal, also when wrapped");
        check(!ErrorTriage.IsFatalType(new InvalidOperationException()) && !ErrorTriage.IsFatalType(new IOException()), "ordinary errors are recoverable");
        var triage = new ErrorTriage(3, TimeSpan.FromMinutes(1));
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        bool burst = false;
        for (int i = 0; i < 3; i++) burst |= triage.IsFatal(new InvalidOperationException(), start.AddSeconds(i));
        check(!burst && triage.IsFatal(new InvalidOperationException(), start.AddSeconds(3)), "a fourth error within a minute is treated as a failing loop");
        var spaced = new ErrorTriage(3, TimeSpan.FromMinutes(1));
        bool spacedFatal = false;
        for (int i = 0; i < 10; i++) spacedFatal |= spaced.IsFatal(new InvalidOperationException(), start.AddMinutes(i * 2));
        check(!spacedFatal, "occasional errors far apart stay recoverable");

        // Uninstall removes the protected update-setup cache, only on a real uninstall (the MSI condition excludes
        // upgrades) and only after the "RMPCS is busy" checks, without entering linked folders.
        string? cleanupPath = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && cleanupPath is null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Installer", "TaskCleanup.ps1"))) cleanupPath = Path.Combine(dir.FullName, "Installer", "TaskCleanup.ps1");
        string cleanup = cleanupPath is null ? "" : File.ReadAllText(cleanupPath);
        int updates = cleanup.IndexOf("'RMPCS-Updates'", StringComparison.Ordinal), busy = cleanup.IndexOf("if ($busy) { throw $busy }", StringComparison.Ordinal);
        check(updates > busy && busy > 0 && cleanup.Contains("ReparsePoint") && cleanup.Contains("'verified-setups'") && cleanup.Contains("-cmatch '^RMPCS-Setup-") && !cleanup.Contains("Remove-Item"),
            "uninstall removes only RMPCS's saved update setups, after the busy checks, without following links");
    }
}
