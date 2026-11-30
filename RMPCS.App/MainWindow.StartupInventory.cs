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
    // #9: read-only, so it runs off the UI thread even while other work is active.
    private async void StartupInventory_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingStartup) return;
        readingStartup = true; StartupInventoryButton.IsEnabled = false; StartupInventoryStatus.Text = "Reading startup locations…";
        bool windows = StartupInventoryWindowsTasks.IsChecked == true;
        try
        {
            var (items, hidden, error) = await Task.Run(() => StartupInventoryReader.Read(windows)).WaitAsync(TimeSpan.FromSeconds(30), windowLifetime.Token);
            StartupInventoryList.ItemsSource = items;
            int off = items.Count(i => i.State.StartsWith("Off", StringComparison.Ordinal) || i.State.StartsWith("Turned off", StringComparison.Ordinal));
            StartupInventoryStatus.Text = $"{items.Count} items, {off} turned off. " + (windows ? "Microsoft Windows tasks included. " : hidden > 0 ? $"{hidden} Microsoft Windows sign-in/startup tasks hidden. " : "") +
                (error is null ? "" : "Scheduled tasks could not be read: " + error + " ") + "Hover an item to see its full command. Read only: use Task Manager or Task Scheduler to change these.";
        }
        catch (TimeoutException) { StartupInventoryStatus.Text = "Windows did not answer within 30 seconds. Nothing was changed; try again."; }
        catch (OperationCanceledException) { }
        finally { readingStartup = false; StartupInventoryButton.IsEnabled = true; }
    }
}
