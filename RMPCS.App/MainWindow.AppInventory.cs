using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private IReadOnlyList<InstalledApp> installedApps = [];
    private CancellationTokenSource? appInventoryRead, thirdPartyRead;
    private async void AppsRead_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || busy || appInventoryRead is not null) return;
        appInventoryRead = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        AppsReadButton.IsEnabled = false; RefreshAppActions(); AppsStatus.Text = "Reading registered apps. No apps are launched or changed.";
        try
        {
            var result = await InstalledAppsReader.Read(appInventoryRead.Token);
            installedApps = result.Apps; FilterApps(); RememberInstalledApps(result.Apps, result.UnreadableLocations == 0 && !result.Limited && result.Skipped == 0);
            AppsStatus.Text = $"{result.Apps.Count:N0} entries; {result.Skipped} unreadable entries skipped. " + (result.UnreadableLocations > 0 ? $"PARTIAL: {result.UnreadableLocations} registry locations could not be read. " : "") + (result.Limited ? "Partial inventory: an entry limit was reached. " : "") + result.PackageNote +
                " Desktop sizes are registry estimates, not measured use. Portable/unregistered apps can be absent; entries can be stale or duplicated. Nothing is uploaded.";
        }
        catch (OperationCanceledException) { AppsStatus.Text = "App inventory stopped."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception) { AppsStatus.Text = "Inventory unavailable: " + ex.Message; }
        finally { appInventoryRead.Dispose(); appInventoryRead = null; AppsReadButton.IsEnabled = true;RefreshAppActions(); }
    }
    private void AppsFilter_Changed(object sender, TextChangedEventArgs e) { if (AppsList is not null) FilterApps(); }
    private void FilterApps()
    {
        pickedApps.IntersectWith(installedApps.Select(a=>a.Identity));
        AppsList.ItemsSource=installedApps.Where(a=>a.Matches(AppsFilter.Text)).Select(a=>new AppPickRow(a,pickedApps.Contains(a.Identity),AppPicked)).ToArray();
        RefreshAppActions();
    }
    private void AppsSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (AppsDetails is null) return;
        AppsDetails.Text = FocusedApp is InstalledApp app ? $"{app.Name}\nVersion: {app.Version}\nReported publisher: {app.Publisher}\nScope: {app.Scope}\nSource: {app.Source}\nReported size: {app.Size}\nReported install date: {app.InstallDate}\nInstall location: {app.Location}\nIdentity: {app.Identity}\n\nThese values are supplied by installed software; publisher text is not a signature check." : "Select an app to review its full details.";
        RefreshAppActions();
    }
    private async void ThirdPartyUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || thirdPartyRead is not null) return;
        if (!Confirm("Check available app updates using WinGet's configured winget source?\n\nThis contacts that package source and may refresh WinGet's metadata/logs. The provider sees your connection and package queries. Checking installs nothing and accepts no agreements; you can then choose one app at a time to update.")) return;
        if(ReferenceEquals(sender,ThirdPartyButton))updateScope=null;
        thirdPartyRead = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        wingetUpdates = []; pickedUpdates.Clear(); wingetCheckedUtc = null; ThirdPartyList.ItemsSource = null;RefreshAppActions();
        ThirdPartyButton.IsEnabled = false; ThirdPartyStatus.Text = "Asking WinGet for available updates. No installers will run."; ThirdPartyActionStatus.Text = "Checking…";
        try { var report = await Task.Run(() => ThirdPartyUpdates.Read(thirdPartyRead.Token)); ThirdPartyStatus.Text = report.Text; ShowWingetUpdates(report.Output); if (report.Output.Length > 0) wingetCheckedUtc = DateTime.UtcNow; }
        catch (OperationCanceledException) { ThirdPartyStatus.Text = "Update report stopped."; ThirdPartyActionStatus.Text = ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Security.SecurityException) { ThirdPartyStatus.Text = "Report unavailable: " + ex.Message; ThirdPartyActionStatus.Text = ""; }
        finally { thirdPartyRead.Dispose(); thirdPartyRead = null; ThirdPartyButton.IsEnabled = true;RefreshAppActions(); }
    }
    private void AppReadsStop_Click(object sender, RoutedEventArgs e) { appInventoryRead?.Cancel(); thirdPartyRead?.Cancel(); }
}
