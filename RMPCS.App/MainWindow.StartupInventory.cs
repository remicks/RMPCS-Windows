using System.Windows;

namespace RMPCS.App;

public partial class MainWindow
{
    private bool readingStartup;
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
