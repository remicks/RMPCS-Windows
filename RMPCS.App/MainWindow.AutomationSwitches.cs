using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    private bool scheduleEnabled, automationStatusKnown;
    // v1.0.8: the switch is the only on/off control. Turning it on saves the form and enables the schedule;
    // while it's on, Save schedule keeps changes. Each needs one confirmation.
    private void ScheduleEnabledToggle_Click(object sender,RoutedEventArgs e)
    {
        bool requested=ScheduleEnabledSwitch.IsChecked==true;ScheduleEnabledSwitch.SetCurrentValue(ToggleButton.IsCheckedProperty,scheduleEnabled);
        if(busy||!admin||TestMode||!automationStatusKnown||!TaskSchedulerService.IsInstalled)return;
        if(requested)SaveSchedule(enable:true);
        else if(Confirm("Turn off automatic maintenance?\n\nThis removes the saved schedule for this Windows user. An active repair is still allowed to finish. Sign-in startup is separate.","Turn off"))ChangeAutomation(()=>TaskSchedulerService.Remove(false));
    }
    private void SaveSchedule_Click(object sender, RoutedEventArgs e) { if (scheduleEnabled) SaveSchedule(enable: false); }
    private void Frequency_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (WeekDay is null || WeekDayLabel is null) return;
        WeekDay.Visibility = WeekDayLabel.Visibility = Frequency.SelectedIndex == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
    private void InitializeScheduleTime()
    {
        ScheduleHour.ItemsSource = Enumerable.Range(0, 24).Select(h => h.ToString("00")).ToArray();
        ScheduleMinute.ItemsSource = Enumerable.Range(0, 60).Select(m => m.ToString("00")).ToArray();
        SetScheduleTime(19, 0);
        Frequency_Changed(this, null!);
    }
    internal void SetScheduleTime(int hour, int minute) { ScheduleHour.SelectedIndex = Math.Clamp(hour, 0, 23); ScheduleMinute.SelectedIndex = Math.Clamp(minute, 0, 59); }
    internal ScheduleOptions ScheduleFormOptions() =>
        new(Frequency.SelectedIndex == 0 ? ScheduleFrequency.Daily : ScheduleFrequency.Weekly, (DayOfWeek)Math.Max(0, WeekDay.SelectedIndex), Math.Max(0, ScheduleHour.SelectedIndex), Math.Max(0, ScheduleMinute.SelectedIndex), ScheduleProfile.SelectedIndex == 1, IdleOnly.IsChecked == true, AcOnly.IsChecked == true)
        { StartWindowMinutes = new[] { 0, 60, 120, 240 }[Math.Clamp(StartWindowChoice.SelectedIndex, 0, 3)], WorkloadDeferMinutes = new[] { 0, 15, 30, 60 }[Math.Clamp(WorkloadDeferChoice.SelectedIndex, 0, 3)] };
    internal static string ScheduleConfirmation(ScheduleOptions options, bool enable)
    {
        string when = $"{options.Frequency.ToString().ToLowerInvariant()} at {options.Hour:00}:{options.Minute:00}" + (options.Frequency == ScheduleFrequency.Weekly ? $" on {options.Day}" : "");
        string text = (enable ? "Turn on" : "Save") + $" automatic {(options.Repair ? "cleanup and Windows repair" : "light cleanup")}, {when}?\n\n" +
            "This lets RMPCS permanently delete eligible temp files older than 7 days and flush DNS without asking" + (options.Repair ? ", then run DISM and SFC" : "") +
            ". You must be signed in. Advanced cleanup, network lease resets and restarts are never included. Logs are saved on this PC.";
        if (options.StartWindowMinutes != 0 || options.WorkloadDeferMinutes != 0)
            text += $"\n\nStart window: {(options.StartWindowMinutes == 0 ? "no limit" : options.StartWindowMinutes + " minutes after the scheduled time")}. Waiting while busy: up to {options.WorkloadDeferMinutes} minutes. " +
                "RMPCS waits while CPU is at 70% or more, RAM at 85% or more, network above 5 MiB/s, a full-screen app or presentation is running, a microphone or audio playback session is active, or a signal can't be read. Detection is best effort. New file removals and commands stop at safety boundaries; already-running commands are not interrupted.";
        return text;
    }
    private void SaveSchedule(bool enable)
    {
        var options = ScheduleFormOptions();
        if (!Confirm(ScheduleConfirmation(options, enable), enable ? "Turn on schedule" : "Save schedule")) return;
        ChangeAutomation(() => TaskSchedulerService.Save(false, options));
    }
}
