using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // v0.15.7 read-only tools: drive optimization history (Drive care) and Wi-Fi details (Troubleshooting).
    private bool readingOptimizations, readingWifi;

    private async void OptimizationHistory_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingOptimizations) return;
        readingOptimizations = true; OptimizationHistoryButton.IsEnabled = false; OptimizationHistoryText.Text = "Reading Windows' optimization log…";
        try
        {
            var (records, error) = await Task.Run(ProtectionReader.ReadOptimizations).WaitAsync(TimeSpan.FromSeconds(30), windowLifetime.Token);
            OptimizationHistoryText.Text = OptimizationHistory.Summary(records, DateTime.UtcNow) + (error is null ? "" : "\nNote: the log could not be read completely: " + StartupInventory.Clean(error, 160));
        }
        catch (TimeoutException) { OptimizationHistoryText.Text = "Windows did not answer within 30 seconds. Try again later."; }
        catch (OperationCanceledException) { }
        finally { readingOptimizations = false; OptimizationHistoryButton.IsEnabled = true; }
    }

    private async void Wifi_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingWifi) return;
        readingWifi = true; WifiButton.IsEnabled = false; WifiText.Text = "Reading Wi-Fi adapter details…";
        try { WifiText.Text = WifiReport.Describe(await Task.Run(ProtectionReader.ReadWifi).WaitAsync(TimeSpan.FromSeconds(30), windowLifetime.Token), DateTime.UtcNow); }
        catch (TimeoutException) { WifiText.Text = "Windows did not answer within 30 seconds. Try again later."; }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or System.Runtime.InteropServices.COMException) { WifiText.Text = "Wi-Fi details are unavailable on this PC: " + StartupInventory.Clean(ex.Message, 160); }
        finally { readingWifi = false; WifiButton.IsEnabled = true; }
    }
}
