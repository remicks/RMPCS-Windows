using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private bool readingHealth;
    // #5: read-only, so it is available during other work; one read at a time, bounded by a timeout.
    private async void DriveHealth_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || readingHealth) return;
        readingHealth = true; DriveHealthButton.IsEnabled = false; DriveHealthText.Text = "Asking Windows for drive health. This can take a few seconds…";
        try
        {
            var (drives, counters) = await Task.Run(() => DriveHealthReader.Read(true)).WaitAsync(TimeSpan.FromSeconds(30), windowLifetime.Token);
            DriveHealthText.Text = $"Checked {DateTime.Now:g}\n\n" + DriveHealth.Describe(drives, counters);
            Log("Drive health checked: " + string.Join("; ", drives.Select(d => d.Name + " " + DriveHealth.Verdict(d))) + ".");
        }
        catch (TimeoutException) { DriveHealthText.Text = "Windows did not answer within 30 seconds. Try again later; nothing was changed."; }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        { DriveHealthText.Text = "Drive health is unavailable from Windows on this PC: " + ex.Message; }
        finally { readingHealth = false; DriveHealthButton.IsEnabled = true; }
    }
}
