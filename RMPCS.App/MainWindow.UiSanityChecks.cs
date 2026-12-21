using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal async Task VerifyUiSanityAsync(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Isolated UI checks only.");
        int checks=0, renders=0;
        void Check(bool ok,string text){if(!ok)throw new InvalidDataException(text);checks++;}
        string folder=Path.Combine(Path.GetDirectoryName(output)!,"ui-sanity-1.0.5");Directory.CreateDirectory(folder);
        var original=preferences;double width=Width,height=Height;int page=MainTabs.SelectedIndex;
        var apps=installedApps;string filter=AppsFilter.Text;var selected=pickedApps.ToArray();
        async Task Render(string name)
        {
            await Task.Delay(25);UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(this);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(folder,name+".png"));encoder.Save(stream);renders++;
        }
        void Footer(Button button,string name)
        {
            Check(button.IsVisible,name+" action is visible");
            var point=button.TranslatePoint(new Point(),this);
            Check(point.Y>=0&&point.Y+button.ActualHeight<=ActualHeight&&point.X>=0&&point.X+button.ActualWidth<=ActualWidth,name+" action fits the window");
        }
        try
        {
            ActivityLogSection.IsExpanded=false;
            installedApps=Enumerable.Range(0,35).Select(i=>new InstalledApp(i==0?"Alpha":i==1?"Beta":"Fixture app "+i,"1.0","Fixture publisher","This user","Desktop / 64-bit registry",@"C:\Fixture",100,"fixture-"+i)).ToArray();
            pickedApps.Clear();AppsFilter.Text="";FilterApps();MainTabs.SelectedIndex=12;AppsSections.SelectedIndex=0;UpdateLayout();
            Check(!AppsUninstallButton.IsEnabled,"uninstall requires explicit checkbox selection");
            ((AppPickRow)AppsList.Items[0]).Picked=true;((AppPickRow)AppsList.Items[1]).Picked=true;
            Check(CheckedApps.Length==2&&AppsUninstallButton.IsEnabled,"multiple apps can be checked");
            AppsList.ScrollIntoView(AppsList.Items[0]);UpdateLayout();
            IEnumerable<DependencyObject> Visuals(DependencyObject parent){for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var sub in Visuals(child))yield return sub;}}
            var checkbox=Visuals(AppsList).OfType<CheckBox>().First(c=>c.DataContext is AppPickRow r&&r.App.Identity=="fixture-0");
            var toggle=(System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.CheckBoxAutomationPeer(checkbox).GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
            toggle.Toggle();Check(CheckedApps.Length==1,"rendered checkbox toggles selection through its two-way binding");toggle.Toggle();Check(CheckedApps.Length==2,"rendered checkbox can restore a checked app");
            AppsFilter.Text="Beta";Check(AppsList.Items.Count==1&&CheckedApps.Length==2,"filtering preserves hidden checked identities");
            AppsFilter.Text="";Check(AppsList.Items.OfType<AppPickRow>().Count(r=>r.Picked)==2,"checked states return when search is cleared");
            installedApps=Enumerable.Range(0,1_200).Select(i=>new InstalledApp("Bulk fixture "+i,"1.0","Fixture publisher","This user","Desktop / 64-bit registry",@"C:\Fixture",100,"bulk-"+i)).ToArray();
            pickedApps.Clear();FilterApps();
            int refreshBefore = bulkSelectionRefreshCount;
            AppsSelectVisible_Click(this,new());
            Check(CheckedApps.Length==1_200&&bulkSelectionRefreshCount-refreshBefore==1,"select visible on 1,200 apps tallies once");
            AppsUninstall_Click(this,new());Check(!appActionStarted&&uninstallWatch is null&&AppsActionStatus.Text.Contains("not started"),"test mode never starts a checked uninstaller");
            installedApps=Enumerable.Range(0,35).Select(i=>new InstalledApp(i==0?"Alpha":i==1?"Beta":"Fixture app "+i,"1.0","Fixture publisher","This user","Desktop / 64-bit registry",@"C:\Fixture",100,"fixture-"+i)).ToArray();
            pickedApps.Clear();FilterApps();
            ShowWingetUpdates("Name     Id              Version  Available Source\n---------------------------------------------------\nAlpha    Fixture.Alpha   1.0      2.0       winget\nBeta     Fixture.Beta    1.0      2.0       winget\n");
            AppsSections.SelectedIndex=2;((UpdatePickRow)ThirdPartyList.Items[0]).Picked=true;((UpdatePickRow)ThirdPartyList.Items[1]).Picked=true;
            Check(pickedUpdates.Count==2&&ThirdPartyUpdateButton.IsEnabled,"multiple exact-ID update rows can be checked");
            ThirdPartyUpdate_Click(this,new());Check(!appActionStarted&&ThirdPartyActionStatus.Text.Contains("not started"),"test mode never launches checked updates");
            updateScope=[installedApps[0]];RefreshUpdateRows();Check(ThirdPartyList.Items.Count==1&&((UpdatePickRow)ThirdPartyList.Items[0]).Id=="Fixture.Alpha","checked-app view uses exact name and version matches only");
            AllUpdates_Click(this,new());Check(ThirdPartyList.Items.Count==2,"full update report remains reachable");
            activeAppAction=new("Fixture current",App:installedApps[0]);appActionQueue.Enqueue(new("Fixture next",App:installedApps[1]));RefreshAppActions();
            Check(!AppsUninstallButton.IsEnabled&&!ThirdPartyUpdateButton.IsEnabled,"an active external app blocks another action batch");
            activeAppActionOutcome=AppActionOutcome.OpenedSettings;RefreshAppActions();
            Check(AppQueueStatus.Text.Contains("no uninstaller started")&&!AppQueueStatus.Text.Contains("uninstaller or installer"),"opening Settings is shown distinctly from launching an app");
            using (var cancelUpdateFixture = new CancellationTokenSource())
            {
                SetUpdateCancellation(cancelUpdateFixture);
                Check(CancelUpdateButton.Visibility==Visibility.Visible&&CancelUpdateButton.IsEnabled,"update cancel is offered while work can be stopped");
                CancelUpdate_Click(this,new());
                Check(cancelUpdateFixture.IsCancellationRequested&&!CancelUpdateButton.IsEnabled,"cancel signals current work exactly before setup");
                SetUpdateCancellation(null);
                Check(CancelUpdateButton.Visibility==Visibility.Collapsed,"no Cancel UI at or after setup handoff");
            }
            AppActionNext_Click(this,new());Check(activeAppAction is not null&&appActionQueue.Count==1&&!appActionStarted,"test mode cannot advance or launch a queue");
            AppActionCancel_Click(this,new());Check(appActionQueue.Count==0&&activeAppAction is not null,"stopping the queue preserves the active external app state");activeAppAction=null;RefreshAppActions();
            foreach(var size in new[]{(1320d,820d),(960d,620d)})
            {
                Width=size.Item1;Height=size.Item2;
                for(int i=0;i<AppPreferences.Pages.Length;i++)
                {
                    MainTabs.SelectedIndex=i;UpdateLayout();
                    Check(MainTabs.IsVisible&&ResultsPanel.IsVisible,"category reachable: "+AppPreferences.Pages[i]);
                    await Render($"{(int)Width}-{AppPreferences.Pages[i]}");
                    var tools=i switch{1=>CareToolTabs,7=>DiagnosticTools,8=>RecoveryTools,9=>DriveTools,10=>FileToolTabs,12=>AppsSections,_=>null};
                    if(tools is not null)for(int section=0;section<tools.Items.Count;section++)
                    {
                        tools.SelectedIndex=section;UpdateLayout();Check(((TabItem)tools.SelectedItem).IsSelected,"tool selected: "+i+"/"+section);
                        await Render($"{(int)Width}-{AppPreferences.Pages[i]}-{section}");
                    }
                }
                MainTabs.SelectedIndex=12;AppsSections.SelectedIndex=0;UpdateLayout();Footer(AppsUninstallButton,"uninstall");
                Check(AppsList.ActualHeight>=70&&AppsList.TranslatePoint(new Point(0,AppsList.ActualHeight),this).Y<=AppsActionFooter.TranslatePoint(new Point(),this).Y,"app selection table remains above the fixed actions at minimum height");
                AppsList.ScrollIntoView(AppsList.Items[^1]);UpdateLayout();Footer(AppsUninstallButton,"uninstall after scrolling");
                AppsSections.SelectedIndex=2;UpdateLayout();Footer(ThirdPartyUpdateButton,"updates");
                MainTabs.SelectedIndex=10;FileToolTabs.SelectedIndex=1;UpdateLayout();
                Check(DuplicateFiles.IsVisible,"duplicate selection table remains reachable");
                MainTabs.SelectedIndex=2;UpdateLayout();Check(ScheduleSaveFooter.IsVisible,"schedule save stays outside content scroll");
            }
            foreach(var where in new[]{HealthSummary.RestartWhere,HealthSummary.DriveWhere,HealthSummary.SpaceWhere,HealthSummary.CrashWhere,HealthSummary.StartupWhere,HealthSummary.AppsWhere})
            {
                var step=HealthSummary.StepFor(new("Fixture",HealthLevel.Watch,"Fixture",where))!;
                Check(OpenHealthStep(step)&&FindName(step.Control) is FrameworkElement {IsVisible:true},"overview next step reveals its tool: "+step.Control);
            }
            AppsClearSelection_Click(this,new());Check(pickedApps.Count==0&&!AppsUninstallButton.IsEnabled,"clearing checks disables uninstall");
            ShowWingetUpdates("");Check(pickedUpdates.Count==0&&!ThirdPartyUpdateButton.IsEnabled,"empty reports clear update checks and disable action");
        }
        finally
        {
            activeAppAction=null;appActionQueue.Clear();pickedApps.Clear();foreach(string key in selected)pickedApps.Add(key);installedApps=apps;AppsFilter.Text=filter;FilterApps();
            updateScope=null;pickedUpdates.Clear();wingetUpdates=[];RefreshUpdateRows();Width=width;Height=height;MainTabs.SelectedIndex=page;preferences=original;
        }
        File.WriteAllText(output,$"{checks} UI sanity checks passed; {renders} WPF renders across all 13 categories and tool tabs, normal and minimum sizes. Fixture data only; no app reads, uninstallers, installers, scans, maintenance or preference writes.\n");
    }
}
