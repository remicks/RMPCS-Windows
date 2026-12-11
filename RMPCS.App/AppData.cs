using System.IO;
using System.Security.Principal;
using RMPCS.Core;

namespace RMPCS.App;

// v1.0.8: RMPCS runs as administrator, so the files it writes for itself live in a folder only administrators and
// SYSTEM can change (ProgramData\RMPCS\Users\<your account>), readable by your account. Before 1.0.8 they lived in
// %LocalAppData%\RMPCS, which your normal account controls; a folder link there could redirect an elevated write
// or delete. Existing files are copied across once and the old copies are left alone.
internal static class AppData
{
    private static readonly Lazy<string> sid = new(() => { using var id = WindowsIdentity.GetCurrent(); return id.User!.Value; });
    private static readonly object gate = new();
    private static bool ready;
    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RMPCS");
    internal static string Folder => Path.Combine(Root, "Users", sid.Value);
    internal static string LogsFolder => Path.Combine(Folder, "Logs");
    internal static string LegacyFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RMPCS");
    internal static string File(string name) => Path.Combine(Folder, name);
    internal static readonly string[] StateFiles = ["health-history.json", "installed-apps.json", "startup-seen.txt", "update-handoff.json"];

    // Creates and verifies the protected folders. Throws IOException when they exist but are not protected
    // (for example created in advance by another account), so callers simply skip saving.
    internal static string Ensure()
    {
        lock (gate)
        {
            if (ready) return Folder;
            var everyone = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
            SensorComponents.ProtectDirectory(Root, everyone);
            SensorComponents.ProtectDirectory(Path.Combine(Root, "Users"), everyone);
            SensorComponents.ProtectDirectory(Folder, new SecurityIdentifier(sid.Value));
            Directory.CreateDirectory(LogsFolder); // inherits the protected folder's permissions
            SensorComponents.AssertProtected(LogsFolder);
            ready = true;
            return Folder;
        }
    }

    // Runs once per account. Returns how many files were copied.
    internal static int MigrateLegacy()
    {
        Ensure();
        string marker = File("migrated-from-localappdata");
        if (System.IO.File.Exists(marker)) return 0;
        int copied = 0;
        string legacy = LegacyFolder, legacyLogs = Path.Combine(legacy, "Logs");
        foreach (string name in StateFiles)
            if (LegacyFiles.Copy(Path.Combine(legacy, name), legacy, File(name), 4_000_000)) copied++;
        LegacyFiles.Delete(Path.Combine(legacy, "update-handoff.json"), legacy);
        if (Directory.Exists(legacyLogs) && (System.IO.File.GetAttributes(legacyLogs) & FileAttributes.ReparsePoint) == 0)
            foreach (string log in Directory.GetFiles(legacyLogs, "RMPCS-*.txt").OrderByDescending(System.IO.File.GetLastWriteTimeUtc).Take(30))
                if (LegacyFiles.Copy(log, legacyLogs, Path.Combine(LogsFolder, Path.GetFileName(log)), 1_200_000)) copied++;
        System.IO.File.WriteAllText(marker, $"Copied {copied} file(s) from {legacy} on {DateTimeOffset.Now:O}\n");
        return copied;
    }
}
