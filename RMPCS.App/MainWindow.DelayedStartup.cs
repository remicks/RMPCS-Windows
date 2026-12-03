using System.IO;
using System.Security.Principal;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.3 delayed startup (Startup apps > Current user). See RMPCS.Core/DelayedStartup.cs.
public partial class MainWindow
{
    private static readonly int[] StartupDelayChoices = [0, 30, 60, 120];

    // The delay RMPCS set for this entry, or null when there is none (or in isolated UI checks, which read nothing).
    private int? StartupDelayFor(StartupItem item)
    {
        if (TestMode || item.Scope != "User64") return null;
        try { return DelayedStartup.ParseDelay(TaskSchedulerService.ReadDelayed(DelayedStartup.TaskName(item))); }
        catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException) { return null; }
    }

    private void ShowStartupDelay()
    {
        if (StartupEntries.SelectedItem is not StartupItem item) { StartupDelayChoice.SelectedIndex = 0; StartupDelayStatus.Text = "Select an entry on the Current user tab to delay it after sign-in."; return; }
        if (item.Scope != "User64") { StartupDelayChoice.SelectedIndex = 0; StartupDelayStatus.Text = "Only entries on the Current user tab can be delayed. All-user entries start for everyone who signs in."; return; }
        int? delay = item.Enabled ? null : StartupDelayFor(item);
        StartupDelayChoice.SelectedIndex = delay is int d ? Array.IndexOf(StartupDelayChoices, d) : 0;
        StartupDelayStatus.Text = delay is int seconds ? $"Delayed: Task Scheduler starts this app {DelayedStartup.DelayLabel(seconds)} after you sign in, with normal rights. Choose No delay to restore the original entry."
            : item.Enabled ? "Starts normally at sign-in. Choose a delay to start it a little later, after Windows has settled." : "This entry is off. Turn it on before adding a delay.";
    }

    private void StartupDelay_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        if (StartupEntries.SelectedItem is not StartupItem item) { StartupDelayStatus.Text = "Select an entry first."; return; }
        if (item.Scope != "User64" || StartupLocation != "User64") { StartupDelayStatus.Text = "Only entries on the Current user tab can be delayed."; return; }
        if (!CanChangeStartup) { StartupDelayStatus.Text = "Turn on Editable for this tab first. Administrator access is required."; return; }
        int delay = StartupDelayChoices[Math.Max(0, StartupDelayChoice.SelectedIndex)];
        try
        {
            string name = DelayedStartup.TaskName(item);
            string? existing = TaskSchedulerService.ReadDelayed(name);
            int? current = DelayedStartup.ParseDelay(existing);
            if (delay == 0)
            {
                if (existing is null) { StartupDelayStatus.Text = item.Enabled ? "This app already starts normally." : "This entry is off, not delayed. Use its switch to turn it back on."; return; }
                if (!Confirm($"Remove the startup delay for '{item.Name}'?\n\nRMPCS deletes its scheduled task and restores the original Run entry, so the app starts normally at your next sign-in. Nothing is started now.")) return;
                TaskSchedulerService.RemoveDelayed(name);
                if (!item.Enabled) StartupManager.Restore(item);
                Log("Startup delay removed and original entry restored: " + item.Name);
                RefreshStartupApps(); StartupDelayStatus.Text = $"'{item.Name}' starts normally again from your next sign-in.";
                return;
            }
            if (existing is null && !item.Enabled) { StartupDelayStatus.Text = "This entry is off. Turn it on first, then add a delay."; return; }
            if (existing is not null && current is null) { StartupDelayStatus.Text = "The scheduled task for this delay was changed outside RMPCS. Choose No delay to remove it and restore the entry."; return; }
            if (current == delay) { StartupDelayStatus.Text = $"Already delayed by {DelayedStartup.DelayLabel(delay)}."; return; }
            var (program, arguments, problem) = DelayedStartup.Plan(item, Environment.ExpandEnvironmentVariables, File.Exists);
            if (problem is not null) { StartupDelayStatus.Text = problem; return; }
            if (!Confirm(DelayedStartup.Confirmation(item, program!, arguments, delay))) return;
            string xml = DelayedStartup.TaskXml(WindowsIdentity.GetCurrent().User!.Value, item, program!, arguments, delay);
            if (item.Enabled)
            {
                StartupManager.Disable(item);
                try { TaskSchedulerService.SaveDelayed(name, xml); }
                catch (Exception ex)
                {
                    // Never leave the app with neither its Run entry nor a task.
                    try { StartupManager.Restore(item with { Enabled = false }); } catch (Exception restore) { Log("Original startup entry could not be restored automatically: " + restore.Message); }
                    throw new InvalidOperationException("The scheduled task could not be created, so the original entry was put back. " + ex.Message, ex);
                }
            }
            else TaskSchedulerService.SaveDelayed(name, xml);
            Log($"Startup delayed by {DelayedStartup.DelayLabel(delay)} through Task Scheduler: {item.Name}");
            RefreshStartupApps(); StartupDelayStatus.Text = $"'{item.Name}' will start {DelayedStartup.DelayLabel(delay)} after your next sign-in. Its original entry is kept in RMPCS's protected backup.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log("Startup delay could not be changed: " + ex.Message); RefreshStartupApps();
            StartupDelayStatus.Text = "No delay change was confirmed: " + ex.Message;
        }
    }
}
