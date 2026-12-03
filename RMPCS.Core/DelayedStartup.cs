using System.Xml.Linq;

namespace RMPCS.Core;

// v0.15.3 delayed startup for current-user Run entries. The Run value moves into RMPCS's protected startup
// backup (the same one the On/Off switch uses) and a Task Scheduler logon task starts the same program as the
// same signed-in user, with least privilege, after the chosen delay. RMPCS never starts the program itself.
// Removing the delay deletes the task and restores the original Run value from the backup.
public static class DelayedStartup
{
    public static readonly int[] Delays = [30, 60, 120];
    public const string Prefix = "DegeneratesInc.RMPCS.Delayed.";

    public static string TaskName(StartupItem item) => item.Id.Length >= 32 && item.Id.All(char.IsAsciiHexDigit) ? Prefix + item.Id[..32] : throw new ArgumentException("Invalid startup entry identity.");

    public static string DelayLabel(int seconds) => seconds % 60 == 0 ? $"{seconds / 60} minute{(seconds == 60 ? "" : "s")}" : $"{seconds} seconds";

    // Only current-user Run entries whose command starts a local .exe directly can be delayed.
    public static (string? Program, string Arguments, string? Problem) Plan(StartupItem item, Func<string, string> expand, Func<string, bool> fileExists)
    {
        if (item.Scope != "User64") return (null, "", "Only startup entries for the current Windows user can be delayed. All-user entries start for everyone who signs in.");
        string command = (item.Expand ? expand(item.Command) : item.Command).Trim();
        if (command.Length == 0 || command.Length > 2048 || command.Any(char.IsControl)) return (null, "", "This entry's command can't be delayed safely.");
        var (program, arguments) = UninstallCommand.Split(command, fileExists);
        if (program is null) return (null, "", "RMPCS can only delay entries that start an existing program file (.exe) on a local drive.");
        if (UninstallCommand.IsGeneralTool(program)) return (null, "", $"This entry starts through {Path.GetFileName(program)}, a general-purpose Windows tool, so RMPCS won't move it into a scheduled task.");
        return (program, arguments, null);
    }

    public static string TaskXml(string sid, StartupItem item, string program, string arguments, int delaySeconds)
    {
        if (!sid.StartsWith("S-1-", StringComparison.Ordinal) || sid.Any(c => !char.IsAsciiDigit(c) && c != '-' && c != 'S')) throw new ArgumentException("Invalid Windows SID.");
        if (!Delays.Contains(delaySeconds)) throw new ArgumentException("Unsupported startup delay.");
        if (!Path.IsPathFullyQualified(program)) throw new ArgumentException("An absolute program path is required.");
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        XElement E(string name, object? content) => new(ns + name, content);
        string name = StartupInventory.Clean(item.Name, 120);
        var exec = new List<XElement> { E("Command", program) };
        if (arguments.Length > 0) exec.Add(E("Arguments", arguments));
        exec.Add(E("WorkingDirectory", Path.GetDirectoryName(program)));
        return new XElement(ns + "Task", new XAttribute("version", "1.2"),
            E("RegistrationInfo", new[] { E("Author", "RMPCS"), E("Description", $"Starts '{name}' {DelayLabel(delaySeconds)} after you sign in. Moved from your Run startup entry by RMPCS; choose No delay in RMPCS Startup apps to restore the original entry.") }),
            E("Triggers", E("LogonTrigger", new[] { E("Enabled", "true"), E("UserId", sid), E("Delay", $"PT{delaySeconds}S") })),
            E("Principals", new XElement(ns + "Principal", new XAttribute("id", "Owner"), E("UserId", sid), E("LogonType", "InteractiveToken"), E("RunLevel", "LeastPrivilege"))),
            E("Settings", new[] {
                E("MultipleInstancesPolicy", "IgnoreNew"), E("DisallowStartIfOnBatteries", "false"), E("StopIfGoingOnBatteries", "false"), E("AllowHardTerminate", "false"),
                E("StartWhenAvailable", "false"), E("RunOnlyIfNetworkAvailable", "false"),
                E("IdleSettings", new[] { E("StopOnIdleEnd", "false"), E("RestartOnIdle", "false") }),
                E("AllowStartOnDemand", "false"), E("Enabled", "true"), E("Hidden", "false"), E("RunOnlyIfIdle", "false"), E("WakeToRun", "false"),
                E("ExecutionTimeLimit", "PT0S"), E("Priority", 5) }),
            new XElement(ns + "Actions", new XAttribute("Context", "Owner"), E("Exec", exec))).ToString();
    }

    // Reads back the delay of a task RMPCS wrote; anything else (edited or unexpected) reads as null.
    public static int? ParseDelay(string? xml)
    {
        if (string.IsNullOrEmpty(xml)) return null;
        try
        {
            XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            var delay = XDocument.Parse(xml).Descendants(ns + "LogonTrigger").Single().Element(ns + "Delay")?.Value;
            if (delay is null || !delay.StartsWith("PT", StringComparison.Ordinal)) return null;
            int seconds = (int)System.Xml.XmlConvert.ToTimeSpan(delay).TotalSeconds;
            return Delays.Contains(seconds) ? seconds : null;
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or InvalidOperationException or FormatException or OverflowException) { return null; }
    }

    public static string Confirmation(StartupItem item, string program, string arguments, int delaySeconds) =>
        $"Start '{item.Name}' {DelayLabel(delaySeconds)} after you sign in?\n\nProgram: {program}" + (arguments.Length > 0 ? $"\nArguments: {arguments}" : "") +
        "\n\nRMPCS moves this Run entry into its protected startup backup and creates a Task Scheduler task that starts the same program as you, with normal (not administrator) rights, after the delay. Nothing is started now. Choose No delay later to restore the original entry.";
}
