using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    private CancellationTokenSource? fileWorkCancel;
    private DuplicateScan? duplicateScan;
    internal sealed class DuplicateRow(DuplicateEntry entry){public bool Selected{get;set;}public DuplicateEntry Entry{get;}=entry;public string File=>Entry.Path;public string Keep=>Entry.KeepPath;public string Size=>$"{Entry.Bytes/1048576d:N2} MiB";}
    private sealed class CacheRow(CacheApp app){public bool Selected{get;set;}public CacheApp App{get;}=app;public string Name=>App.Name;public string Result{get;set;}="Not scanned";public CachePreview? Preview{get;set;}}
    private List<CacheRow> cacheRows=[];
    private void CacheReview_Click(object sender,RoutedEventArgs e)
    {
        if(CacheApps.SelectedItem is not CacheRow row){CacheReviewText.Text="Select an app row first.";return;}
        var text=new System.Text.StringBuilder(row.Name+"\n\n"+AppCacheLayout.Explanation(row.App.Kind)+"\n\n");
        if(row.Preview is not CachePreview preview){CacheReviewText.Text=text+"No current preview. Select this app's checkbox and run Preview selected app caches.";return;}
        text.AppendLine($"{preview.Files:N0} eligible files; {DiskUsage.Size(preview.Bytes)} logical size. Skipped: {preview.Skipped:N0}. "+(preview.Limited?"PARTIAL scan. ":""));
        text.AppendLine("Only files whose creation and write times are both older than seven days qualify. Actual freed space may differ. Cleanup permanently removes these previewed files after rechecking age, path, locks and whether the app is closed. Changed or unsafe files are skipped.\n");
        int shown=0;
        foreach(var part in preview.Parts)
        {
            text.AppendLine("Eligible preview paths:");
            foreach(string path in part.Preview.Files){if(shown++>=500)break;text.AppendLine(path);}
            if(shown>=500)break;
        }
        if(preview.Files>500)text.AppendLine($"Showing the first 500 paths of {preview.Files:N0}; the preview includes additional eligible files. Do not clean this app if you need to review every path individually.");
        CacheReviewText.Text=text.ToString();
    }
    private void InitializeFileTools(){cacheRows=AppCacheService.Catalog().Select(a=>new CacheRow(a)).ToList();CacheApps.ItemsSource=cacheRows;}
    private void DuplicateFolder_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;var dialog=new OpenFolderDialog{Title="Choose a personal-data folder on a local drive"};if(dialog.ShowDialog(this)!=true)return;
        try{DuplicateFolder.Text=SafeFileScope.PersonalFolder(dialog.FolderName);duplicateScan=null;DuplicateFiles.ItemsSource=null;FileToolsStatus.Text="Folder selected. Scan finds candidates only; no files are selected or removed automatically.";}catch(Exception ex){FileToolsStatus.Text=ex.Message;}
    }
    private async void DuplicateScan_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;string folder=DuplicateFolder.Text;
        await FileWork(async token=>{duplicateScan=null;DuplicateFiles.ItemsSource=null;FileToolsStatus.Text="Scanning sizes and content in the selected folder. Cancel stops between files/read blocks.";var result=await Task.Run(()=>DuplicateCleaner.Scan(folder,token));duplicateScan=result;DuplicateFiles.ItemsSource=result.Entries.Select(e=>new DuplicateRow(e)).ToArray();FileToolsStatus.Text=$"{result.Entries.Count} extra copies found; {result.Skipped} entries skipped. Nothing is selected. "+(result.Limited?"Scan limit reached; these are partial results. ":"")+"The Keep column shows the copy that will be retained. Review full paths before selecting extras.";});
    }
    private async void DuplicateRemove_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode||duplicateScan is null)return;DuplicateFiles.CommitEdit();DuplicateFiles.CommitEdit(DataGridEditingUnit.Row,true);
        var rows=DuplicateFiles.Items.OfType<DuplicateRow>().Where(r=>r.Selected).ToArray();if(rows.Length==0){FileToolsStatus.Text="Select individual extra copies first. The retained copies cannot be selected here.";return;}
        if(!Confirm($"Permanently remove {rows.Length} selected extra copies?\n\nThis bypasses the Recycle Bin. Matching content does not mean a file is unnecessary in both places. Keep backups and choose personal data only; app/game assets can be required in multiple locations.\n\nThe Keep copies stay protected while contents are compared again. Changed, linked, protected, busy and extra-stream files are skipped.\n\nSelected paths (first 20):\n"+string.Join('\n',rows.Take(20).Select(r=>r.File)),"Remove permanently",true))return;
        var scan=duplicateScan;
        await FileWork(async token=>{using var lease=RunLease.Acquire();if(lease is null)throw new IOException("Another RMPCS maintenance operation is active.");var result=await Task.Run(()=>scan.Remove(rows.Select(r=>r.Entry.Id).ToArray(),token));FileToolsStatus.Text=$"Removed {result.Deleted} copies ({result.Bytes/1048576d:N2} MiB logical size); skipped {result.Skipped}. "+(result.Cancelled?"Stopped; completed removals remain permanent. ":"")+"Rescan before another removal. Actual freed disk space can differ.";duplicateScan=null;DuplicateFiles.ItemsSource=null;});
    }
    private async void CacheScan_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;CacheApps.CommitEdit();CacheApps.CommitEdit(DataGridEditingUnit.Row,true);var selected=cacheRows.Where(r=>r.Selected).ToArray();if(selected.Length==0){CacheStatus.Text="Select the apps whose older caches you want to review.";return;}
        CacheReviewText.Text="Scanning. Review a fresh preview after scanning completes.";
        await FileWork(async token=>{foreach(var row in cacheRows){row.Preview=null;row.Result="Not scanned";}foreach(var row in selected){token.ThrowIfCancellationRequested();try{row.Preview=await Task.Run(()=>AppCacheService.Scan(row.App,token));row.Result=$"{row.Preview.Files:N0} files · {row.Preview.Bytes/1048576d:N2} MiB"+(row.Preview.Limited?" (partial)":"");}catch(Exception ex)when(SafeFileScope.FileError(ex)){row.Result=ex.Message;}CacheApps.Items.Refresh();}CacheStatus.Text="Preview complete. Only reviewed cache files older than seven days are eligible. Close all selected apps before cleaning; profiles, settings, passwords and personal files are excluded.";});
    }
    private async void CacheClean_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;CacheApps.CommitEdit();CacheApps.CommitEdit(DataGridEditingUnit.Row,true);var selected=cacheRows.Where(r=>r.Selected&&r.Preview is not null).ToArray();if(selected.Length==0){CacheStatus.Text="Scan selected apps before cleaning.";return;}
        if(!Confirm("Permanently remove the previewed older cache files for:\n"+string.Join('\n',selected.Select(r=>r.Name))+"\n\nClose these apps and background processes first. Only reviewed cache subfolders are included; settings, cookies, passwords, history and app profiles stay untouched. Caches rebuild and first loads may be slower; cached offline content can be lost. Files bypass the Recycle Bin. No folders are deleted.","Remove permanently",true))return;
        await FileWork(async token=>{using var lease=RunLease.Acquire();if(lease is null)throw new IOException("Another RMPCS maintenance operation is active.");foreach(var row in selected){if(token.IsCancellationRequested)break;var preview=row.Preview!;row.Preview=null;CacheReviewText.Text="Preview consumed. Rescan before reviewing or cleaning again.";var result=await Task.Run(()=>AppCacheService.Clean(preview,token));row.Result=$"Removed {result.Deleted}; skipped {result.Skipped} · {result.Bytes/1048576d:N2} MiB";CacheApps.Items.Refresh();}foreach(var row in cacheRows)row.Preview=null;CacheStatus.Text="Cache cleanup finished or stopped. Running apps and changed/locked files are skipped. Rescan before cleaning again. No app settings were reset.";});
    }
    // status: the finder section reporting this work (broken shortcuts, empty folders); null for duplicates and app caches.
    private async Task FileWork(Func<CancellationToken,Task> action,System.Windows.Controls.TextBlock? status=null)
    {
        fileWorkCancel=new();SetBusy(true);StopButton.Content="Cancel file operation";
        try{await action(fileWorkCancel.Token);}catch(OperationCanceledException)when(status is not null){status.Text="Stopped. Items already moved stay in the Recycle Bin; scan again before continuing.";ClearFinderScans();}
        catch(Exception ex)when(status is not null&&ex is not OutOfMemoryException){status.Text="Stopped: "+ex.Message+" Scan again before continuing.";ClearFinderScans();}
        catch(OperationCanceledException){FileToolsStatus.Text=CacheStatus.Text="Operation stopped. Completed removals are permanent; rescan before another cleanup.";duplicateScan=null;DuplicateFiles.ItemsSource=null;foreach(var row in cacheRows)row.Preview=null;}
        catch(Exception ex)when(ex is not OutOfMemoryException){FileToolsStatus.Text=CacheStatus.Text="Operation stopped: "+ex.Message+" Earlier completed removals remain permanent; rescan before continuing.";duplicateScan=null;DuplicateFiles.ItemsSource=null;foreach(var row in cacheRows)row.Preview=null;}
        finally{fileWorkCancel.Dispose();fileWorkCancel=null;StopButton.Content="Stop after current task";SetBusy(false);}
    }
    private void ExportSettings_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;var dialog=new SaveFileDialog{Title="Save settings backup to a new local file",FileName=$"RMPCS-settings-{DateTime.Now:yyyyMMdd-HHmmss}.json",Filter="RMPCS settings (*.json)|*.json",OverwritePrompt=false};if(dialog.ShowDialog(this)!=true)return;
        try{SettingsBackup.SaveFile(dialog.FileName,SettingsBackup.Export(preferences,AppVersion,BackupCustomCommands.IsChecked==true));BackupStatus.Text="Settings backup saved. It contains saved preferences, not unsaved form edits. Keep it private; it is not encrypted.";}catch(Exception ex){BackupStatus.Text="Backup failed: "+ex.Message+" Choose a new filename; existing files are never overwritten.";}
    }
    private void ImportSettings_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;var dialog=new OpenFileDialog{Title="Choose an RMPCS settings backup",Filter="RMPCS settings (*.json)|*.json"};if(dialog.ShowDialog(this)!=true)return;
        try
        {
            var next=SettingsBackup.Import(SettingsBackup.ReadFile(dialog.FileName),BackupCustomCommands.IsChecked==true);
            string review=$"Restore saved RMPCS preferences for this Windows user?\n\nTheme: {next.ThemeMode}; palette: {next.AccentName}; font: {next.UiFont}\nDefault cleanup age: {next.CleanupAgeDays} days\nTray items: {next.TrayMenu.Items.Length}; custom commands: {next.TrayMenu.Custom.Length}\n\nAutomatic update checks, overlay auto-show/hotkeys, low-level temperature reads and sidebar docking stay off. Power actions require confirmation. Schedules, Windows startup tasks, administrator preferences, driver installation, logs and setup completion are not imported. Nothing runs from this backup.\n\nOnly restore backups you trust; the checksum detects accidental damage, not malicious changes. Custom targets included for review:\n"+string.Join('\n',next.TrayMenu.Custom.Select(c=>$"{c.Name}: {c.Path} {c.Arguments}"));
            if(!Confirm(review))return;SettingsStore.Save(next);ResetOverlaySession();preferences=next;PutPreferenceControls();ApplyPreferences();RefreshHelp();BackupStatus.Text="Preferences restored. Recovery can undo this preference change. Re-enable monitoring/window behavior explicitly when ready.";
        }
        catch(Exception ex){BackupStatus.Text="Restore could not complete: "+ex.Message+" Review current settings before retrying.";}
    }
}
