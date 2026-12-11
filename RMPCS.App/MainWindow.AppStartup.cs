using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private AppStartupState? loadedStartup;
    private void RefreshAppStartup()
    {
        if (WindowsStartupChoice is null) return;
        try
        {
            var state = TestMode ? new AppStartupState(false, false, false, false) : AppStartupService.Read();
            loadedStartup = state;
            WindowsStartupChoice.IsChecked = state.Enabled;
            WindowsStartupScope.SelectedIndex = state.Scope == AppStartupScope.AllUsers ? 1 : 0;
            StartupInTrayChoice.IsChecked = state.StartInTray;
            AppStartupStatus.Text = state.Enabled ? $"On for {(state.GlobalEnabled ? "all Windows users" : "this Windows user")}." : "Windows startup is off.";
            if (state.LegacyTask) AppStartupStatus.Text += " A previous sign-in task is present; Apply replaces it with this setting.";
            if (state.UserEnabled && state.GlobalEnabled) AppStartupStatus.Text += " Both scopes are registered; Apply keeps only the selected scope for this user.";
            AppStartupStatus.Text += " Windows may also disable startup in Task Manager. Moving a portable copy requires saving startup again.";
        }
        catch (Exception ex) { loadedStartup = null; AppStartupStatus.Text = "Startup status unavailable: " + ex.Message; }
        StartupOptions_Changed(this, new RoutedEventArgs());
    }
    private void StartupOptions_Changed(object sender, RoutedEventArgs e)
    {
        if (WindowsStartupScope is null || StartupInTrayChoice is null) return;
        WindowsStartupScope.IsEnabled = StartupInTrayChoice.IsEnabled = WindowsStartupChoice.IsChecked == true && !busy;
    }
    // v1.0.8: part of Save settings. Changes Windows only when the startup choices differ from what Windows has now
    // (or a legacy/duplicate registration needs replacing). Returns a sentence for the save message, or "" when unchanged.
    internal bool WindowsStartupChanged()
    {
        if (loadedStartup is not AppStartupState state) return false;
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        if (enabled != state.Enabled) return true;
        return enabled && (scope != state.Scope || (StartupInTrayChoice.IsChecked == true) != state.StartInTray || state.LegacyTask || state.UserEnabled && state.GlobalEnabled);
    }
    private string SaveWindowsStartup()
    {
        if (TestMode || !WindowsStartupChanged()) return "";
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        try
        {
            AppStartupService.Apply(enabled, scope, StartupInTrayChoice.IsChecked == true, admin);
            RefreshAppStartup(); RefreshAutomation();
            return enabled ? " Windows startup is on and applies at the next sign-in." : " Windows startup is off.";
        }
        catch (Exception ex) { RefreshAppStartup(); return " Windows startup was not changed: " + ex.Message; }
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
