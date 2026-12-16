using System.Text.RegularExpressions;

namespace RMPCS.Core;

/// <summary>A program and its arguments that RMPCS hands to the Windows desktop shell to run as the signed-in user.</summary>
public sealed record LaunchPlan(string File, string Arguments, string Folder)
{
    public string Display => "\"" + File + "\"" + (Arguments.Length > 0 ? " " + Arguments : "");
}

/// <summary>Values read from an app's uninstall registration at the moment the user asks to uninstall it.</summary>
public sealed record UninstallEntry(string KeyName, string UninstallString, bool WindowsInstaller, bool NoRemove);

// Third-party uninstallers never receive RMPCS's administrator token: the plan is only ever started
// unelevated through the desktop shell, after the user confirms the exact command shown here.
// Planning is conservative. Anything that is not a plain local uninstaller program is refused and
// the user is pointed to Windows Settings instead.
public static class UninstallCommand
{
    public const string SettingsPage = "ms-settings:appsfeatures";
    private static readonly HashSet<string> ScriptHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "powershell.exe", "pwsh.exe", "powershell_ise.exe", "wscript.exe", "cscript.exe", "mshta.exe", "rundll32.exe",
        "regsvr32.exe", "conhost.exe", "bash.exe", "wsl.exe", "explorer.exe", "reg.exe", "regedit.exe", "schtasks.exe", "sc.exe", "msiexec.exe"
    };
    // Switches that would make an uninstaller run without its own window. RMPCS never passes them.
    private static readonly HashSet<string> QuietSwitches = new(StringComparer.OrdinalIgnoreCase)
    {
        "/s", "-s", "/silent", "-silent", "--silent", "/verysilent", "-verysilent", "--verysilent", "/quiet", "-quiet", "--quiet",
        "/q", "-q", "/qn", "/qb", "/qb-", "/qn+", "/qb!", "/passive", "-passive", "--passive", "/suppressmsgboxes", "--unattended", "/unattended"
    };
    private static readonly Regex MsiexecForm = new(@"^""?(?:[A-Za-z]:\\[^""]*\\)?msiexec(?:\.exe)?""?\s+/[IiXx]\s*(\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\})\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static bool IsRmpcs(InstalledApp app) =>
        app.Name.StartsWith("RMPCS", StringComparison.OrdinalIgnoreCase) || app.Name.Contains("Rusty's PC Toolkit", StringComparison.OrdinalIgnoreCase);
    public static bool IsPackaged(InstalledApp app) => app.Source.StartsWith("Packaged", StringComparison.Ordinal);

    /// <summary>Returns a normalized "{GUID}" when the registration key name is a Windows Installer product code.</summary>
    public static string? ProductCode(string keyName) =>
        keyName.Length == 38 && Guid.TryParseExact(keyName, "B", out var code) ? code.ToString("B").ToUpperInvariant() : null;

    /// <summary>Builds the command for the app's own uninstaller, or explains why RMPCS won't start it.
    /// The entry's uninstall string must already have its environment variables expanded.</summary>
    public static (LaunchPlan? Plan, string? Problem) Plan(InstalledApp app, UninstallEntry entry, string system32, Func<string, bool> fileExists)
    {
        if (IsPackaged(app)) return (null, "Microsoft Store and other packaged apps are removed through Windows Settings > Apps > Installed apps.");
        if (IsRmpcs(app)) return (null, "RMPCS can't uninstall itself while it's running. Exit RMPCS from the tray menu, then remove it in Windows Settings > Apps > Installed apps.");
        if (entry.NoRemove) return (null, "This app's installer marks it as not removable from the installed-apps list.");
        string msiexec = Path.Combine(system32, "msiexec.exe");
        // Windows Installer products: use Windows' own uninstall command with its full interface, never the registered text.
        if (entry.WindowsInstaller && ProductCode(entry.KeyName) is string product) return (new(msiexec, "/x " + product, system32), null);
        string text = entry.UninstallString.Trim();
        if (text.Length == 0) return (null, "This app has no registered uninstall command.");
        if (text.Length > 1024 || text.Any(char.IsControl)) return (null, "This app's registered uninstall command is too long or contains control characters, so RMPCS won't run it.");
        var msi = MsiexecForm.Match(text);
        if (msi.Success) return (new(msiexec, "/x " + msi.Groups[1].Value.ToUpperInvariant(), system32), null);
        var (program, arguments) = Split(text, fileExists);
        if (program is null) return (null, "RMPCS couldn't identify one existing uninstaller program in this app's registered command, so it won't guess.");
        string name = Path.GetFileName(program);
        if (ScriptHosts.Contains(name)) return (null, $"This app registers its uninstall through {name}, a general-purpose Windows tool rather than its own uninstaller, so RMPCS won't run it.");
        if (Tokens(arguments).FirstOrDefault(t => QuietSwitches.Contains(t.Trim('"'))) is string quiet)
            return (null, $"This app's registered uninstall command includes the silent switch {quiet}. RMPCS only starts uninstallers that show their own window.");
        return (new(program, arguments, Path.GetDirectoryName(program)!), null);
    }

    /// <summary>Splits a command into an explicit existing local .exe and its arguments; never searches PATH.</summary>
    // cmd, PowerShell, rundll32, msiexec and similar general-purpose Windows tools that can run arbitrary commands.
    public static bool IsGeneralTool(string program) => ScriptHosts.Contains(Path.GetFileName(program));

    public static (string? Program, string Arguments) Split(string text, Func<string, bool> fileExists)
    {
        string? program = null; string arguments = "";
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1);
            if (end > 1) { program = text[1..end]; arguments = text[(end + 1)..].Trim(); }
        }
        else
        {
            // Like Windows itself, try the shortest prefix ending in .exe that exists.
            for (int at = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(".exe", at + 4, StringComparison.OrdinalIgnoreCase))
            {
                int stop = at + 4;
                if (stop < text.Length && !char.IsWhiteSpace(text[stop])) continue;
                if (fileExists(text[..stop])) { program = text[..stop]; arguments = text[stop..].Trim(); break; }
            }
        }
        if (program is null || !LocalExecutable(program) || !fileExists(program)) return (null, "");
        return (program, arguments);
    }

    private static bool LocalExecutable(string path)
    {
        if (path.Length < 8 || path.Length > 260 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\') return false;
        if (path.IndexOfAny(['"', '<', '>', '|', '*', '?', '/']) >= 0 || path.IndexOf(':', 2) >= 0) return false;
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
        try { return string.Equals(Path.GetFullPath(path), path, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; }
    }
    private static IEnumerable<string> Tokens(string arguments) => Regex.Matches(arguments, "\"[^\"]*\"|\\S+").Select(m => m.Value);
}

public sealed record WingetUpdate(string Name, string Id, string Installed, string Available);

// A whole "winget list --upgrade-available" report. Rows and Skipped are the first table, whose packages can be
// started from RMPCS. Listed and ListedSkipped cover every table, including packages that need explicit targeting.
// Complete is true only when WinGet printed a table or its own empty-report message, and nothing was cut off:
// an error, a timeout, an agreement prompt or unexpected text says nothing about which apps were updated.
public sealed record WingetReadout(IReadOnlyList<WingetUpdate> Rows, int Skipped, IReadOnlyList<WingetUpdate> Listed, int ListedSkipped, bool Complete);

// Reads the table printed by "winget list --upgrade-available". Rows whose package identifier can't be
// read exactly (truncated, misaligned or unexpected characters) are skipped rather than guessed.
public static class WingetReport
{
    private static readonly Regex IdPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{0,127}$", RegexOptions.CultureInvariant);
    public static bool ValidId(string id) => IdPattern.IsMatch(id);

    public static (IReadOnlyList<WingetUpdate> Rows, int Skipped) Parse(string output) { var report = Read(output); return (report.Rows, report.Skipped); }

    // WinGet's own messages for an empty report (English). Any other text without a table, including a localized
    // message, is treated as unknown: it can't show that an app was updated.
    private static readonly string[] NoUpgradeMessages = ["No installed package found matching input criteria.", "No available upgrade found.", "No applicable upgrade found."];
    public const int MaximumRows = 2000;

    public static WingetReadout Read(string output)
    {
        var lines = output.Replace("\r\n", "\n").Split('\n').Select(l => { int cr = l.LastIndexOf('\r'); return cr >= 0 ? l[(cr + 1)..] : l; }).ToArray();
        var rows = new List<WingetUpdate>(); var listed = new List<WingetUpdate>(); int skipped = 0, listedSkipped = 0, tables = 0; bool capped = false;
        for (int h = 0; h + 1 < lines.Length && !capped; h++)
        {
            string rule = lines[h + 1].Trim();
            if (rule.Length < 10 || rule.Any(c => c != '-')) continue;
            var starts = Regex.Matches(lines[h], @"\S+").Select(m => m.Index).ToArray();
            if (starts.Length < 4) continue;
            bool first = ++tables == 1; // Only the first table can be started here: later tables need explicit targeting.
            int r = h + 2;
            for (; r < lines.Length; r++)
            {
                if (listed.Count + listedSkipped >= MaximumRows) { capped = true; break; }
                string line = lines[r];
                if (line.Trim().Length == 0) break;
                if (line.Length <= starts[3]) break; // the table ends at summary text such as "3 upgrades available."
                string Column(int i) => (i + 1 < starts.Length && starts[i + 1] <= line.Length ? line[starts[i]..starts[i + 1]] : line[starts[i]..]).Trim();
                string name = Column(0), id = Column(1), installed = Column(2), available = Column(3);
                if (!ValidId(id) || installed.Length == 0 || available.Length == 0 || name.Length == 0) { listedSkipped++; if (first) skipped++; continue; }
                var row = new WingetUpdate(name, id, installed, available);
                listed.Add(row); if (first) rows.Add(row);
            }
            h = r - 1; // look for a later table after this one
        }
        bool complete = !capped && (tables > 0 || lines.Any(l => NoUpgradeMessages.Contains(l.Trim(), StringComparer.OrdinalIgnoreCase)));
        return new(rows, skipped, listed, listedSkipped, complete);
    }

    /// <summary>True for WinGet's "nothing found" exit code when the report is only its own empty-report message.</summary>
    public static bool EmptyReport(int exitCode, string output) => exitCode == NoApplicationsFound && Read(output) is { Complete: true, Listed.Count: 0, ListedSkipped: 0 };
    public const int NoApplicationsFound = unchecked((int)0x8A150014); // APPINSTALLER_CLI_ERROR_NO_APPLICATIONS_FOUND

    /// <summary>Opens a console as the signed-in user running WinGet's interactive upgrade for one package.</summary>
    public static LaunchPlan UpgradePlan(string system32, WingetUpdate update)
    {
        if (!ValidId(update.Id)) throw new ArgumentException("Invalid WinGet package identifier.", nameof(update));
        // No --silent, --disable-interactivity or --accept-* flags: the installer shows its own window and the
        // user answers any source or package agreement prompts in the console themselves.
        return new(Path.Combine(system32, "cmd.exe"), $"/k winget upgrade --id {update.Id} --exact --source winget --interactive", system32);
    }
}
