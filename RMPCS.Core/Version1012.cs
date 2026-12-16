using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RMPCS.Core;

// Prepare a local draft. Never put report text or its title into a browser URL.
public static class ProblemIssue
{
    public static Uri NewIssueUrl { get; } = new(ProductInfo.Issues + "/new");
    private const string Intro = "**What were you doing when this happened?**\n\n\n\n**Problem report** (saved by RMPCS; common identifiers such as user and PC names, the domain, account SIDs and user folders were replaced):\n";
    // Account SIDs (local and domain S-1-5-21-..., Microsoft Entra S-1-12-1-...) appear in RMPCS's own data paths.
    private static readonly Regex AccountSid = new(@"(?<![\p{L}\p{N}-])S-1-(?:5-21|12-1)(?:-\d{1,10}){1,8}(?![\p{L}\p{N}-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    // Any user folder name, including other accounts' (C:\Users\<name>\...): up to the next \, or one word. Windows
    // user names can't contain ; , = + [ ], so those end a name.
    private static readonly Regex UserFolder = new(@"(?<=\b[A-Za-z]:\\Users\\)(?!%)(?:[^\\/:*?""<>|;,=+\[\]\r\n]+?(?=\\)|[^\\/:*?""<>|;,=+\[\]\s]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static bool IsReport(string path)
    {
        string name = Path.GetFileName(path);
        return name.StartsWith(ProblemReport.Prefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
    }

    // Replaces common identifiers. It can't recognise everything private, so the draft is always shown for review first.
    // Throws RegexMatchTimeoutException on pathological text; callers then show nothing rather than an unredacted draft.
    public static string Redact(string text, string? userProfile, string? userName, string? machineName, string? domainName = null)
    {
        string profile = (userProfile ?? "").TrimEnd('\\', '/');
        if (profile.Length > 3) text = text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        text = UserFolder.Replace(text, "<user>");
        text = AccountSid.Replace(text, "<SID>");
        text = Word(text, userName, "<user>");
        text = Word(text, machineName, "<pc>");
        return string.Equals(domainName?.Trim(), machineName?.Trim(), StringComparison.OrdinalIgnoreCase) ? text : Word(text, domainName, "<domain>");
    }

    private static string Word(string text, string? word, string replacement) =>
        string.IsNullOrWhiteSpace(word) || word.Trim().Length < 2 ? text
            : Regex.Replace(text, @"(?<![\p{L}\p{N}])" + Regex.Escape(word.Trim()) + @"(?![\p{L}\p{N}])", replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    // First line of a report: "RMPCS <version> | Problem report: <kind> | <time>".
    public static string Title(string report)
    {
        string first = report.Split('\n', 2)[0].Trim();
        var parts = first.Split(" | ");
        string title = parts.Length >= 2 && parts[0].StartsWith("RMPCS ", StringComparison.Ordinal) && parts[1].StartsWith("Problem report: ", StringComparison.Ordinal)
            ? $"{parts[1]} ({parts[0]})" : "Problem report from RMPCS";
        title = new string(title.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return title.Length > 120 ? title[..120] : title;
    }

    public static (string Title, string Body) Draft(string report, string? userProfile, string? userName, string? machineName, string? domainName = null)
    {
        // A fence inside the report would end the code block early.
        string text = Redact(report, userProfile, userName, machineName, domainName).Replace("\r\n", "\n").Replace("```", "'''").TrimEnd();
        return (Title(text), Intro + "```text\n" + text + "\n```");
    }
}

// v1.0.12: the space estimate shown under the cleanup tasks before anything runs.
public static class CleanupEstimate
{
    public static string Size(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):N1} GB"
        : bytes >= 1L << 20 ? $"{bytes / (double)(1L << 20):N0} MB" : bytes > 0 ? "less than 1 MB" : "0 MB";

    public static string Text(long bytes, long items, int unmeasured, bool recycleBin, bool skipped = false)
    {
        var text = new StringBuilder(items == 0 && bytes == 0
            ? (unmeasured > 0 || skipped ? "No eligible items were found in the locations RMPCS could measure." : "The selected cleanup tasks have nothing to remove right now.")
            : $"Estimated space: about {Size(bytes)} from {items:N0} item{(items == 1 ? "" : "s")}. Files in use may not be removed, so the actual space recovered can be lower.");
        if (skipped) text.Append(" Some entries were skipped.");
        if (recycleBin) text.Append(" Includes emptying the Recycle Bin.");
        if (unmeasured > 0) text.Append($" {unmeasured} task{(unmeasured == 1 ? "" : "s")} couldn't be measured.");
        return text.ToString();
    }
}

// v1.0.12: a local record of app updates started from RMPCS and how each one ended. RMPCS can't see WinGet's
// separate console, so each outcome comes from the next WinGet report, never from the console itself.
public sealed record AppUpdateEntry(DateTimeOffset Started, string Id, string Name, string From, string To, string Outcome, DateTimeOffset? Checked = null);

public static class AppUpdateHistory
{
    public const int Kept = 40;
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(180);
    public const string Waiting = "Started, check for updates again to see the result";
    public const int MaximumBytes = 65536;

    public static IReadOnlyList<AppUpdateEntry> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || Encoding.UTF8.GetByteCount(json) > MaximumBytes) return [];
        try
        {
            var items = JsonSerializer.Deserialize<AppUpdateEntry[]>(json, JsonDepth.Of(3)) ?? [];
            return items.Where(e => e is not null && Valid(e.Id) && Valid(e.Name) && Valid(e.From) && Valid(e.To) && Valid(e.Outcome))
                .OrderByDescending(e => e.Started).Take(Kept).ToArray();
        }
        catch (JsonException) { return []; }
        catch (NotSupportedException) { return []; }
    }

    private static bool Valid(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 200 && !text.Any(char.IsControl);

    public static string Format(IEnumerable<AppUpdateEntry> entries) => JsonSerializer.Serialize(entries.ToArray(), JsonDepth.Indented);

    public static IReadOnlyList<AppUpdateEntry> Add(IEnumerable<AppUpdateEntry> entries, WingetUpdate update, DateTimeOffset now)
    {
        static string Clean(string text) { var flat = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim(); return flat.Length > 200 ? flat[..200] : flat.Length == 0 ? "?" : flat; }
        var entry = new AppUpdateEntry(now, Clean(update.Id), Clean(update.Name), Clean(update.Installed), Clean(update.Available), Waiting);
        return entries.Prepend(entry).Where(e => now - e.Started <= KeptFor).Take(Kept).ToArray();
    }

    public static bool Undecided(AppUpdateEntry entry) => entry.Outcome == Waiting || entry.Outcome.StartsWith("Not updated", StringComparison.Ordinal);

    // Decides each waiting entry from a WinGet report taken after it started. complete: WinGet printed its table or
    // its own empty-report message (WingetReadout.Complete); anything else, such as a failed, refused or timed-out
    // check, changes nothing, because an app missing from it says nothing about whether it was updated. report: rows
    // from every table, including packages that need explicit targeting. skipped: report rows RMPCS couldn't read; an
    // app missing from such a report may just be unreadable, so it stays waiting.
    public static IReadOnlyList<AppUpdateEntry> Reconcile(IEnumerable<AppUpdateEntry> entries, IReadOnlyList<WingetUpdate> report, int skipped, DateTimeOffset reportTime, bool complete) =>
        !complete ? entries.ToArray() : entries.Select(e =>
        {
            if (e.Started >= reportTime || !Undecided(e)) return e;
            var row = report.FirstOrDefault(r => string.Equals(r.Id, e.Id, StringComparison.OrdinalIgnoreCase));
            if (row is null) return skipped > 0 ? e : e with { Outcome = "Updated: WinGet no longer lists an update", Checked = reportTime };
            if (string.Equals(row.Installed, e.From, StringComparison.OrdinalIgnoreCase)) return e with { Outcome = $"Not updated: still {e.From}", Checked = reportTime };
            return e with { Outcome = $"Updated to {row.Installed}; WinGet lists {row.Available}", Checked = reportTime };
        }).ToArray();
}

// v1.0.12: individual settings, so Help search finds them and can open the right section of Settings.
public sealed record SettingEntry(string Name, string Section, string SectionLabel, string About);

public static class SettingsCatalog
{
    public const string TitlePrefix = "Setting: ";
    public static IReadOnlyList<SettingEntry> All { get; } = Array.AsReadOnly(new SettingEntry[]
    {
        new("Theme mode (System, Light or Dark)", "AppearanceSection", "Appearance > Theme, color & fonts", "Follow Windows or always use the light or dark theme."),
        new("Accent palette files", "AppearanceSection", "Appearance > Theme, color & fonts", "Import or export only a local accent color. Import is a preview until saved."),
        new("Interface font", "AppearanceSection", "Appearance > Theme, color & fonts", "Choose one of the bundled interface fonts."),
        new("Accent color and theme palette", "AppearanceSection", "Appearance > Theme, color & fonts", "Choose an accent preset or palette, or a custom accent color."),
        new("Show technical names next to simple names", "NamesSection", "Names & information", "Adds names such as Prefetch or DISM next to the plain names."),
        new("Expand technical information automatically", "NamesSection", "Names & information", "Opens the detail sections on each page by default."),
        new("Realtime system overlay", "OverlaySection", "Realtime system overlay", "Shortcut to the System overlay page for on-screen CPU, RAM, temperature and FPS readouts."),
        new("Run the setup wizard again", "WizardSection", "Setup wizard", "Walk through the first-run choices again."),
        new("Compact sidebar layout", "SidebarSection", "Sidebar & displays", "Dock RMPCS as a narrow sidebar on a chosen display and edge."),
        new("Reserve desktop space for the sidebar", "SidebarSection", "Sidebar & displays", "Keeps other windows from covering the docked sidebar."),
        new("Settings backup and restore", "BackupSection", "Settings backup & restore", "Save all RMPCS settings to a file, or restore them on this or another PC."),
        new("Close the window to the system tray", "WindowSection", "Window & tray > Window behavior & notifications", "Closing hides RMPCS to the tray instead of exiting."),
        new("Minimize to the system tray", "WindowSection", "Window & tray > Window behavior & notifications", "Minimizing hides RMPCS to the tray."),
        new("Show RMPCS on the taskbar", "WindowSection", "Window & tray > Window behavior & notifications", "Shows or hides the taskbar button."),
        new("Ask before exiting RMPCS", "WindowSection", "Window & tray > Window behavior & notifications", "Confirms before RMPCS closes."),
        new("Remember window size and position", "WindowSection", "Window & tray > Window behavior & notifications", "Reopens RMPCS where you left it."),
        new("Tray reminder and completion notices", "WindowSection", "Window & tray > Window behavior & notifications", "Notices when RMPCS hides to the tray and when maintenance finishes or needs review."),
        new("Start page", "GeneralDefaultsSection", "General > General defaults", "The page RMPCS opens on."),
        new("Activity text size", "GeneralDefaultsSection", "General > General defaults", "How much room the activity panel takes."),
        new("Default cleanup age", "MaintenanceDefaultsSection", "RMPCS tools & advanced settings > Maintenance defaults", "The cleanup age selected when RMPCS opens."),
        new("Restore point before Windows repairs", "MaintenanceDefaultsSection", "RMPCS tools & advanced settings > Maintenance defaults", "Requests a restore point before manual DISM or SFC repairs."),
        new("Tray menu actions", "TrayMenuSection", "Tray menu actions", "Choose, order and group the actions in the tray icon's menu."),
        new("Confirm power actions from the tray", "TrayMenuSection", "Tray menu actions", "Asks before sleep, hibernate, sign out, restart and shut down."),
        new("Custom tray commands", "TrayMenuSection", "Tray menu actions", "Add your own programs or commands to the tray menu."),
        new("Check for RMPCS updates when it starts", "UpdatesSection", "Updates > Official GitHub releases", "Checks GitHub for a newer RMPCS at startup and shows a tray notice."),
        new("Include preview releases", "UpdatesSection", "Updates > Official GitHub releases", "Also offers preview releases of RMPCS."),
        new("Install RMPCS updates", "UpdatesSection", "Updates > Official GitHub releases", "Check for, verify and install a newer RMPCS in one step."),
        new("Start RMPCS with Windows", "InstallationSection", "Window & tray > Windows startup", "Starts RMPCS when you sign in. Start in tray is a separate choice."),
        new("Start in tray", "InstallationSection", "Window & tray > Windows startup", "Starts a fresh normal launch in the tray without requiring Windows startup."),
        new("Check or repair installed files", "InstallationRepairSection", "RMPCS tools & advanced settings > Installation & repair", "Compares RMPCS's files with its signed list and repairs them."),
    });

    public static IReadOnlyList<SettingEntry> Find(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        string bounded = query!.Length > 128 ? query[..128] : query;
        var terms = bounded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(12).ToArray();
        if (terms.Length == 0) return [];
        static bool Contains(string text, string term) => text.Contains(term, StringComparison.OrdinalIgnoreCase);
        return All.Where(s => terms.All(t => Contains(s.Name + " " + s.SectionLabel + " " + s.About, t)))
            .OrderByDescending(s => terms.All(t => Contains(s.Name, t))).ToArray();
    }

    public static IEnumerable<HelpArticle> Articles => All.Select(s => new HelpArticle(TitlePrefix + s.Name,
        $"Where: Settings > {s.SectionLabel}.\n\n{s.About}\n\nChoose Open this setting to go there. Save settings keeps your changes.", s.Section));
}
