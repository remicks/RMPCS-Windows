using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

// Uninstall and update actions on the Installed apps page. Both start one app's own program, after the
// user confirms the exact command, as the signed-in desktop user (never with RMPCS's administrator token).
public partial class MainWindow
{
    private CancellationTokenSource? uninstallWatch;
    private IReadOnlyList<WingetUpdate> wingetUpdates = [];
    private DateTime wingetReportTime;
    private DateTime? wingetCheckedUtc; // set only when WinGet answered, for the Check my PC summary
    private static readonly TimeSpan WingetReportLifetime = TimeSpan.FromMinutes(30);
    internal bool appActionStarted; // set only when a real launch happened; checked by isolated UI checks

    private void AppsUninstall_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not InstalledApp app) { AppsActionStatus.Text = "Select an app in the list first."; return; }
        if (TestMode) { AppsActionStatus.Text = "Isolated check: uninstallers are not started."; return; }
        UninstallEntry? entry;
        try { entry = UninstallCommand.IsPackaged(app) ? new("", "", false, false) : AppActionLauncher.ReadEntry(app); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { AppsActionStatus.Text = "The app's uninstall registration could not be read: " + ex.Message; return; }
        if (entry is null) { AppsActionStatus.Text = $"{app.Name} is no longer registered. Read installed apps again to refresh the list."; return; }
        var (plan, problem) = UninstallCommand.Plan(app, entry, AppActionLauncher.System32, File.Exists);
        if (plan is null)
        {
            AppsActionStatus.Text = problem!;
            if (!UninstallCommand.IsRmpcs(app) && Confirm(problem + "\n\nOpen Windows Settings > Apps > Installed apps instead? You can uninstall it there.")) LaunchAppAction(new(UninstallCommand.SettingsPage, "", AppActionLauncher.System32), "Opened Windows Installed apps settings.");
            return;
        }
        if (!Confirm($"Start the uninstaller for {app.Name}?\n\nCommand:\n{plan.Display}\n\n" +
            "It runs as your normal Windows account, not as administrator. The app's own uninstaller opens, and if it needs administrator rights Windows asks you in its own prompt. " +
            "RMPCS doesn't choose options in it, run it silently or remove anything itself.\n\nClose the app and save your work first.")) return;
        if (!LaunchAppAction(plan, $"Started the uninstaller for {app.Name} as the signed-in user: {plan.Display}")) return;
        AppsActionStatus.Text = $"The uninstaller for {app.Name} was started. Finish it in its own window. RMPCS will notice when {app.Name} leaves the installed-apps list.";
        _ = WatchUninstall(app);
    }

    private bool LaunchAppAction(LaunchPlan plan, string log)
    {
        try { AppActionLauncher.Start(plan); appActionStarted = true; Log(log); return true; }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        { AppsActionStatus.Text = ThirdPartyActionStatus.Text = "Nothing was started. " + ex.Message; Log("App action not started: " + ex.Message); return false; }
    }

    // Polls the app's registration (read-only) until it disappears or 30 minutes pass.
    private async Task WatchUninstall(InstalledApp app)
    {
        uninstallWatch?.Cancel(); uninstallWatch?.Dispose();
        var watch = uninstallWatch = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        try
        {
            for (var until = DateTime.UtcNow.AddMinutes(30); DateTime.UtcNow < until;)
            {
                await Task.Delay(TimeSpan.FromSeconds(3), watch.Token);
                if (await Task.Run(() => AppActionLauncher.StillRegistered(app), watch.Token)) continue;
                installedApps = installedApps.Where(a => a.Identity != app.Identity).ToArray(); FilterApps();
                AppsActionStatus.Text = $"{app.Name} is no longer in the installed-apps list. Its uninstaller may still be finishing, and some apps ask for a restart.";
                Log($"{app.Name} left the installed-apps list after its uninstaller ran.");
                OfferLeftoverReview(app);
                return;
            }
            AppsActionStatus.Text = $"{app.Name} is still registered after 30 minutes. If you cancelled its uninstaller, nothing was removed. Read installed apps again to refresh the list.";
        }
        catch (OperationCanceledException) { }
        finally { if (ReferenceEquals(uninstallWatch, watch)) { uninstallWatch = null; } watch.Dispose(); }
    }

    private void ShowWingetUpdates(string output)
    {
        var (rows, skipped) = WingetReport.Parse(output);
        wingetUpdates = rows; wingetReportTime = DateTime.UtcNow;
        ThirdPartyList.ItemsSource = rows;
        ThirdPartyActionStatus.Text = rows.Count == 0
            ? (skipped > 0 ? $"WinGet listed updates, but RMPCS couldn't read {skipped} row(s) exactly, so none can be started from here. Use the report below or the app's own updater." : "No updates RMPCS can start from this report. The full report is below.")
            : $"{rows.Count} update(s) can be started from here." + (skipped > 0 ? $" {skipped} row(s) couldn't be read exactly and are left out; see the full report below." : "") + " Select one and choose Update selected app.";
    }

    private void ThirdPartyUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (ThirdPartyList.SelectedItem is not WingetUpdate update) { ThirdPartyActionStatus.Text = "Check for updates, then select one in the list first."; return; }
        if (TestMode) { ThirdPartyActionStatus.Text = "Isolated check: WinGet is not started."; return; }
        if (DateTime.UtcNow - wingetReportTime > WingetReportLifetime) { ThirdPartyActionStatus.Text = "This list is more than 30 minutes old. Check for updates again first."; return; }
        LaunchPlan plan;
        try { plan = WingetReport.UpgradePlan(AppActionLauncher.System32, update); }
        catch (ArgumentException) { ThirdPartyActionStatus.Text = "This package identifier can't be used safely. Update the app from its own updater."; return; }
        if (!Confirm($"Update {update.Name} from {update.Installed} to {update.Available}?\n\nCommand:\n{plan.Display}\n\n" +
            "A console window opens as your normal Windows account, not as administrator. WinGet downloads the installer from the winget source, checks its hash and opens it interactively. " +
            "If WinGet asks you to accept source or package agreements, read and answer them yourself in that window; RMPCS never accepts them for you. If the installer needs administrator rights, Windows asks you in its own prompt.\n\nClose the app and save your work first.")) return;
        if (LaunchAppAction(plan, $"Started WinGet as the signed-in user to update {update.Name} ({update.Id}): {plan.Display}"))
            ThirdPartyActionStatus.Text = $"WinGet was opened to update {update.Name}. Follow it in the console window. Check for updates again afterwards to refresh this list.";
    }
}
