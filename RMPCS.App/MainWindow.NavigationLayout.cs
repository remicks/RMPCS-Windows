using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    private double navigationWidth=NavigationLayout.DefaultWidth;
    private bool careRunning;
    private void InitializeNavigationLayout()
    {
        navigationWidth=TestMode?NavigationLayout.DefaultWidth:SettingsStore.LoadNavigationWidth();
        FooterVersion.Text="v"+AppVersion;FooterVersion.ToolTip="Rusty's PC Toolkit / RMPCS "+AppVersion;
    }
    private void NavigationLayout_Loaded(object sender,RoutedEventArgs e)
    {
        if(sender is not Grid layout)return;
        layout.ColumnDefinitions[0].Width=new GridLength(navigationWidth);
        AlignNavigationResults();RefreshCarePauseControls();
    }
    private void NavigationResize_Delta(object sender,DragDeltaEventArgs e)=>CaptureNavigationWidth(false);
    private void NavigationResize_Completed(object sender,DragCompletedEventArgs e)=>QueueNavigationSave();
    private void NavigationResize_KeyUp(object sender,System.Windows.Input.KeyEventArgs e)
    {if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right)QueueNavigationSave();}
    private void QueueNavigationSave()=>Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>CaptureNavigationWidth(true)));
    private void NavigationPane_SizeChanged(object sender,SizeChangedEventArgs e)
    {if(IsLoaded)CaptureNavigationWidth(false);}
    private void CaptureNavigationWidth(bool save)
    {
        if(sidebarVisual || MainTabs.Template.FindName("NavigationLayout",MainTabs) is not Grid layout)return;
        navigationWidth=NavigationLayout.Width(layout.ColumnDefinitions[0].ActualWidth);
        AlignNavigationResults();
        if(save && !TestMode)SettingsStore.SaveNavigationWidth(navigationWidth);
    }
    private void AlignNavigationResults()
    {
        if(ResultsPanel is null)return;
        ResultsPanel.Margin=sidebarVisual?new Thickness(0):new Thickness(navigationWidth+NavigationLayout.DividerWidth,10,0,0);
        ReserveResultsSpace();
    }
    private void SetCareRunning(bool value){careRunning=value;RefreshCarePauseControls();}
}
