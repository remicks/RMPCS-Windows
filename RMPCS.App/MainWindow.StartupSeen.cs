using System.IO;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.4 New badge for startup entries. See RMPCS.Core/StartupSeen.cs. Isolated UI checks never read or write it.
public partial class MainWindow
{
    internal static string StartupSeenFile => AppData.File("startup-seen.txt");

    private StartupItem[] MarkNewStartupEntries(StartupItem[] entries, string scope, out int newCount)
    {
        newCount = 0;
        if (TestMode || entries.Length == 0 && !File.Exists(StartupSeenFile)) return entries;
        try
        {
            string file = StartupSeenFile;
            AppData.Ensure();
            var state = StartupSeen.Parse(File.Exists(file) ? File.ReadAllText(file) : null);
            var (updated, fresh) = StartupSeen.Update(state, scope, entries.Select(e => e.Id), DateOnly.FromDateTime(DateTime.Now));
            string text = StartupSeen.Format(updated), temp = file + ".tmp";
            File.WriteAllText(temp, text); File.Move(temp, file, true);
            newCount = entries.Count(e => fresh.Contains(e.Id));
            return entries.Select(e => fresh.Contains(e.Id) ? e with { IsNew = true } : e).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Startup New badges unavailable: " + ex.Message); return entries; }
    }
}