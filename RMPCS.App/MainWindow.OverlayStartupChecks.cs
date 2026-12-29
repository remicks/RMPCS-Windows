#if DEVELOPMENT_CHECKS
using System.IO;
using System.Windows;
using System.Windows.Interop;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal static async Task<string> VerifyOverlayStartupUiAsync()
    {
        var checks = new List<string>();
        void Check(bool value, string description)
        {
            if (!value) throw new InvalidDataException(description);
            checks.Add("PASS: " + description);
        }
        // Exercise the actual one-shot startup entry and overlay renderer in synthetic
        // test mode. No user prefs, hardware polling, feed writes or global hotkeys.
        foreach (bool hidden in new[] { true, false })
        foreach (bool enabled in new[] { true, false })
        foreach (bool widgets in new[] { true, false })
        foreach (bool share in new[] { true, false })
        {
            var window = new MainWindow(testMode: true);
            try
            {
                window.syntheticStartupOverlay = true;
                var original = new AppPreferences
                {
                    StartInTray = hidden, SidebarEnabled = true, SidebarReserveSpace = true,
                    Overlay = new OverlayPreferences
                    {
                        Enabled = enabled, Widgets = widgets, PinToDesktop = true,
                        Hotkey = true, Monitor = "Current", Cpu = true,
                        Temperatures = new TemperaturePreferences { ShareTemperatures = share }
                    }
                }.Normalize();
                window.preferences = original;
                window.PutPreferenceControls();
                var label = $"hidden={hidden}, enabled={enabled}, widgets={widgets}, share={share}";
                Check(DesktopPolicy.StartHidden(Array.Empty<string>(), original.StartInTray) == hidden, label + ": startup decision matches saved preference");
                Check(!window.IsLoaded && !window.IsVisible && window.monitoringOverlay is null, label + ": new main window has not loaded");
                if (hidden)
                {
                    window.StartOverlayForApplicationLaunch(hidden: true);
                    await Task.Delay(100);
                    Check(!window.IsVisible && !window.IsLoaded, label + ": main window remains hidden and unloaded");
                    Check(!enabled || new WindowInteropHelper(window).Handle != IntPtr.Zero, label + ": hidden HWND exists for enabled overlay");
                    Check(window.sidebarDock?.Reserved != true, label + ": hidden startup reserves no desktop space");
                }
                else { window.Show(); await Task.Delay(100); }
                var overlay = window.monitoringOverlay;
                Check(window.overlayReady && (overlay?.SessionVisible == true) == enabled, label + ": saved overlay visible on actual startup exactly when enabled");
                Check(overlay is null || (!overlay.Sampling && overlay.Error is null), label + ": synthetic renderer has no sampling or startup error");
                Check(!window.overlayHotkeyRegistered && window.preferences == original, label + ": no global shortcut or preference write");
                // A user tray-toggle should work even after disabled startup, and
                // explicit hide must win over main-window restoration.
                if (overlay is null)
                {
                    window.ToggleOverlayFromTray();
                    overlay = window.monitoringOverlay;
                    Check(overlay?.SessionVisible == true, label + ": explicit tray show works after disabled startup");
                }
                window.ToggleOverlayFromTray();
                if (hidden) { window.Show(); await Task.Delay(100); }
                window.StartOverlayForApplicationLaunch(hidden: false);
                Check(ReferenceEquals(window.monitoringOverlay, overlay), label + ": later Loaded does not create duplicate overlay");
                Check(window.monitoringOverlay?.SessionVisible != true, label + ": later Loaded does not re-open manually hidden overlay");
                window.Hide(); window.Show(); await Task.Delay(70);
                Check(ReferenceEquals(window.monitoringOverlay, overlay) && window.preferences == original, label + ": hide/restore preserves overlay instance and settings");
            }
            finally { window.Close(); }
        }
        // A failed hidden HWND create is recoverable through real Loaded.
        var failed = new MainWindow(testMode: true);
        try
        {
            failed.syntheticStartupOverlay = true;
            failed.syntheticStartupHandleFailure = true;
            failed.preferences = new AppPreferences { StartInTray = true, Overlay = new OverlayPreferences { Enabled = true } }.Normalize();
            failed.PutPreferenceControls();
            failed.StartOverlayForApplicationLaunch(hidden: true);
            Check(!failed.overlayReady && failed.monitoringOverlay is null && !failed.IsLoaded, "failed hidden HWND does not latch startup");
            failed.syntheticStartupHandleFailure = false;
            failed.Show(); await Task.Delay(100);
            Check(failed.overlayReady && failed.monitoringOverlay?.SessionVisible == true, "later Loaded retries failed hidden startup");
        }
        finally { failed.Close(); }
        // Explicit tray shortcut, manual launch and auto-start all use the same policy.
        Check(DesktopPolicy.StartHidden(new[] { "--tray" }, false), "explicit tray invocation starts hidden");
        return string.Join(Environment.NewLine, checks) + Environment.NewLine + $"{checks.Count} overlay startup UI checks passed.";
    }
}
#endif
