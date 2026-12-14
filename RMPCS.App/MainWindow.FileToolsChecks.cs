using System.IO;
using System.Windows;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    internal void VerifyFileToolsUi(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Isolated UI checks only.");int checks=0;void Check(bool ok,string what){if(!ok)throw new InvalidDataException(what);checks++;}
        var initial=preferences;var plan=SelectedPlan();int tab=MainTabs.SelectedIndex;
        checks+=VerifyVersion01410Ui();
        checks+=VerifyAppActionsUi();
        checks+=VerifyCleanupFindersUi();
        checks+=VerifyVersion0153Ui();
        checks+=VerifyVersion0154Ui();
        checks+=VerifyVersion0155Ui();
        checks+=VerifyVersion0156Ui();
        checks+=VerifyVersion0157Ui();
        checks+=VerifyVersion101Ui();checks+=VerifyVersion107Ui();checks+=VerifyVersion108Ui();checks+=VerifyVersion1012Ui();
        MainTabs.SelectedIndex=Array.IndexOf(AppPreferences.Pages,"FileCleanup");UpdateLayout();
        Check(MainTabs.SelectedIndex==10&&FileCleanupPanel.IsVisible,"Disk cleanup appears in its own page");
        Check(duplicateScan is null&&DuplicateFiles.Items.Count==0&&cacheRows.Count==7&&cacheRows.All(r=>!r.Selected&&r.Preview is null),"file cleanup starts without a scan or preselected files/apps");
        DuplicateScan_Click(this,new RoutedEventArgs());DuplicateRemove_Click(this,new RoutedEventArgs());CacheScan_Click(this,new RoutedEventArgs());CacheClean_Click(this,new RoutedEventArgs());ExportSettings_Click(this,new RoutedEventArgs());ImportSettings_Click(this,new RoutedEventArgs());
        Check(!busy&&fileWorkCancel is null&&preferences==initial&&SelectedPlan()==plan,"test mode cannot scan, delete, launch dialogs or save preferences through file-tool handlers");
        SetBusy(true);Check(!FileCleanupPanel.IsEnabled&&StopButton.IsEnabled,"shared operation gate disables cleanup controls while retaining cancellation");SetBusy(false);
        Check(FileCleanupPanel.IsEnabled&&BackupCustomCommands.IsChecked!=true,"idle controls recover and custom command transfers default off");
        var fake=new CacheApp("fixture","Current process",[System.Diagnostics.Process.GetCurrentProcess().ProcessName],"unused","electron");Check(!AppCacheService.Closed(fake),"running-app guard fails closed without terminating a process");
        Check(SettingsBackup.Import(SettingsBackup.Export(initial,AppVersion)).TrayMenu.Custom.Length==0,"installed/portable settings helpers share the same default-safe format");
        RevealToolTab(DuplicateFiles);UpdateLayout();
        DuplicateFiles.ItemsSource=new[]{new DuplicateRow(new DuplicateEntry("fixture","fixture",@"C:\Example\Photos\copy.jpg",@"C:\Example\Photos\original.jpg",1024))};Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);UpdateLayout();Check(DuplicateFiles.Columns.All(c=>c.ActualWidth>=60),"duplicate path and selection columns remain readable");
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(this);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var file=File.Create(Path.ChangeExtension(output,".png")))encoder.Save(file);
        DuplicateFiles.ItemsSource=null;MainTabs.SelectedIndex=tab;File.WriteAllText(output,$"{checks} backup/duplicate/cache UI checks passed. Synthetic state only; no personal-file scanning, real cache cleanup, backup save/restore, process termination, driver installation or maintenance performed.\n");
    }
}
