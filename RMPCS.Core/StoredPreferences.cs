using System.Text.Json;

namespace RMPCS.Core;

public enum PreferencesState { Missing, Valid, Corrupt }

public sealed record StoredPreferences(PreferencesState State, AppPreferences Preferences)
{
    public static StoredPreferences Read(object? raw)
    {
        if (raw is null) return new(PreferencesState.Missing, new());
        if (raw is string json)
        {
            try { return new(PreferencesState.Valid, AppPreferences.Parse(json)); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException) { }
        }
        return new(PreferencesState.Corrupt, new());
    }

    public bool NeedsWrite(AppPreferences after) => State != PreferencesState.Valid || Preferences != after.Normalize();
}
