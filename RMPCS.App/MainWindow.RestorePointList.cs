using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.4 restore point list (Recovery). Read-only; System Restore itself is Windows' own wizard.
public partial class MainWindow
{
    internal sealed class RestorePointRow(RestorePointInfo point)
    {
        public RestorePointInfo Point { get; } = point;
        public string Created => Point.CreatedUtc?.ToLocalTime().ToString("g") ?? "Unknown"; public string Description => Point.Description; public string Type => Point.Type; public long Sequence => Point.Sequence;
    }

    private async void RestoreList_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        RestoreListButton.IsEnabled = false; RestorePointStatus.Text = "Reading restore points. Nothing is changed.";
        try
        {
            var points = await RestorePoints.ListAsync();
            RestorePointRows.ItemsSource = points.Select(p => new RestorePointRow(p)).ToArray();
            RestorePointStatus.Text = RestorePointList.Summary(points, DateTime.UtcNow);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { RestorePointRows.ItemsSource = null; RestorePointStatus.Text = "Restore points could not be read. System Protection may be unavailable. " + StartupInventory.Clean(ex.Message, 160); }
        finally { RestoreListButton.IsEnabled = true; }
    }

    private void OpenSystemRestore_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        if (!Confirm("Open Windows System Restore?\n\nWindows' own wizard opens. It lists restore points, shows which programs and drivers would be affected, and asks before it restarts your PC. RMPCS doesn't choose anything in it.")) return;
        try
        {
            string system = AppActionLauncher.System32;
            AppActionLauncher.Start(new(Path.Combine(system, "rstrui.exe"), "", system));
            Log("Opened Windows System Restore (rstrui.exe) through the desktop shell."); RestorePointStatus.Text = "System Restore opened in its own window. Windows asks for administrator approval itself.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException) { RestorePointStatus.Text = "System Restore could not be opened: " + ex.Message; }
    }
}