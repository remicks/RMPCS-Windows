using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    internal void VerifyStartupManagerUi(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Isolated UI checks only.");
        int checks=0;void Check(bool ok,string text){if(!ok)throw new InvalidDataException(text);checks++;}
        var initial=preferences;int tab=MainTabs.SelectedIndex,location=StartupLocationTabs.SelectedIndex;
        double originalHeight=Height,originalWidth=Width;
        var originalItems=startupInventoryItems;var originalModes=editableStartupLocations.ToArray();
        try
        {
            editableStartupLocations.Clear();MainTabs.SelectedIndex=3;
            foreach(string key in StartupEditorPolicy.Locations)
            {
                StartupLocationTabs.SelectedIndex=Array.IndexOf(StartupEditorPolicy.Locations,key);RefreshStartupEditMode();
                Check(StartupEditableChoice.IsChecked==false&&!CanChangeStartup,"each tab begins read-only");
                Check((StartupRunHost.Visibility==Visibility.Visible)==StartupRunLocation,"each location shows its corresponding grid");
                StartupEditableChoice.IsChecked=true;StartupEditable_Click(this,new());
                Check(editableStartupLocations.Contains(key),"every category can opt into editing");
                StartupEditableChoice.IsChecked=false;StartupEditable_Click(this,new());
            }
            StartupLocationTabs.SelectedIndex=0;StartupEditableChoice.IsChecked=true;StartupEditable_Click(this,new());
            StartupLocationTabs.SelectedIndex=1;Check(StartupEditableChoice.IsChecked==false,"editing one location does not unlock another");
            StartupLocationTabs.SelectedIndex=0;Check(StartupEditableChoice.IsChecked==true,"location edit mode survives tab switches in this session");
            var snapshot=new StartupEditSnapshot("Task","Tasks",@"\Vendor\Example",new string('A',64),true,null);
            startupInventoryItems=[new("Example task","Scheduled task (at sign-in)",@"C:\Example\app.exe","On",snapshot),new("Protected task","Scheduled task (at startup)","Windows task","On",snapshot with{Name=@"\Microsoft\Windows\Protected",Allowed=false}),new("Example shortcut","Startup folder (this user)",@"C:\Example\app.exe","On",snapshot with{Kind="Folder",Scope="UserFolder",Name="Example.lnk"})];
            StartupLocationTabs.SelectedIndex=5;FilterStartupInventory();
            Check(StartupInventoryList.Items.Count==2&&((StartupLocationItem)StartupInventoryList.Items[1]).CanEdit==false,"tasks filter correctly and protected tasks cannot be edited");
            var toggle=new CheckBox{DataContext=startupInventoryItems[0],IsChecked=false};StartupLocationToggle_Click(toggle,new());
            Check(toggle.IsChecked==true&&!busy,"test/locked location switches revert without mutation");
            StartupLocationTabs.SelectedIndex=3;FilterStartupInventory();Check(StartupInventoryList.Items.Count==1,"startup folder has its own filtered tab");
            startupInventoryItems=startupInventoryItems.Append(new StartupLocationItem("Windows startup approval","Registry Run (this user)","Example command","On",snapshot with{Kind="RunApproval",Scope="User64",Name="Example"})).ToArray();
            StartupLocationTabs.SelectedIndex=6;FilterStartupInventory();Check(StartupInventoryList.Items.Count==1&&((StartupLocationItem)StartupInventoryList.Items[0]).Edit?.Kind=="RunApproval","Windows approval states have their own editable category without mixing task or folder rows");
            string xml="<Task><Settings><Enabled>true</Enabled></Settings><Actions><Exec><Command>app.exe</Command></Exec></Actions></Task>";
            Check(StartupLocationEditor.TaskFingerprint(xml)==StartupLocationEditor.TaskFingerprint(xml.Replace("true","false")),"task enabled changes leave the task definition fingerprint stable");
            Check(StartupLocationEditor.TaskFingerprint(xml)!=StartupLocationEditor.TaskFingerprint(xml.Replace("app.exe","other.exe")),"changed task action is detected");
            bool refused=false;try{StartupLocationEditor.TaskFingerprint("<!DOCTYPE Task [<!ENTITY x 'test'>]><Task>&x;</Task>");}catch(System.Xml.XmlException){refused=true;}
            Check(refused,"task definitions cannot expand DTD entities");
            Check(FindName("BackButton") is null&&FindName("SidebarBackButton") is null&&FindName("AdminStatus") is null,"redundant Back buttons and administrator label are absent");
            MainTabs.ApplyTemplate();Check(MainTabs.Template.FindName("NavSidebar",MainTabs) is Button,"sidebar mode action belongs to navigation footer");
            MainTabs.SelectedIndex=5;ActivityLogSection.IsExpanded=false;Height=620;Width=960;UpdateLayout();
            Check(SettingsSaveFooter.Parent==SettingsLayout&&SettingsScroll.Parent==SettingsLayout&&Grid.GetRow(SettingsSaveFooter)>Grid.GetRow(SettingsScroll) && SettingsLayout.RowDefinitions[Grid.GetRow(SettingsScroll)].Height.IsStar && SettingsLayout.RowDefinitions[Grid.GetRow(SettingsSaveFooter)].Height.IsAuto,"save footer is outside the scroll viewport");
            double y=SaveSettingsButton.TranslatePoint(new Point(),this).Y;
            SettingsScroll.ScrollToEnd();UpdateLayout();
            Check(Math.Abs(SaveSettingsButton.TranslatePoint(new Point(),this).Y-y)<1&&SaveSettingsButton.IsVisible&&y+SaveSettingsButton.ActualHeight<ActualHeight,"save remains visible while settings scroll at minimum desktop size");
            SettingsScroll.ScrollToHome();UpdateLayout();
            FontChoice.SelectedItem="Sora";ConfirmExitChoice.IsChecked=true;
            SaveSettingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(preferences.UiFont=="Sora"&&preferences.ConfirmExit,"fixed Save settings applies appearance and general choices through the original save path");
            SetBusy(true);Check(!SaveSettingsButton.IsEnabled&&!CanChangeStartup,"busy state blocks settings saves and startup writes");SetBusy(false);
            Height=originalHeight;Width=originalWidth;UpdateLayout();
            void Shot(string suffix)
            {UpdateLayout();Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);UpdateLayout();if(MainTabs.SelectedIndex==3)Check((StartupRunLocation?StartupEntries:StartupInventoryList).Columns[0].ActualWidth>=200,"startup entry names retain a readable column after resizing");var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(this);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.ChangeExtension(output,suffix+".png"));encoder.Save(file);}
            Shot("settings");MainTabs.SelectedIndex=3;StartupLocationTabs.SelectedIndex=5;FilterStartupInventory();Shot("tasks");
            StartupLocationTabs.SelectedIndex=0;StartupEntries.ItemsSource=new[]{new StartupItem(StartupPolicy.Id("User64","Example app","S-1-5-21-1"),"Example app",@"C:\Example\app.exe --startup","User64",true,false,"S-1-5-21-1")};Shot("run");
        }
        finally
        {
            SetBusy(false);Height=originalHeight;Width=originalWidth;preferences=initial;PutPreferenceControls();ApplyPreferences();
            startupInventoryItems=originalItems;editableStartupLocations.Clear();foreach(string key in originalModes)editableStartupLocations.Add(key);
            StartupLocationTabs.SelectedIndex=location;RefreshStartupEditMode();FilterStartupInventory();MainTabs.SelectedIndex=tab;
        }
        File.WriteAllText(output,$"{checks} startup tabs/edit-mode and fixed-settings-footer UI checks passed. Synthetic entries only; no registry edits, scheduled-task changes, shortcut changes or preferences saved.\n");
    }
}
