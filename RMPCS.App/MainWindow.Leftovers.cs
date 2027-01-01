using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.3 after-uninstall leftover review (Installed apps). See RMPCS.Core/Leftovers.cs. Offered only for an
// app RMPCS saw leave the installed-apps list this session, and only when the user asks.
public partial class MainWindow
{
    private InstalledApp? leftoverApp;
    private LeftoverScan? leftoverScan;
    internal sealed class LeftoverRow(Leftover entry)
    {
        public bool Selected { get; set; } public Leftover Entry { get; } = entry;
        public bool Removable => Entry.Removable; public string Kind => Entry.Kind; public string Location => Entry.Location; public string Item => Entry.Path; public string Note => Entry.Note;
        public string Size => Entry.Removable ? $"{DiskUsage.Size(Entry.Bytes)}, {Entry.Files:N0} item{(Entry.Files == 1 ? "" : "s")}" : "";
    }

    internal static (string Root, string Label)[] LeftoverRoots()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Program Files"), (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Program Files (x86)"),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ProgramData"), (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppData (Roaming)"),
            (local.Length > 0 ? Path.Combine(local, "Programs") : "", "AppData (Local)\\Programs"), (local, "AppData (Local)")
        }.Where(r => r.Item1.Length > 0).Distinct().ToArray();
    }

    // The user's own profile folders: the only places leftovers of a per-user (HKCU) app are looked for.
    internal static string[] LeftoverUserRoots() =>
        new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }.Where(r => r.Length > 0).ToArray();

    private static bool RegistryKeyExists(string path)
    {
        int slash = path.IndexOf('\\'); if (slash < 0) return false;
        using var hive = path[..slash] switch { "HKEY_CURRENT_USER" => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64), "HKEY_LOCAL_MACHINE" => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), _ => null };
        try { using var key = hive?.OpenSubKey(path[(slash + 1)..], false); return key is not null; }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return false; }
    }

    // Called by the uninstall watcher once the app has left the installed-apps list.
    private void OfferLeftoverReview(InstalledApp app)
    {
        leftoverChoices.RemoveAll(c => c.App.Identity == app.Identity);
        leftoverChoices.Insert(0, new(app, $"{StartupInventory.Clean(app.Name, 80)} (uninstalled just now)"));
        ShowLeftoverChoices(app);
        LeftoverStatus.Text = $"{app.Name} was uninstalled. If you want, RMPCS can look for folders and registry keys named after it. Folder names are suggestions only; this review does not remove files.";
    }

    // v0.15.5: apps removed outside RMPCS since an earlier complete read of Installed apps.
    internal sealed record LeftoverChoice(InstalledApp App, string Label) { public override string ToString() => Label; }
    private readonly List<LeftoverChoice> leftoverChoices = [];
    internal static string HealthHistoryFile => AppData.File("health-history.json");
    internal static string InstalledAppMemoryFile => AppData.File("installed-apps.json");

    private void ShowLeftoverChoices(InstalledApp? select = null)
    {
        LeftoverChoices.ItemsSource = null; LeftoverChoices.ItemsSource = leftoverChoices.ToArray();
        LeftoverChoices.SelectedItem = leftoverChoices.FirstOrDefault(c => select is not null && c.App.Identity == select.Identity) ?? leftoverChoices.FirstOrDefault();
        LeftoverScanButton.IsEnabled = LeftoverChoices.IsEnabled = leftoverChoices.Count > 0;
    }

    private void LeftoverChoice_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        leftoverApp = (LeftoverChoices.SelectedItem as LeftoverChoice)?.App; leftoverScan = null; LeftoverRows.ItemsSource = null;
    }

    private void RememberInstalledApps(IReadOnlyList<InstalledApp> apps, bool complete)
    {
        if (TestMode) return;
        try
        {
            string file = InstalledAppMemoryFile;
            AppData.Ensure();
            var (state, fresh) = InstalledAppMemory.Update(InstalledAppMemory.Parse(File.Exists(file) ? File.ReadAllText(file) : null), apps, complete, DateTime.UtcNow);
            string temp = file + ".tmp"; File.WriteAllText(temp, InstalledAppMemory.Format(state)); File.Move(temp, file, true);
            foreach (var removed in state.RemovedApps.Where(r => leftoverChoices.All(c => c.App.Identity != r.App.Identity)))
                leftoverChoices.Add(new(InstalledAppMemory.ToApp(removed.App), $"{StartupInventory.Clean(removed.App.Name, 80)} (removed outside RMPCS, noticed {removed.RemovedUtc.ToLocalTime():d})"));
            ShowLeftoverChoices(leftoverApp);
            if (fresh.Count > 0) LeftoverStatus.Text = $"{fresh.Count} app{(fresh.Count == 1 ? " was" : "s were")} removed since Installed apps was last read. You can look for leftovers of each one below.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Removed-app tracking unavailable: " + ex.Message); }
    }

    private async void LeftoverScan_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (leftoverApp is not InstalledApp app) { LeftoverStatus.Text = "Uninstall an app from this list first, or read installed apps to find apps removed elsewhere."; return; }
        if (installedApps.Count == 0) { LeftoverStatus.Text = "Read installed apps first, so folders that belong to apps still installed are left out."; return; }
        await FileWork(async token =>
        {
            leftoverScan = null; LeftoverRows.ItemsSource = null; LeftoverStatus.Text = $"Looking for leftovers of {app.Name}. Nothing is changed.";
            if (await Task.Run(() => AppActionLauncher.StillRegistered(app), token)) { LeftoverStatus.Text = $"{app.Name} is registered again, so RMPCS won't look for leftovers."; return; }
            var snapshot = await InstalledAppsReader.Read(token);
            if (!InstalledAppMemory.CanReviewLeftovers(app, snapshot.Apps, snapshot.Complete))
            { LeftoverStatus.Text = "A complete, current inventory showing this app is uninstalled is required. No folders were selected."; return; }
            var others = snapshot.Apps.ToArray();
            var scan = await Task.Run(() => LeftoverScan.Scan(app, LeftoverRoots(), others, RegistryKeyExists, [AppContext.BaseDirectory], token, LeftoverUserRoots()), token);
            leftoverScan = scan; LeftoverRows.ItemsSource = scan.Entries.Select(x => new LeftoverRow(x)).ToArray();
            int folders = scan.Entries.Count(x => x.Removable), keys = scan.Entries.Count - folders;
            LeftoverStatus.Text = scan.Entries.Count == 0 ? $"No folders or registry keys named after {app.Name} were found in the standard locations."
                : $"Found {folders} folder{(folders == 1 ? "" : "s")} and {keys} registry key{(keys == 1 ? "" : "s")} named after {app.Name}. Read-only review. Check each folder yourself: settings or saves you want to keep may be inside."
                  + (keys > 0 ? " Registry keys are listed for review only." : "");
            Log($"Leftover review for {app.Name}: {folders} folders, {keys} registry keys found.");
        }, LeftoverStatus);
    }

    private async void LeftoverRemove_Click(object sender, RoutedEventArgs e)
    {
        // The shell's path-based Recycle Bin API cannot consume a held identity
        // handle. Keep all folder selections read-only, even after a current
        // registration check. Do not fall back to permanent deletion.
        const string blocked = "Review only. Automatic folder removal is paused until exact native file identity can be verified; no files were moved.";
        if (busy || TestMode || leftoverApp is not InstalledApp app || leftoverScan is null)
        { LeftoverStatus.Text = blocked; return; }
        await FileWork(async token =>
        {
            var inventory = await InstalledAppsReader.Read(token);
            if (!InstalledAppMemory.CanReviewLeftovers(app, inventory.Apps, inventory.Complete)
                || await Task.Run(() => AppActionLauncher.StillRegistered(app), token))
            {
                leftoverScan = null; LeftoverRows.ItemsSource = null;
                LeftoverStatus.Text = "The app is registered again or current inventory is incomplete. Old review discarded. No files moved.";
                return;
            }
            // Even with complete inventory, a directory name is heuristic.
            // Rescan against current overlapping application registrations.
            var refreshed = await Task.Run(() => LeftoverScan.Scan(app, LeftoverRoots(), inventory.Apps,
                RegistryKeyExists, [AppContext.BaseDirectory], token, LeftoverUserRoots()), token);
            leftoverScan = refreshed; LeftoverRows.ItemsSource = refreshed.Entries.Select(x => new LeftoverRow(x)).ToArray();
            LeftoverStatus.Text = blocked + " Registration and folder suggestions were refreshed.";
        }, LeftoverStatus);
    }
}
