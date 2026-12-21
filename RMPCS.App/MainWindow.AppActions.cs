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

    private AppActionOutcome TryUninstall(InstalledApp app)
    {
        if (TestMode) { AppsActionStatus.Text = "Isolated check: uninstallers are not started."; return AppActionOutcome.Skipped; }
        UninstallEntry? entry;
        try { entry = UninstallCommand.IsPackaged(app) ? new("", "", false, false) : AppActionLauncher.ReadEntry(app); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { AppsActionStatus.Text = "The app's uninstall registration could not be read: " + ex.Message; return AppActionOutcome.Skipped; }
        if (entry is null) { AppsActionStatus.Text = $"{app.Name} is no longer registered. Read installed apps again to refresh the list."; return AppActionOutcome.Skipped; }
        var (plan, problem) = UninstallCommand.Plan(app, entry, AppActionLauncher.System32, File.Exists);
        if (plan is null)
        {
            AppsActionStatus.Text = problem!;
            if (!UninstallCommand.IsRmpcs(app) && Confirm(problem + "\n\nOpen Windows Settings > Apps > Installed apps instead? You can uninstall it there.") &&
                LaunchAppAction(new(UninstallCommand.SettingsPage, "", AppActionLauncher.System32), "Opened Windows Installed apps settings. No uninstaller started.", startsExternalAction: false))
            {
                AppsActionStatus.Text = $"Opened Windows Settings for {app.Name}. RMPCS did not start an uninstaller.";
                return AppActionOutcome.OpenedSettings;
            }
            return AppActionOutcome.Skipped;
        }
        if (!Confirm($"Start the uninstaller for {app.Name}?\n\nCommand:\n{plan.Display}\n\n" +
            "It runs as your normal Windows account, not as administrator. The app's own uninstaller opens, and if it needs administrator rights Windows asks you in its own prompt. " +
            "RMPCS doesn't choose options in it, run it silently or remove anything itself.\n\nClose the app and save your work first.", "Start uninstaller", true)) return AppActionOutcome.Skipped;
        if (!LaunchAppAction(plan, $"Started the uninstaller for {app.Name} as the signed-in user: {plan.Display}")) return AppActionOutcome.Skipped;
        AppsActionStatus.Text = $"The uninstaller for {app.Name} was started. Finish it in its own window. RMPCS will notice when {app.Name} leaves the installed-apps list.";
        _ = WatchUninstall(app);
        return AppActionOutcome.Started;
    }

    private bool LaunchAppAction(LaunchPlan plan, string log, bool startsExternalAction = true)
    {
        try { AppActionLauncher.Start(plan); if (startsExternalAction) appActionStarted = true; Log(log); return true; }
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception)
        { AppsActionStatus.Text="The app's removal could not be verified. Finish or close its own window, then choose Finished / next app. Read apps again to refresh the inventory.";Log("Uninstall registration check unavailable: "+ex.Message); }
        finally { if (ReferenceEquals(uninstallWatch, watch)) { uninstallWatch = null; } watch.Dispose(); }
    }

    private void ShowWingetUpdates(string output)
    {
        var report = WingetReport.Read(output); var (rows, skipped) = (report.Rows, report.Skipped);
        wingetUpdates = rows.DistinctBy(u=>u.Id).ToArray(); wingetReportTime = DateTime.UtcNow; RecordWingetReport(report);
        pickedUpdates.Clear();RefreshUpdateRows();
        ThirdPartyActionStatus.Text = rows.Count == 0
            ? (skipped > 0 ? $"WinGet listed updates, but RMPCS couldn't read {skipped} row(s) exactly, so none can be started from here. Use the report below or the app's own updater." : "No updates RMPCS can start from this report. The full report is below.")
            : $"{rows.Count} update(s) can be started from here." + (skipped > 0 ? $" {skipped} row(s) couldn't be read exactly and are left out; see the full report below." : "") + " Check apps and choose Update checked.";
        if(updateScope is not null)ThirdPartyActionStatus.Text=$"{ThirdPartyList.Items.Count} exact name/version matches for {updateScope.Length} checked app(s). Matches are not proof of identity; review each WinGet ID before choosing it. Missing matches do not mean the apps are current. Show all reported updates to review the complete list.";
    }

    private bool TryUpdate(WingetUpdate update)
    {
        if (TestMode) { ThirdPartyActionStatus.Text = "Isolated check: WinGet is not started."; return false; }
        if (DateTime.UtcNow - wingetReportTime > WingetReportLifetime) { ThirdPartyActionStatus.Text = "This list is more than 30 minutes old. Check for updates again first."; return false; }
        LaunchPlan plan;
        try { plan = WingetReport.UpgradePlan(AppActionLauncher.System32, update); }
        catch (ArgumentException) { ThirdPartyActionStatus.Text = "This package identifier can't be used safely. Update the app from its own updater."; return false; }
        if (!Confirm($"Update {update.Name} from {update.Installed} to {update.Available}?\n\nCommand:\n{plan.Display}\n\n" +
            "A console opens as your normal Windows account. WinGet checks the installer hash and opens it interactively. Read and answer any agreements yourself; RMPCS never accepts them. If administrator rights are needed, Windows asks in the installer's own prompt.\n\nClose the app and save your work first.\n\nVerify the WinGet ID above matches the app you intend to update.", "Start update")) return false;
        if (!LaunchAppAction(plan, $"Started WinGet as the signed-in user to update {update.Name} ({update.Id}): {plan.Display}")) return false;
        RecordUpdateStarted(update);
        ThirdPartyActionStatus.Text = $"WinGet was opened for {update.Name}. Finish or close its console and installer before moving to the next app. Check for updates again afterwards.";
        return true;
    }
}
