using System.Windows;
using System.Windows.Controls;
using System.IO;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private bool readingStartup;
    private bool readingStartupSignature;
    private void StartupExplanation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (StartupExplanationText is not null) StartupExplanationText.Text = StartupInventoryList.SelectedItem is StartupLocationItem item ? StartupExplanation.Describe(item) : "Select a startup item for details.";
    }
    private async void StartupSignature_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingStartupSignature || StartupInventoryList.SelectedItem is not StartupLocationItem item) return;
        string basis = StartupExplanation.Describe(item);
        if (StartupExplanation.Executable(item.Target) is not string path) { StartupExplanationText.Text = basis; return; }
        readingStartupSignature = true; StartupSignatureButton.IsEnabled = false;
        var cancel = windowLifetime.Token;
        try
        {
            string report = await Task.Run(async () =>
            {
                DiskUsage.Folder(Path.GetDirectoryName(path)!); SafeFileScope.NoLinks(path);
                using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var result = await ReadOnlyProcess.PowerShell("$s=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $env:RMPCS_INSPECT_PATH; 'Signature status: '+$s.Status; 'Signer: '+$(if($s.SignerCertificate){$s.SignerCertificate.Subject}else{'None'}); $v=[Diagnostics.FileVersionInfo]::GetVersionInfo($env:RMPCS_INSPECT_PATH); 'Reported company: '+$v.CompanyName; 'Reported description: '+$v.FileDescription; 'Reported version: '+$v.FileVersion", cancel, new Dictionary<string,string> { ["RMPCS_INSPECT_PATH"] = path });
                if (result.ExitCode != 0) throw new IOException("Windows could not inspect the file. " + result.Error);
                return result.Output;
            });
            if (Equals(StartupInventoryList.SelectedItem, item)) StartupExplanationText.Text = basis + "\n\n" + report + "\nCompany and description are unverified file metadata. Only Valid indicates Windows accepted the signature. Trust can change; this check is not a malware assessment. The executable was not launched.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        { if (Equals(StartupInventoryList.SelectedItem, item)) StartupExplanationText.Text = basis + "\n\nInspection unavailable: " + ex.Message; }
        finally { readingStartupSignature = false; StartupSignatureButton.IsEnabled = true; }
    }
    private string? pendingStartupChangeMessage;
    private async void StartupInventory_Click(object sender, RoutedEventArgs e)
    {
        if(TestMode || readingStartup || busy)return;
        readingStartup=true;RefreshStartupEditMode();StartupInventoryButton.IsEnabled=false;
        StartupInventoryStatus.Text=pendingStartupChangeMessage??"Reading the selected startup location.";
        string location=StartupLocation;bool windows=StartupInventoryWindowsTasks.IsChecked==true;
        var token=windowLifetime.Token;
        var worker=Task.Run(()=>StartupInventoryReader.Read(windows,location));
        try
        {
            var (items,hidden,error)=await worker.WaitAsync(TimeSpan.FromSeconds(30),token);
            ApplyStartupInventoryResult(items,hidden,error,location);
        }
        catch(TimeoutException){StartupInventoryStatus.Text="Windows has not answered within 30 seconds. This read remains in progress; no additional worker will be started and no startup entry was changed.";}
        catch(OperationCanceledException){ }
        catch(Exception ex)when(ex is not OutOfMemoryException){StartupInventoryStatus.Text="Startup location could not be read: "+ex.Message;}
        finally
        {
            if(worker.IsCompleted)FinishStartupRead(location,windows,token);
            else _=FinishPendingStartupRead(worker,location,windows,token);
        }
    }
    private void ApplyStartupInventoryResult(IReadOnlyList<StartupLocationItem> items,int hidden,string? error,string location)
    {
        startupInventoryItems=startupInventoryItems.Where(x=>!MatchesStartupLocation(x,location)).Concat(items).ToArray();FilterStartupInventory();
        StartupInventoryStatus.Text=(pendingStartupChangeMessage is null?"":pendingStartupChangeMessage+" ")+$"{items.Count} entries in this location. "+(hidden>0?$"{hidden} protected Windows tasks hidden. ":"")+(error is null?"":"Some entries could not be read: "+error+" ");
        pendingStartupChangeMessage=null;
    }
    private async Task FinishPendingStartupRead(Task<(IReadOnlyList<StartupLocationItem> Items,int HiddenWindowsTasks,string? TaskError)> worker,string location,bool windows,CancellationToken token)
    {
        try{var result=await worker;if(!token.IsCancellationRequested)ApplyStartupInventoryResult(result.Items,result.HiddenWindowsTasks,result.TaskError,location);}
        catch(Exception ex)when(ex is not OutOfMemoryException){if(!token.IsCancellationRequested)StartupInventoryStatus.Text="Startup location could not be read: "+ex.Message;}
        FinishStartupRead(location,windows,token);
    }
    private void FinishStartupRead(string location,bool windows,CancellationToken token)
    {
        if(token.IsCancellationRequested)return;
        readingStartup=false;RefreshStartupEditMode();StartupInventoryButton.IsEnabled=!busy;
        if(!busy && (location!=StartupLocation || StartupLocation=="Tasks" && windows!=(StartupInventoryWindowsTasks.IsChecked==true)))RefreshSelectedStartupLocation();
    }
}
