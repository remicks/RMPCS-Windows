using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

// Features ported from RustyLlama: a tray icon that shows status, a persistent "Pause automatic care"
// switch (RustyLlama's Gaming mode), taskbar-button / exit-confirmation / window-memory options and a
// navigation footer with the version.
public partial class MainWindow
{
    private bool needsAttention, skipExitConfirmation, restoredPlacement;
    private bool? carePausedState = false;

    private void InitializePortedOptions()
    {
        carePausedState = TestMode ? false : SettingsStore.CarePaused();
        if (!TestMode && preferences.RememberWindow && !preferences.SidebarEnabled && SettingsStore.LoadWindowBounds() is WindowBounds bounds)
        {
            Left = bounds.Left; Top = bounds.Top; Width = bounds.Width; Height = bounds.Height;
            if (bounds.Maximized) WindowState = WindowState.Maximized;
            restoredPlacement = true;
        }
        // Runs after InitializeSidebar's handler, which creates the dock that would otherwise center the window.
        SourceInitialized += (_, _) => { if (restoredPlacement) sidebarDock?.KeepRestoredPlacement(); };
        Activated += (_, _) => ClearAttention();
        RefreshCarePauseControls();
    }

    // ---- Tray status ----
    private void RefreshTrayLook() => tray?.Status(TrayStatus.For(busy, needsAttention, carePausedState == true));
    private void MarkAttention(CompletionNotice notice)
    {
        // Only while the window is not in front: if you are looking at RMPCS, the result is already on screen.
        if (TestMode || !TrayStatus.NeedsAttention(notice) || IsActive) return;
        needsAttention = true; RefreshTrayLook();
    }
    private void ClearAttention() { if (!needsAttention) return; needsAttention = false; RefreshTrayLook(); }

    // ---- Pause automatic care ----
    internal bool? CarePausedForTray() => carePausedState;
    internal void ToggleCarePauseFromTray() => ToggleCarePause();
    private void NavCarePause_Click(object sender, RoutedEventArgs e)
    {if(NavigationLayout.CanPauseScheduledCare(careRunning,carePausedState))ToggleCarePause();}
    private void ToggleCarePause()
    {
        if (carePausedState is not bool paused) { Status.Text = "The automatic-care pause setting could not be read."; return; }
        bool next = !paused;
        try { if (!TestMode) SettingsStore.SetCarePaused(next); }
        catch (Exception ex) { Status.Text = "Automatic care could not be " + (next ? "paused" : "resumed") + ": " + ex.Message; return; }
        carePausedState = next;
        Log(next ? "Automatic care paused. Scheduled maintenance will be skipped until you resume it. Manual tools keep working."
                 : "Automatic care resumed. Scheduled maintenance follows its schedule and waiting rules again.");
        RefreshCarePauseControls();
    }
    private void RefreshCarePauseControls()
    {
        RefreshTrayLook();
        if (MainTabs.Template.FindName("NavCarePauseLabel", MainTabs) is TextBlock label && MainTabs.Template.FindName("NavCarePauseIcon", MainTabs) is TextBlock icon
            && MainTabs.Template.FindName("NavCarePause", MainTabs) is Button button)
        {
            bool paused = carePausedState == true;
            label.Text = carePausedState is null ? "Pause unknown" : paused ? "Resume care" : "Pause care";
            icon.Text = paused ? "" : ""; // play / pause
            button.Tag = paused ? "Selected" : null;
            button.IsEnabled = NavigationLayout.CanPauseScheduledCare(careRunning,carePausedState);
            button.ToolTip = careRunning ? "Pause future scheduled care; the current run continues. The tray switch is also available." : "Available during a care run in this window. Use the tray menu to pause or resume scheduled care while idle.";
        }
    }
    private void NavFooter_Loaded(object sender, RoutedEventArgs e) => RefreshCarePauseControls();

    // ---- Window options ----
    private void ApplyWindowOptions()
    {
        // Never hide the taskbar button when there is no tray icon to reopen the window from.
        ShowInTaskbar = preferences.ShowTaskbarButton || tray?.Available != true;
        if (!preferences.RememberWindow && !TestMode) SettingsStore.SaveWindowBounds(null);
    }
    private bool MinimizeGoesToTray => preferences.MinimizeToTray || !preferences.ShowTaskbarButton;
    private void RememberPlacement()
    {
        if (TestMode || !preferences.RememberWindow || sidebarVisual || !IsLoaded) return;
        var normal = RestoreBounds;
        if (normal.IsEmpty || normal.Width <= 0 || normal.Height <= 0) return;
        SettingsStore.SaveWindowBounds(new WindowBounds(normal.Left, normal.Top, normal.Width, normal.Height, WindowState == WindowState.Maximized));
    }
    /// <summary>True when exiting may continue: confirmation is off, already given, or not applicable.</summary>
    private bool ExitConfirmed()
    {
        if (!preferences.ConfirmExit || TestMode || SessionEnding || skipExitConfirmation) return true;
        if (!IsVisible) ShowFromTray();
        return Confirm("Exit RMPCS?\n\nThe tray icon closes too. Scheduled maintenance still runs on its own schedule unless automatic care is paused.", "Exit RMPCS");
    }
}
