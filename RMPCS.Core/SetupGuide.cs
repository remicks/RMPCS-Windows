using System.Text.Json;
namespace RMPCS.Core;

public sealed record SetupGuideStep(string Key, string Title, string Body, string Page);
// First-run setup wizard (test build in v0.13.11). The catalogue and Back/Next session are
// side-effect free. Choices live in a SetupDraft until the review step's explicit save.
// The wizard never elevates, registers sign-in tasks, cleans up, downloads drivers,
// enables monitoring or optimizes drives.
public sealed class SetupGuide
{
    public static IReadOnlyList<SetupGuideStep> Steps { get; } = Array.AsReadOnly(new[] {
        new SetupGuideStep("Welcome", "Welcome to Rusty's PC Toolkit", "This short setup helps you choose how RMPCS looks and behaves. Nothing runs and nothing is saved until you review your choices on the last step. You can stop at any time; Later asks again next time you open RMPCS, and Skip setup won't ask again. You can always rerun it from Settings.", "Health"),
        new("Appearance", "Choose a comfortable look", "Pick a theme, accent color and font. The preview appears right away; if you leave without saving, your previous look comes back. Windows High Contrast always takes priority.", "Settings"),
        new("Window", "Decide how RMPCS stays available", "Choose whether closing or minimizing keeps RMPCS in the system tray, and which page opens first. Keeping RMPCS in the tray does not run any maintenance.", "Settings"),
        new("Updates", "Updates and information", "RMPCS can check GitHub for new releases when it starts (at most once a day). It never downloads or installs updates by itself. You can also show technical names, such as DISM and SFC, next to the simple ones.", "Settings"),
        new("Safety", "Stay in control of protected actions", "Cleanup, repairs, startup changes and drive care always ask before they run, and most need administrator rights. Optionally, RMPCS can ask Windows for a restore point before manual repairs. Back up important files: a restore point does not bring back deleted personal files. The system overlay and optional temperature sensors stay off; set them up later in Settings if you want them.", "Help"),
        new("Finish", "Review your choices", "Check the list below, then choose Save and finish. Only these interface preferences are saved. Startup, schedules, administrator mode, cleanup and drive settings are not changed.", "Health")
    });
    public int Index { get; private set; }
    public SetupGuideStep Current => Steps[Index];
    public bool CanBack => Index > 0;
    public bool CanNext => Index + 1 < Steps.Count;
    public void Next() { if (CanNext) Index++; }
    public void Back() { if (CanBack) Index--; }
}

public enum SetupOutcome { Completed, Skipped, Later }

// Saved per Windows identity (HKCU) after the wizard closes. Versioned so a future wizard
// revision can deliberately re-offer itself without misreading older records.
public sealed record SetupCompletion(int Version, SetupOutcome Outcome, DateTime AtUtc, string AppVersion)
{
    public const int CurrentVersion = 1;
    public static SetupCompletion? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 1024) return null;
        try
        {
            var value = JsonSerializer.Deserialize<SetupCompletion>(json, new JsonSerializerOptions { MaxDepth = 2 });
            return value is not null && value.Version is >= 1 and <= CurrentVersion && Enum.IsDefined(value.Outcome) && value.AppVersion is { Length: > 0 and <= 32 } ? value : null;
        }
        catch (JsonException) { return null; }
    }
    public string ToJson() => JsonSerializer.Serialize(this);
}

public static class SetupWizardPolicy
{
    // New Windows identities (no saved preferences and no record) are offered the wizard once.
    // Existing users upgrading from earlier versions are not interrupted; they can run it from
    // Settings. "Later" asks again next launch; "Skipped" and "Completed" never auto-open.
    public static bool OfferOnLaunch(bool hasSavedPreferences, SetupCompletion? record) => record is null ? !hasSavedPreferences : record.Outcome == SetupOutcome.Later;
}

// Only the interface choices the wizard edits. Everything else in AppPreferences is preserved.
public sealed record SetupDraft(string ThemeMode, string AccentName, string UiFont, bool CloseToTray, bool MinimizeToTray,
    string StartPage, bool CheckUpdatesOnLaunch, bool IncludePrereleases, bool ShowTechnicalNames, bool CompletionNotifications, bool RestoreBeforeRepair)
{
    public static SetupDraft From(AppPreferences value)
    {
        var p = value.Normalize();
        return new(p.ThemeMode, p.AccentName, p.UiFont, p.CloseToTray, p.MinimizeToTray, p.StartPage, p.CheckUpdatesOnLaunch, p.IncludePrereleases, p.ShowTechnicalNames, p.CompletionNotifications, p.RestoreBeforeRepair);
    }
    public AppPreferences ApplyTo(AppPreferences basis) => (basis with
    {
        ThemeMode = ThemeMode, AccentName = AccentName, UiFont = UiFont, CloseToTray = CloseToTray, MinimizeToTray = MinimizeToTray,
        StartPage = StartPage, CheckUpdatesOnLaunch = CheckUpdatesOnLaunch, IncludePrereleases = IncludePrereleases,
        ShowTechnicalNames = ShowTechnicalNames, CompletionNotifications = CompletionNotifications, RestoreBeforeRepair = RestoreBeforeRepair
    }).Normalize();
    public static IReadOnlyList<string> Review(AppPreferences before, AppPreferences after)
    {
        before = before.Normalize(); after = after.Normalize();
        static string OnOff(bool value) => value ? "On" : "Off";
        static string Page(string key) => PageCatalog.All.FirstOrDefault(p => p.Key == key)?.Label ?? key;
        var lines = new List<string>();
        void Add(string label, string from, string to) { if (from != to) lines.Add($"{label}: {from} → {to}"); }
        Add("Theme", before.ThemeMode, after.ThemeMode);
        Add("Accent color", before.AccentName, after.AccentName);
        Add("Font", before.UiFont, after.UiFont);
        Add("Close to the system tray", OnOff(before.CloseToTray), OnOff(after.CloseToTray));
        Add("Minimize to the system tray", OnOff(before.MinimizeToTray), OnOff(after.MinimizeToTray));
        Add("Open the app on", Page(before.StartPage), Page(after.StartPage));
        Add("Check for updates when RMPCS starts", OnOff(before.CheckUpdatesOnLaunch), OnOff(after.CheckUpdatesOnLaunch));
        Add("Include preview builds", OnOff(before.IncludePrereleases), OnOff(after.IncludePrereleases));
        Add("Show technical names", OnOff(before.ShowTechnicalNames), OnOff(after.ShowTechnicalNames));
        Add("Notify when maintenance finishes", OnOff(before.CompletionNotifications), OnOff(after.CompletionNotifications));
        Add("Restore point before manual repairs", OnOff(before.RestoreBeforeRepair), OnOff(after.RestoreBeforeRepair));
        return lines;
    }
}
