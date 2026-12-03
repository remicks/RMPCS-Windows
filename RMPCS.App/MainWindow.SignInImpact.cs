using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.5 sign-in impact on Startup apps. Reads Windows' Diagnostics-Performance log (read-only) and the
// startup inventory to point out which flagged apps start with Windows. Nothing is changed.
public partial class MainWindow
{
    internal static (List<BootRecord> Boots, List<SlowItem> Slow, string? Error) ReadBootPerformance()
    {
        var boots = new List<BootRecord>(); var slow = new List<SlowItem>();
        try
        {
            var query = new EventLogQuery(BootPerformance.Channel, PathType.LogName, $"*[System[{BootPerformance.Filter}]]") { ReverseDirection = true };
            using var reader = new EventLogReader(query);
            for (int count = 0; count < BootPerformance.MaximumEvents; count++)
            {
                using var record = reader.ReadEvent(TimeSpan.FromSeconds(2));
                if (record is null) break;
                if (record.TimeCreated is not DateTime at) continue;
                switch (BootPerformance.Parse(record.Id, at.ToUniversalTime(), BootPerformance.Data(record.ToXml())))
                {
                    case BootRecord boot: boots.Add(boot); break;
                    case SlowItem item: slow.Add(item); break;
                }
            }
            return (boots, slow, null);
        }
        catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or InvalidOperationException) { return (boots, slow, ex.Message); }
    }

    internal static IEnumerable<string> StartupProgramNames()
    {
        try { return StartupInventoryReader.Read(false).Items.Select(i => StartupExplanation.Executable(i.Target) is string exe ? Path.GetFileName(exe) : "").Where(n => n.Length > 0).ToArray(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException) { return []; }
    }

    private async void SignInImpact_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        SignInButton.IsEnabled = false; SignInRows.ItemsSource = null; SignInStatus.Text = "Reading Windows' start timing records. Nothing is changed.";
        try
        {
            var (boots, slow, error, startup) = await Task.Run(() => { var (b, s, err) = ReadBootPerformance(); return (b, s, err, StartupProgramNames().ToArray()); });
            var grouped = BootPerformance.Group(slow, startup);
            SignInRows.ItemsSource = grouped;
            SignInStatus.Text = error is not null && boots.Count == 0 ? "Windows' start timing log could not be read: " + StartupInventory.Clean(error, 160) : BootPerformance.Summary(boots, grouped, DateTime.UtcNow);
            Log($"Sign-in impact: {boots.Count} starts and {slow.Count} slow-start records read.");
        }
        finally { SignInButton.IsEnabled = true; }
    }
}
