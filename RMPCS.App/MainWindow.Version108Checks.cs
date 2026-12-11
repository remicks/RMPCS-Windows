using System.Diagnostics;
using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v1.0.8. No schedule, startup entry or setting is saved; the Recycle Bin check only opens
    // folders in a private temporary fixture and moves nothing.
    internal int VerifyVersion108Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }

        // Protected data folder
        string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        Check(AppData.Folder.StartsWith(Path.Combine(data, "RMPCS", "Users") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && SessionLog.Folder.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase) &&
              HealthHistoryFile.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase) && InstalledAppMemoryFile.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase) && StartupSeenFile.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase) && UpdateNotePath.StartsWith(AppData.Folder, StringComparison.OrdinalIgnoreCase),
              "Files RMPCS writes as administrator live in the protected ProgramData folder, not the user's own folder");

        // Recycle Bin moves lock and re-check every parent folder.
        string root = Path.Combine(Path.GetTempPath(), "rmpcs-108-ui-" + Guid.NewGuid().ToString("N")), real = Path.Combine(root, "real"), link = Path.Combine(root, "link");
        Directory.CreateDirectory(real); File.WriteAllText(Path.Combine(real, "a.txt"), "x");
        try
        {
            var held = RecycleBinShell.LockParents(Path.Combine(real, "a.txt"));
            bool renameBlocked = false; try { Directory.Move(real, real + "-moved"); } catch (IOException) { renameBlocked = true; } catch (UnauthorizedAccessException) { renameBlocked = true; }
            foreach (var handle in held) handle.Dispose();
            Check(held.Count >= 3 && renameBlocked, "While an item is moved to the Recycle Bin, its parent folders can't be renamed or swapped");
            using (var junction = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{real}\"") { UseShellExecute = false, CreateNoWindow = true })!) junction.WaitForExit();
            bool refused = false; try { RecycleBinShell.LockParents(Path.Combine(link, "a.txt")).ForEach(h => h.Dispose()); } catch (IOException) { refused = true; }
            Check(Directory.Exists(link) && refused, "A Recycle Bin move through a folder link is refused");
        }
        finally { if (Directory.Exists(link)) Directory.Delete(link); Directory.Delete(root, true); }

        // Schedules: one switch, a time picker, Day only for weekly, one confirmation.
        Check(ScheduleHour.Items.Count == 24 && ScheduleMinute.Items.Count == 60, "Schedule time is picked from hour and minute lists");
        SetScheduleTime(7, 5); Frequency.SelectedIndex = 0;
        Check(WeekDay.Visibility == Visibility.Collapsed && WeekDayLabel.Visibility == Visibility.Collapsed, "Day is hidden for daily schedules");
        Frequency.SelectedIndex = 1; StartWindowChoice.SelectedIndex = 1; WorkloadDeferChoice.SelectedIndex = 2;
        var options = ScheduleFormOptions();
        Check(WeekDay.Visibility == Visibility.Visible && options.Hour == 7 && options.Minute == 5 && options.StartWindowMinutes == 60 && options.WorkloadDeferMinutes == 30, "The form builds the schedule from the pickers");
        string confirm = ScheduleConfirmation(options, true);
        Check(confirm.StartsWith("Turn on ", StringComparison.Ordinal) && confirm.Contains("07:05") && confirm.Contains("Start window: 60 minutes") && confirm.Contains("up to 30 minutes"), "Turning the schedule on needs one confirmation that includes the waiting rules");
        Check(ScheduleConfirmation(options with { StartWindowMinutes = 0, WorkloadDeferMinutes = 0 }, false).StartsWith("Save ", StringComparison.Ordinal) && !ScheduleConfirmation(options with { StartWindowMinutes = 0, WorkloadDeferMinutes = 0 }, false).Contains("Start window"), "Saving changes asks once and leaves out waiting rules that are off");
        Check(!SaveScheduleButton.IsEnabled && SaveScheduleButton.Content as string == "Save schedule", "Save schedule is only available while the schedule is on");
        StartWindowChoice.SelectedIndex = WorkloadDeferChoice.SelectedIndex = 0; SetScheduleTime(19, 0);

        // Sign-in startup lives in Settings only; Save settings applies it.
        Check(!SettingsHasButton("Manage startup & maintenance schedules") && !SettingsHasButton("Apply Windows startup") && SettingsHasButton("Change in Settings"), "Sign-in startup is changed in one place, from a single link on Schedules");
        bool before = WindowsStartupChoice.IsChecked == true;
        WindowsStartupChoice.IsChecked = !before;
        Check(WindowsStartupChanged(), "Save settings notices a changed Windows startup choice");
        WindowsStartupChoice.IsChecked = before;
        Check(!WindowsStartupChanged(), "Save settings leaves Windows startup alone when it wasn't changed");
        return checks;
    }
}
