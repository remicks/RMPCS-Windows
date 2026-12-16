using System.Text.Json;

namespace RMPCS.Core;

// v1.0.3 one-step updates. RMPCS verifies the release's setup, starts it with --update and closes. Setup
// (1.0.3 or newer) then installs with the saved shortcut choices and reopens RMPCS. A small note in
// %LocalAppData%\RMPCS records the hand-off so the next launch can say whether the update finished.
public sealed record UpdateHandoffNote(string From, string To, DateTime StartedUtc);

public static class UpdateHandoff
{
    public const string SetupArgument = "--update";
    public static readonly TimeSpan NoteLifetime = TimeSpan.FromDays(7);

    public static void Write(string path, string from, string to, DateTime nowUtc)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new UpdateHandoffNote(from, to, nowUtc)));
    }

    // Reads and removes the note. Returns what to tell the user, or null when there is nothing to say.
    public static string? Finish(string path, string current, DateTime nowUtc) => Finish(path, current, nowUtc, out _);

    public static string? Finish(string path, string current, DateTime nowUtc, out bool completed)
    {
        completed = false;
        UpdateHandoffNote? note;
        try
        {
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > 4096) { File.Delete(path); return null; }
            note = JsonSerializer.Deserialize<UpdateHandoffNote>(File.ReadAllText(path), new JsonSerializerOptions { MaxDepth = 4 });
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
        if (note is null || !ReleaseVersion.TryParse(note.From, out _) || !ReleaseVersion.TryParse(note.To, out _) ||
            !ReleaseVersion.TryParse(current, out _) || nowUtc - note.StartedUtc > NoteLifetime || note.StartedUtc - nowUtc > TimeSpan.FromMinutes(5)) return null;
        if (Same(current, note.To)) { completed = true; return $"Updated from {note.From} to {note.To}."; }
        if (Same(current, note.From)) return $"The update to {note.To} didn't finish, so RMPCS {note.From} is still installed. Open Settings > Updates > Official GitHub releases and choose Install update to try again.";
        return null;
    }

    private static bool Same(string a, string b) => string.Equals(a.TrimStart('v'), b.TrimStart('v'), StringComparison.OrdinalIgnoreCase);
}

// v1.0.7 tray notice after an automatic update check finds a newer release. Windows limits notice text to 255 characters.
public static class UpdateNotice
{
    public static string Text(string tag) => $"RMPCS {StartupInventory.Clean(tag, 40)} is available. Click to read what's new and install it.";
}