using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private void RefreshAppStartup()
    {
        if (WindowsStartupChoice is null) return;
        try
        {
            var state = TestMode ? new AppStartupState(false, false, false, false) : AppStartupService.Read();
            WindowsStartupChoice.IsChecked = state.Enabled;
            WindowsStartupScope.SelectedIndex = state.Scope == AppStartupScope.AllUsers ? 1 : 0;
            StartupInTrayChoice.IsChecked = state.StartInTray;
            AppStartupStatus.Text = state.Enabled ? $"On for {(state.GlobalEnabled ? "all Windows users" : "this Windows user")}." : "Windows startup is off.";
            if (state.LegacyTask) AppStartupStatus.Text += " A previous sign-in task is present; Apply replaces it with this setting.";
            if (state.UserEnabled && state.GlobalEnabled) AppStartupStatus.Text += " Both scopes are registered; Apply keeps only the selected scope for this user.";
            AppStartupStatus.Text += " Windows may also disable startup in Task Manager. Moving a portable copy requires applying startup again.";
            ApplyWindowsStartup.IsEnabled = !busy;
        }
        catch (Exception ex) { AppStartupStatus.Text = "Startup status unavailable: " + ex.Message; ApplyWindowsStartup.IsEnabled = false; }
        StartupOptions_Changed(this, new RoutedEventArgs());
    }
    private void StartupOptions_Changed(object sender, RoutedEventArgs e)
    {
        if (WindowsStartupScope is null || StartupInTrayChoice is null) return;
        WindowsStartupScope.IsEnabled = StartupInTrayChoice.IsEnabled = WindowsStartupChoice.IsChecked == true && !busy;
    }
    private void ApplyWindowsStartup_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode) return;
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        try
        {
            AppStartupService.Apply(enabled, scope, StartupInTrayChoice.IsChecked == true, admin);
            RefreshAppStartup(); RefreshAutomation();
            AppStartupStatus.Text += " Saved. Applies at the next Windows sign-in; no maintenance was enabled.";
        }
        catch (Exception ex) { RefreshAppStartup(); AppStartupStatus.Text += " Change failed: " + ex.Message; }
    }
    private void OpenAppStartupSettings()
    {
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings");
        InstallationSection.IsExpanded = true;
        RefreshAppStartup(); UpdateLayout(); WindowsStartupChoice.BringIntoView(); WindowsStartupChoice.Focus();
    }
    internal void ToggleWindowFromTray()
    {
        if (AppStartupPolicy.TrayClickHides(IsVisible, WindowState == WindowState.Minimized)) HideToTray();
        else ShowFromTray();
    }
}
