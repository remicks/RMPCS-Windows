using System.Collections;

namespace RMPCS.Core;

// RMPCS runs elevated, and its scheduled tasks start it elevated without a UAC prompt, using the signed-in
// user's environment (HKCU\Environment can be changed by any of that user's unelevated programs).
// The app is self-contained and switches startup hooks off, so DOTNET_ROOT and DOTNET_STARTUP_HOOKS no longer
// change what it loads. This check is defense in depth: if a variable that makes the .NET host or runtime load
// extra code (profilers, extra dependency files, runtime knobs, host trace files) is set, RMPCS refuses to keep
// running elevated instead of trusting that nothing was loaded. Variables used only by the .NET SDK or CLI are ignored.
public static class LoaderEnvironment
{
    private static readonly string[] BlockedNames = ["DOTNET_STARTUP_HOOKS", "DOTNET_ADDITIONAL_DEPS", "DOTNET_SHARED_STORE", "COR_ENABLE_PROFILING", "COR_PROFILER", "COR_PROFILER_PATH"];
    // Every runtime knob can be set with either prefix (for example COMPlus_EnableEventPipe or DOTNET_DbgMiniDumpName).
    private static readonly string[] BlockedPrefixes = ["COMPlus_", "CORECLR_", "COREHOST_", "COR_PROFILER_PATH_"];
    // DOTNET_ variables that only the SDK, CLI or tooling read. A self-contained app never consults them for loading.
    private static readonly string[] HarmlessDotnetPrefixes = ["DOTNET_ROOT", "DOTNET_CLI_", "DOTNET_NOLOGO", "DOTNET_SKIP_FIRST_TIME_EXPERIENCE", "DOTNET_GENERATE_ASPNET_CERTIFICATE",
        "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH", "DOTNET_MULTILEVEL_LOOKUP", "DOTNET_NUGET_", "DOTNET_HOST_PATH", "DOTNET_WATCH", "DOTNET_TOOLS_", "DOTNET_SDK_", "DOTNET_INSTALL_DIR",
        "DOTNET_ENVIRONMENT", "DOTNET_RUNNING_IN_CONTAINER", "DOTNET_SYSTEM_GLOBALIZATION_", "DOTNET_SYSTEM_NET_", "DOTNET_ROLL_FORWARD", "DOTNET_UPGRADEASSISTANT_", "DOTNET_TRY_"];

    public static bool Blocked(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        name = name.Trim();
        if (BlockedNames.Any(n => name.Equals(n, StringComparison.OrdinalIgnoreCase))) return true;
        if (BlockedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return true;
        // Any other DOTNET_ variable can be a runtime knob (DOTNET_<setting> is read like COMPlus_<setting>).
        return name.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase) && !HarmlessDotnetPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    // Names only, sorted; values are never read into messages or logs.
    public static IReadOnlyList<string> BlockedVariables(IDictionary environment)
    {
        var names = new List<string>();
        foreach (DictionaryEntry entry in environment)
            if (entry.Key is string name && entry.Value is string value && value.Length > 0 && Blocked(name)) names.Add(name);
        return names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<string> BlockedVariables() => BlockedVariables(Environment.GetEnvironmentVariables());

    public static string Message(IReadOnlyList<string> names) =>
        "RMPCS did not start because these environment variables can make .NET load extra code into an administrator process:\n\n" +
        string.Join("\n", names) +
        "\n\nRemove them (Windows Settings > System > About > Advanced system settings > Environment Variables, or the program that set them), sign out and back in, then open RMPCS again.";
}
