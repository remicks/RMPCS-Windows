using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private AppStartupState? loadedStartup;
    private bool startInTrayEdited;
    private bool startupRegistrationReviewInProgress;
    internal const string StartInTrayLabel = "Start in tray", StartInTrayLegacyLabel = "Start in tray (keeps your previous sign-in-only setting)";
    private void StartInTray_Click(object sender, RoutedEventArgs e) { startInTrayEdited = true; ShowStartInTrayLabel(); RefreshStartupPlanPreview(); }
    // The switch shows a dash for the legacy setting; the label says what the dash means.
    private void ShowStartInTrayLabel() { if (StartupInTrayChoice is not null) StartupInTrayChoice.Content = StartupInTrayChoice.IsChecked is null ? StartInTrayLegacyLabel : StartInTrayLabel; }
    private void StartupScope_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => RefreshStartupPlanPreview();
    private void PutStartInTrayChoice()
    {
        if (StartupInTrayChoice is null || startInTrayEdited) return;
        StartupInTrayChoice.IsChecked = preferences.StartInTray ?? (loadedStartup?.StartInTray == true ? (bool?)null : false);
        ShowStartInTrayLabel();
    }
    private void RefreshAppStartup()
    {
        if (WindowsStartupChoice is null) return;
        try
        {
            var state = TestMode ? new AppStartupState(false, false, false, false) : AppStartupService.Read();
            loadedStartup = state;
            WindowsStartupChoice.IsChecked = state.Enabled;
            WindowsStartupScope.SelectedIndex = state.Scope == AppStartupScope.AllUsers ? 1 : 0;
            PutStartInTrayChoice();
            AppStartupStatus.Text = state.Enabled ? $"On for {(state.GlobalEnabled ? "all Windows users" : "this Windows user")}." : "Windows startup is off.";
            if (state.LegacyTask) AppStartupStatus.Text += " A previous sign-in task is present; Review startup registration to remove or replace it explicitly.";
            if (state.UserEnabled && state.GlobalEnabled) AppStartupStatus.Text += " Both scopes are registered; Review startup registration to keep one scope explicitly.";
            AppStartupStatus.Text += " Windows may also disable startup in Task Manager. Moving a portable copy requires saving startup again.";
        }
        catch (Exception ex) { loadedStartup = null; AppStartupStatus.Text = "Startup status unavailable: " + ex.Message; }
        StartupOptions_Changed(this, new RoutedEventArgs());
    }
    private void StartupOptions_Changed(object sender, RoutedEventArgs e)
    {
        if (WindowsStartupScope is null || StartupInTrayChoice is null) return;
        WindowsStartupScope.IsEnabled = WindowsStartupChoice.IsChecked == true && !busy;
        StartupInTrayChoice.IsEnabled = !busy;
        if (RepairStartupRegistrationButton is not null)
            RepairStartupRegistrationButton.Visibility = loadedStartup is { } state && NeedsStartupRegistrationReview(state) ? Visibility.Visible : Visibility.Collapsed;
        RefreshStartupPlanPreview();
    }
    private void RefreshStartupPlanPreview()
    {
        if (StartupPlanPreview is null || WindowsStartupScope is null || StartupInTrayChoice is null) return;
        if (loadedStartup is not { } current)
        {
            StartupPlanPreview.Text = "Current registration is unavailable. No changes can be previewed.";
            return;
        }
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        bool? tray = startInTrayEdited ? StartupInTrayChoice.IsChecked == true : preferences.StartInTray;
        bool changed = WindowsStartupChanged();
        StartupPlanPreview.Text = StartupRegistrationPreview.Describe(current.UserEnabled, current.GlobalEnabled,
            current.LegacyTask, current.LegacyEnabled, enabled, scope, tray, current.StartInTray, changed,
            !changed || scope != AppStartupScope.AllUsers || (!TestMode && admin && TaskSchedulerService.IsInstalled));
    }

    // v1.0.8: part of Save settings. Changes Windows only when the startup choices differ from what Windows has now
    // (or a legacy/duplicate registration needs replacing). Returns a sentence for the save message, or "" when unchanged.
    internal bool WindowsStartupChanged()
    {
        if (loadedStartup is not AppStartupState state) return false;
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        if (enabled != state.Enabled) return true;
        return enabled && scope != state.Scope;
    }
    private string SaveWindowsStartup()
    {
        if (TestMode || !WindowsStartupChanged()) return "";
        bool enabled = WindowsStartupChoice.IsChecked == true;
        var scope = WindowsStartupScope.SelectedIndex == 1 ? AppStartupScope.AllUsers : AppStartupScope.CurrentUser;
        try
        {
            AppStartupService.Apply(enabled, scope, loadedStartup?.StartInTray == true, admin);
            RefreshAppStartup(); RefreshAutomation();
            return enabled ? " Windows startup is on and applies at the next sign-in." : " Windows startup is off.";
        }
        catch (Exception ex) { RefreshAppStartup(); return " Windows startup was not changed: " + ex.Message; }
    }
    private static bool NeedsStartupRegistrationReview(AppStartupState state) =>
        state.LegacyTask || (state.UserEnabled && state.GlobalEnabled);

    private void RepairStartupRegistration_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || busy || startupRegistrationReviewInProgress || WindowsStartupChanged() || startInTrayEdited ||
            loadedStartup is not AppStartupState shown || !NeedsStartupRegistrationReview(shown))
        {
            AppStartupStatus.Text = "Save or discard pending startup choices before reviewing registration.";
            return;
        }
        startupRegistrationReviewInProgress = true;
        try
        {
            var current = AppStartupService.Read();
            if (current != shown) { RefreshAppStartup(); return; }
            bool canRegister = !current.Enabled || current.Scope != AppStartupScope.AllUsers ||
                (admin && TaskSchedulerService.IsInstalled);
            string effect = StartupRegistrationPreview.Describe(current.UserEnabled, current.GlobalEnabled,
                current.LegacyTask, current.LegacyEnabled, current.Enabled, current.Scope, preferences.StartInTray,
                current.StartInTray, registrationChanged: false, canRegisterAllUsers: canRegister, reviewingRepair: true);
            if (!canRegister) { AppStartupStatus.Text = effect; return; }
            if (!Confirm(effect + "\n\nThis does not change maintenance schedules or your Start in tray preference.", "Review RMPCS startup registration")) return;
            if (busy || WindowsStartupChanged() || startInTrayEdited || AppStartupService.Read() != current)
            {
                AppStartupStatus.Text = "Startup settings changed during review. Nothing was applied. Open Windows startup again before retrying.";
                return;
            }
            AppStartupService.Apply(current.Enabled, current.Scope, current.StartInTray, admin);
            RefreshAppStartup(); RefreshAutomation();
            AppStartupStatus.Text = "Startup registration reviewed. " + AppStartupStatus.Text;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RefreshAppStartup();
            AppStartupStatus.Text = "Could not complete startup registration review: " + ex.Message;
        }
        finally { startupRegistrationReviewInProgress = false; }
    }

    private void OpenAppStartupSettings()
    {
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings");
        InstallationSection.IsExpanded = true;
        if (!WindowsStartupChanged() && !startInTrayEdited) RefreshAppStartup();
        UpdateLayout(); WindowsStartupChoice.BringIntoView(); WindowsStartupChoice.Focus();
    }
    // ShowDialog disables its owner HWND while the dialog runs.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hwnd);
    private bool WindowAcceptsTrayNavigation()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        return handle == IntPtr.Zero || IsWindowEnabled(handle);
    }
    internal bool CanHideWindowFromTray() => !busy && WindowAcceptsTrayNavigation() &&
        AppStartupPolicy.TrayClickHides(IsVisible, WindowState == WindowState.Minimized);
    internal void ToggleWindowFromTray()
    {
        if (!WindowAcceptsTrayNavigation()) return;
        if (CanHideWindowFromTray()) HideToTray();
        else ShowFromTray();
    }
}
