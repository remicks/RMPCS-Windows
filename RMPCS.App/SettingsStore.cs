using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

internal static class SettingsStore
{
    private const string UserKey = @"Software\DegeneratesInc\RMPCS\Preferences";
    internal const string InstallKey = @"SOFTWARE\DegeneratesInc\RMPCS\InstallOptions";
    private const string PreferenceValue = "PreferencesJson";
    private const string UndoValue = "InterfaceUndo";
    private const string CorruptWarning = "Saved preferences are corrupt. Defaults are displayed; Save changes keeps a backup before replacing them.";

    private static object? ReadRaw(RegistryKey? key) => key?.GetValue(PreferenceValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames);

    public static AppPreferences Load(out string? warning)
    {
        warning = null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UserKey);
            var saved = StoredPreferences.Read(ReadRaw(key));
            if (saved.State == PreferencesState.Corrupt) warning = CorruptWarning;
            return saved.Preferences;
        }
        catch { warning = "Saved preferences storage could not be accessed. Defaults are displayed; settings will not be overwritten without a successful read."; return new(); }
    }

    // Only intentional Settings Save/Reset may repair corrupt preferences.
    // Background or feature-specific saves cannot overwrite an unreadable record.
    public static bool Save(AppPreferences preferences, bool repairCorrupt = false)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UserKey, true);
        var raw = ReadRaw(key);
        var saved = StoredPreferences.Read(raw);
        var after = preferences.Normalize();
        if (!saved.NeedsWrite(after)) return false;

        if (saved.State == PreferencesState.Corrupt)
        {
            if (!repairCorrupt) throw new InvalidOperationException(CorruptWarning);
            var kind = key.GetValueKind(PreferenceValue);
            key.SetValue($"PreferencesCorruptBackup.{DateTime.UtcNow:yyyyMMddHHmmss}.{Guid.NewGuid():N}", raw!, kind);
            // There is no valid previous interface state to undo to. Never carry a stale undo across a repair.
            key.DeleteValue(UndoValue, false);
        }
        else
        {
            key.SetValue(UndoValue, new PreferenceUndo(saved.Preferences, after).ToJson(), RegistryValueKind.String);
        }
        key.SetValue(PreferenceValue, after.ToJson(), RegistryValueKind.String);
        return saved.State == PreferencesState.Corrupt;
    }
    // Automatic-care pause and window placement are session state, stored beside the preferences
    // (not inside them) so toggling them never replaces the one-step interface undo record.
    /// <summary>True/false when known; null when the stored value cannot be read (scheduled runs then skip).</summary>
    public static bool? CarePaused()
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(UserKey); return CarePause.Interpret(key?.GetValue("AutomaticCarePaused")); }
        catch { return null; }
    }
    public static void SetCarePaused(bool paused)
    {
        using var admission = CareAdmissionLease.TryAcquire(CareAdmissionLease.Name, 250)
            ?? throw new InvalidOperationException("Automatic care is being admitted. Try this switch again.");
        using var key = Registry.CurrentUser.CreateSubKey(UserKey, true);
        key.SetValue("AutomaticCarePaused", paused ? 1 : 0, RegistryValueKind.DWord);
    }
    public static WindowBounds? LoadWindowBounds()
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(UserKey); return WindowBounds.Parse(key?.GetValue("WindowBounds") as string); }
        catch { return null; }
    }
    public static void SaveWindowBounds(WindowBounds? bounds)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(UserKey, true);
            if (bounds is null) key.DeleteValue("WindowBounds", false);
            else key.SetValue("WindowBounds", bounds.Format(), RegistryValueKind.String);
        }
        catch { } // Best effort: the window simply opens centered next time.
    }
    // Navigation sizing is layout state, so dragging never replaces the Settings undo record.
    public static double LoadNavigationWidth()
    {
        try{using var key=Registry.CurrentUser.OpenSubKey(UserKey);return key?.GetValue("NavigationWidth") is int width?NavigationLayout.Width(width):NavigationLayout.DefaultWidth;}
        catch{return NavigationLayout.DefaultWidth;}
    }
    public static void SaveNavigationWidth(double width)
    {
        try{using var key=Registry.CurrentUser.CreateSubKey(UserKey,true);key.SetValue("NavigationWidth",(int)Math.Round(NavigationLayout.Width(width)),RegistryValueKind.DWord);}
        catch{ } // Resizing still works for this session when settings are unavailable.
    }
    // First-run setup wizard state for this Windows identity.
    public static bool HasSavedPreferences()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UserKey);
        return key?.GetValue("PreferencesJson") is string;
    }
    public static SetupCompletion? LoadSetupRecord()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UserKey);
        return SetupCompletion.Parse(key?.GetValue("SetupWizardJson") as string);
    }
    // Preferences are written (with their one-step undo record) before the completion marker.
    // If saving preferences fails, nothing is marked complete and the wizard is offered again.
    public static void SaveSetup(AppPreferences? preferences, SetupCompletion record)
    {
        if (preferences is not null) Save(preferences);
        using var key = Registry.CurrentUser.CreateSubKey(UserKey, true);
        key.SetValue("SetupWizardJson", record.ToJson(), RegistryValueKind.String);
    }
    public static AppPreferences UndoInterface()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UserKey, true) ?? throw new InvalidOperationException("No interface undo record.");
        var undo = PreferenceUndo.Parse(key.GetValue("InterfaceUndo") as string ?? throw new InvalidOperationException("No interface undo record."));
        var current = AppPreferences.Parse(key.GetValue("PreferencesJson") as string ?? "{}");
        var restored = undo.Restore(current); key.SetValue("PreferencesJson", restored.ToJson(), RegistryValueKind.String);
        try { key.DeleteValue("InterfaceUndo", false); } catch { } return restored;
    }
    public static bool TryClaimAutomaticCheck()
    {
        try
        {
            string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
            using var mutex = new Mutex(false, @"Global\DegeneratesInc.RMPCS.UpdateCheck." + sid);
            bool owned = false;
            try
            {
                try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
                if (!owned) return false;
                using var key = Registry.CurrentUser.CreateSubKey(UserKey, true);
                long now = DateTime.UtcNow.Ticks;
                if (key.GetValue("LastAutomaticCheckUtc") is long ticks && ticks >= 0 && ticks <= now && now - ticks < TimeSpan.FromHours(24).Ticks) return false;
                key.SetValue("LastAutomaticCheckUtc", now, RegistryValueKind.QWord);
                return true;
            }
            finally { if (owned) mutex.ReleaseMutex(); }
        }
        catch { return false; } // Manual checking remains available when storage/coordination is unavailable.
    }
}
