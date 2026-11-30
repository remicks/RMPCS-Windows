namespace RMPCS.Core;

public sealed record InstalledApp(string Name, string Version, string Publisher, string Scope, string Source,
    string Location, long? EstimatedBytes, string Identity, string InstallDate = "Not reported")
{
    public string Size => EstimatedBytes is long bytes ? DiskUsage.Size(bytes) + " (reported)" : "Not reported";
    public bool Matches(string query) => new[] { Name, Publisher, Version, Scope, Source, Location }
        .Any(value => value.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
}

public static class StartupExplanation
{
    // Resolve only an explicit local executable, never guess PATH, a file association, or the
    // ambiguous executable prefix in an unquoted command containing spaces. Arguments never run.
    public static string? Executable(string command)
    {
        string text = Environment.ExpandEnvironmentVariables(command.Trim());
        string target;
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1); if (end < 0) return null;
            target = text[1..end];
        }
        else target = text.Split([' ', '\t'], 2)[0];
        if (target.Length < 7 || !char.IsAsciiLetter(target[0]) || target[1] != ':' || target[2] != '\\' ||
            target.IndexOf(':', 2) >= 0 || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || target.IndexOfAny(['"', '<', '>', '|', '*', '?']) >= 0) return null;
        return target;
    }
    public static string Describe(StartupLocationItem item) =>
        $"{item.Name}\nLocation: {item.Location}\nWindows state: {item.State}\nRecorded command: {item.Target}\n\n" +
        (item.Location.StartsWith("Scheduled task", StringComparison.Ordinal) ? "Windows invokes this task at its configured boot/sign-in trigger; conditions can delay or prevent it. " :
         item.Location.StartsWith("Startup folder", StringComparison.Ordinal) ? "Windows considers shortcuts/files in this startup folder at sign-in. " : "Windows considers this Run entry at sign-in. ") +
        "On means present/enabled here; it does not prove the program ran. Entries can provide sync, security, device or app features. RMPCS does not label unfamiliar entries unnecessary. " +
        "Turning an entry off can stop those features until you open the app or restore startup. Signature trust identifies a signer; it does not prove an app is safe or needed.\n\n" +
        (Executable(item.Target) is string path ? "Explicit executable: " + path : "Executable not resolved: the command is relative, ambiguous, truncated or not a direct executable. No PATH search or command execution is used.");
}
