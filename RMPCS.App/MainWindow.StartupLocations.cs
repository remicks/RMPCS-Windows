using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RMPCS.Core;
namespace RMPCS.App;

public partial class MainWindow
{
    private readonly HashSet<string> editableStartupLocations=new(StringComparer.Ordinal);
    private IReadOnlyList<StartupLocationItem> startupInventoryItems=[];
    private bool startupLocationsReady;
    private void StartupOptions_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (StartupRunOptions is not null) StartupRunOptions.MaxHeight = Math.Clamp(StartupRunHost.ActualHeight * .42, 40, 220);
        if (StartupOtherOptions is not null) StartupOtherOptions.MaxHeight = Math.Clamp(StartupOtherHost.ActualHeight * .42, 40, 220);
    }
    private string StartupLocation => (StartupLocationTabs?.SelectedItem as TabItem)?.Tag as string ?? "User64";
    private bool StartupRunLocation => StartupLocation is "User64" or "Machine64" or "Machine32";
    private void InitializeStartupLocations()
    {startupLocationsReady=true;StartupLocationTabs.SelectedIndex=0;RefreshStartupEditMode();FilterStartupInventory();}
    private void RefreshStartupEditMode()
    {
        bool editing=editableStartupLocations.Contains(StartupLocation);
        CanChangeStartup=editing && admin && !busy && !readingStartup;
        if(StartupEditableChoice is null || StartupModeStatus is null)return;
        StartupEditableChoice.IsChecked=editing;StartupEditableChoice.IsEnabled=!busy&&!readingStartup;
        StartupModeStatus.Text=editing?"Editable":"Read-only";StartupEditableChoice.ToolTip="Enable editing only for this location. Every change asks for confirmation; other tabs retain their own mode.";
    }
    private void StartupEditable_Click(object sender,RoutedEventArgs e)
    {
        if(busy||readingStartup){RefreshStartupEditMode();return;}
        if(StartupEditableChoice.IsChecked==true)editableStartupLocations.Add(StartupLocation);else editableStartupLocations.Remove(StartupLocation);
        RefreshStartupEditMode();
    }
    private void StartupLocation_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(!startupLocationsReady || !ReferenceEquals(e.Source,StartupLocationTabs))return;
        StartupRunHost.Visibility=StartupRunLocation?Visibility.Visible:Visibility.Collapsed;
        StartupOtherHost.Visibility=StartupRunLocation?Visibility.Collapsed:Visibility.Visible;
        StartupInventoryWindowsTasks.Visibility=StartupLocation=="Tasks"?Visibility.Visible:Visibility.Collapsed;
        RefreshStartupEditMode();FilterStartupInventory();
        if(!busy&&!TestMode)RefreshSelectedStartupLocation();
    }
    private void RefreshSelectedStartupLocation()
    {if(StartupRunLocation)RefreshStartupApps();else StartupInventory_Click(this,new RoutedEventArgs());}
    private void StartupWindowsTasks_Click(object sender,RoutedEventArgs e)
    {if(!TestMode&&!busy)StartupInventory_Click(sender,e);}
    private void StartupTable_SizeChanged(object sender,SizeChangedEventArgs e)
    {
        if(sender is not DataGrid grid || grid.Columns.Count==0)return;
        grid.Columns[0].MinWidth=140;
        if(grid.Columns.Count==3){grid.Columns[1].Visibility=grid.ActualWidth<580?Visibility.Collapsed:Visibility.Visible;grid.Columns[2].Width=grid.ActualWidth<580?110:135;}
    }
    private void FilterStartupInventory()
    {
        if(StartupInventoryList is null)return;
        StartupInventoryList.ItemsSource=startupInventoryItems.Where(item=>MatchesStartupLocation(item,StartupLocation)).ToArray();
    }
    private static bool MatchesStartupLocation(StartupLocationItem item,string location)=>(location=="Approvals" ? item.Edit?.Kind=="RunApproval" || item.Edit is null && item.Location.StartsWith("Registry Run",StringComparison.Ordinal) : item.Edit?.Kind!="RunApproval" && item.Edit?.Scope==location) || item.Edit is null && (location=="UserFolder" && item.Location=="Startup folder (this user)" || location=="CommonFolder" && item.Location=="Startup folder (all users)" || location=="Tasks" && item.Location.StartsWith("Scheduled task",StringComparison.Ordinal));
    private async void StartupLocationToggle_Click(object sender,RoutedEventArgs e)
    {
        if(sender is not CheckBox toggle || toggle.DataContext is not StartupLocationItem { Edit: {} snapshot } item)return;
        bool requested=toggle.IsChecked==true;toggle.SetCurrentValue(ToggleButton.IsCheckedProperty,item.Enabled);
        if(TestMode || !CanChangeStartup || !item.CanEdit || !MatchesStartupLocation(item,StartupLocation) || requested==snapshot.Enabled)return;
        string effects=snapshot.Kind=="Task"?"Only the task's enabled state changes. Triggers, actions and credentials stay intact. Enabling makes it eligible to run automatically under those triggers; a running instance will not be stopped.":"Only Windows startup approval changes. The shortcut or Run command stays in place; nothing is launched now. Windows and app policies can still affect startup.";
        if(!Confirm($"Turn {(requested?"on":"off")} '{item.Name}'?\n{item.Location}\n\n{item.Target}\n\n{effects}\n\nA protected record of the original state is kept. Change only entries you recognize."))return;
        SetBusy(true);
        try{await Task.Run(()=>StartupLocationEditor.Change(snapshot,requested));pendingStartupChangeMessage="Startup state changed and verified.";}
        catch(Exception ex)when(ex is not OutOfMemoryException){pendingStartupChangeMessage="Startup change could not be confirmed: "+ex.Message;}
        finally{SetBusy(false);StartupInventory_Click(this,new RoutedEventArgs());}
    }
}
