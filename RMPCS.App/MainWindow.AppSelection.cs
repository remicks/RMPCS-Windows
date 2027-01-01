using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal sealed class AppPickRow(InstalledApp app, bool picked, Action<AppPickRow> changed) : INotifyPropertyChanged
    {
        public InstalledApp App { get; } = app;
        public string Name => App.Name;
        public string Version => App.Version;
        public string Publisher => App.Publisher;
        public string Scope => App.Scope;
        public string Size => App.Size;
        public long? EstimatedBytes => App.EstimatedBytes;
        private bool selected = picked;
        public bool Picked { get => selected; set { if (selected == value) return; selected = value; PropertyChanged?.Invoke(this,new(nameof(Picked))); changed(this); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    internal sealed class UpdatePickRow(WingetUpdate update, bool picked, Action<UpdatePickRow> changed) : INotifyPropertyChanged
    {
        public WingetUpdate Update { get; } = update;
        public string Name => Update.Name;
        public string Id => Update.Id;
        public string Installed => Update.Installed;
        public string Available => Update.Available;
        private bool selected = picked;
        public bool Picked { get => selected; set { if (selected == value) return; selected = value; PropertyChanged?.Invoke(this,new(nameof(Picked))); changed(this); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    private readonly HashSet<string> pickedApps = new(StringComparer.Ordinal), pickedUpdates = new(StringComparer.Ordinal);
    private InstalledApp[]? updateScope;
    private bool batchingAppSelection;
#if DEVELOPMENT_CHECKS
    private int bulkSelectionRefreshCount;
#endif
    private void SelectVisibleRows(Action apply)
    {
        batchingAppSelection = true;
        try { apply(); }
        finally { batchingAppSelection = false; RefreshAppActions(); }
    }
    private InstalledApp? FocusedApp => (AppsList.SelectedItem as AppPickRow)?.App;
    private InstalledApp[] CheckedApps => installedApps.Where(a => pickedApps.Contains(a.Identity)).ToArray();
    private void AppPicked(AppPickRow row) { if(row.Picked)pickedApps.Add(row.App.Identity);else pickedApps.Remove(row.App.Identity);if(!batchingAppSelection)RefreshAppActions(); }
    private void UpdatePicked(UpdatePickRow row) { if(row.Picked)pickedUpdates.Add(row.Id);else pickedUpdates.Remove(row.Id);if(!batchingAppSelection)RefreshAppActions(); }
    private void AppsSelectVisible_Click(object sender,RoutedEventArgs e) => SelectVisibleRows(() => { foreach(var row in AppsList.Items.OfType<AppPickRow>())row.Picked=true; });
    private void AppsClearSelection_Click(object sender,RoutedEventArgs e) { pickedApps.Clear();FilterApps(); }
    private void UpdatesSelectVisible_Click(object sender,RoutedEventArgs e) => SelectVisibleRows(() => { foreach(var row in ThirdPartyList.Items.OfType<UpdatePickRow>())row.Picked=true; });
    private void UpdatesClearSelection_Click(object sender,RoutedEventArgs e) { pickedUpdates.Clear();RefreshUpdateRows(); }
    private void AppsSections_Changed(object sender,SelectionChangedEventArgs e)
    { if(ReferenceEquals(e.Source,AppsSections) && AppsUninstallButton is not null){RefreshAppActions();UpdateActivityPageSummary();} }
    private void RefreshAppActions()
    {
        if(AppsUninstallButton is null || AppsSelectionStatus is null || AppsCheckSelectedButton is null || ThirdPartyUpdateButton is null || AppsSections is null || AppActionNextButton is null)return;
#if DEVELOPMENT_CHECKS
        if (TestMode) bulkSelectionRefreshCount++;
#endif
        int apps=installedApps.Count(a=>pickedApps.Contains(a.Identity)), updates=wingetUpdates.Count(u=>pickedUpdates.Contains(u.Id));
        bool queue=activeAppAction is not null||appActionQueue.Count>0;
        AppsSelectionStatus.Text=$"{apps} checked · {AppsList.Items.Count} shown · {installedApps.Count} total";
        AppsReadButton.IsEnabled=appInventoryRead is null&&!busy;
        AppReadsStopButton.IsEnabled=appInventoryRead is not null||thirdPartyRead is not null;
        ThirdPartyButton.IsEnabled=thirdPartyRead is null&&!busy;
        AppsUninstallButton.IsEnabled=apps>0&&!busy&&activeAppAction is null&&appActionQueue.Count==0;
        AppsCheckSelectedButton.IsEnabled=apps>0&&!busy&&thirdPartyRead is null;
        ThirdPartyUpdateButton.IsEnabled=updates>0&&!busy&&activeAppAction is null&&appActionQueue.Count==0;
        AppsUninstallButton.Content=$"Uninstall checked ({apps})";ThirdPartyUpdateButton.Content=$"Update checked ({updates})";
        AppsUninstallButton.Visibility=AppsCheckSelectedButton.Visibility=AppsSections.SelectedIndex==0&&!queue?Visibility.Visible:Visibility.Collapsed;
        LeftoverRemoveButton.Visibility=AppsSections.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        LeftoverRemoveButton.IsEnabled=!busy; // Opens a read-only safety notice; no shell removal.
        AppsActionStatus.Visibility=AppsSections.SelectedIndex>=2||AppsActionStatus.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        ThirdPartyActionStatus.Visibility=AppsSections.SelectedIndex is 2 or 4?Visibility.Visible:Visibility.Collapsed;
        ThirdPartyButton.Visibility=ThirdPartyUpdateButton.Visibility=AppsSections.SelectedIndex==2&&!queue?Visibility.Visible:Visibility.Collapsed;
        AppActionNextButton.Visibility=AppActionCancelButton.Visibility=queue?Visibility.Visible:Visibility.Collapsed;
        AppActionNextButton.IsEnabled=!busy;AppActionNextButton.Content=activeAppAction is null?"Next app":"Finished / next app";
        AppQueueStatus.Text=activeAppAction is null?(appActionQueue.Count>0?$"{appActionQueue.Count} app(s) waiting for review.":"Each app needs your confirmation.") :
            activeAppActionOutcome == AppActionOutcome.OpenedSettings
                ? $"Windows Settings opened for {activeAppAction.Name}; no uninstaller started. Review or close Settings, then choose Finished / next app. {appActionQueue.Count} app(s) waiting."
                : $"Finish or close {activeAppAction.Name}'s window, then choose Finished / next app. {appActionQueue.Count} app(s) waiting.";
    }
    private void RefreshUpdateRows()
    {
        var rows=wingetUpdates.Where(u=>updateScope is null||updateScope.Any(a=>a.Name.Equals(u.Name,StringComparison.OrdinalIgnoreCase)&&a.Version.Equals(u.Installed,StringComparison.OrdinalIgnoreCase)));
        ThirdPartyList.ItemsSource=rows.Select(u=>new UpdatePickRow(u,pickedUpdates.Contains(u.Id),UpdatePicked)).ToArray();RefreshAppActions();
    }
    private void AppsCheckSelected_Click(object sender,RoutedEventArgs e)
    {
        if(busy||thirdPartyRead is not null)return;
        updateScope=CheckedApps;
        if(updateScope.Length==0){AppsActionStatus.Text="Check at least one app first.";return;}
        AppsSections.SelectedIndex=2;ThirdPartyUpdates_Click(sender,e);
    }
    private void AllUpdates_Click(object sender,RoutedEventArgs e) { updateScope=null;RefreshUpdateRows();ThirdPartyActionStatus.Text="Showing every update in the last WinGet report. Check the apps you want to update."; }
}
