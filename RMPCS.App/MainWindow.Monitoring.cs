using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private MonitoringOverlay? monitoringOverlay;
    private HwndSource? overlayShortcutSource;
    private bool overlayReady, overlayHotkeyRegistered;
    private double overlayX = .95, overlayY = .05;
    private OverlayPreferences overlayViewDraft = new OverlayPreferences().Normalize();
    private int overlayViewIndex;
    private bool loadingOverlayViews;
    private const int OverlayHotkeyId = 0x524D;
    private void InitializeOverlay()
    {
        // One opportunistic cleanup of an expired prior process snapshot.
        // Never create a feed or schedule polling in an opted-out session.
        if(!TestMode)TemperatureFeedFile.RemoveExpiredPrevious();
        OverlayIntervalChoice.ItemsSource = new[] { 1, 2, 5 };
        OverlayTextChoice.ItemsSource = new[] { 12, 14, 16, 18 };
        OverlayWidthChoice.ItemsSource = new[] { 220, 280, 340,640,960,1280 };
        OverlayHeightChoice.ItemsSource=new[]{0,200,400,640,960};
        OverlayLayoutChoice.ItemsSource=new[]{"Vertical","Horizontal"};
        OverlayAlignmentChoice.ItemsSource=new[]{"Left","Center","Right"};
        OverlayOpacityChoice.ItemsSource = new[] { 50, 60, 70, 80, 90, 100 };
        OverlayFontChoice.ItemsSource = new[] { "App font" }.Concat(FontCatalog.Names).ToArray();
        OverlayPositionChoice.ItemsSource = OverlayPreferences.Positions;
        OverlayViewMetricChoice.ItemsSource = new[] { "CPU", "RAM", "Network (download and upload)", "System drive available", "Windows uptime", "Temperature sensors", "Gaming metrics" };
        InitializeTemperatureControls();GamingFpsScaleChoice.ItemsSource=new[]{60,120,144,165,240,360};
        OverlayNetworkScaleChoice.ItemsSource = new[] { 1, 10, 100, 1000 };
        RefreshOverlayDisplays(preferences.Overlay.Monitor);
        SourceInitialized += (_, _) =>
        {
            overlayShortcutSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            overlayShortcutSource?.AddHook(OverlayShortcut);
        };
        Loaded += (_, _) => StartOverlayForApplicationLaunch(hidden: false);
        Closed += (_, _) =>
        {
            SetOverlayHotkey(false); overlayShortcutSource?.RemoveHook(OverlayShortcut);
            monitoringOverlay?.Dispose(); monitoringOverlay = null;
        };
    }
    // Hidden tray startup never raises Loaded. Initialize once in either launch route;
    // restoring the main window must not recreate or unhide a user-hidden overlay.
    internal void StartOverlayForApplicationLaunch(bool hidden)
    {
        if (overlayReady) return;
        if (hidden && preferences.Overlay.Enabled)
        {
            // Create the main HWND without displaying it. SourceInitialized installs the
            // hotkey channel; SidebarDock itself will not reserve space while hidden.
            try
            {
#if DEVELOPMENT_CHECKS
                if (SyntheticOverlayForChecks && syntheticStartupHandleFailure)
                    throw new InvalidOperationException("Synthetic HWND creation failure.");
#endif
                _ = new WindowInteropHelper(this).EnsureHandle();
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException)
            {
                OverlayStatus.Text = "Overlay startup window unavailable. Opening the main window will retry.";
                return;
            }
        }
        // SourceInitialized may itself cause a re-entrant Loaded. A successful
        // launch is latched only after the HWND is ready; failure can retry then.
        if (overlayReady) return;
        overlayReady = true;
        ApplyOverlayPreferences(true);
    }
#if DEVELOPMENT_CHECKS
    private bool syntheticStartupOverlay, syntheticStartupHandleFailure;
#endif
    private bool SyntheticOverlayForChecks
    {
        get
        {
#if DEVELOPMENT_CHECKS
            return TestMode && syntheticStartupOverlay;
#else
            return false;
#endif
        }
    }
    private void RefreshOverlayDisplays(string key)
    {
        try
        {
            var displays = SidebarDock.Choices().ToList();
            if (!displays.Any(d => d.Key == key)) displays.Add(new(key, "Disconnected display (current display fallback)"));
            OverlayMonitorChoice.ItemsSource = displays;
        }
        catch { OverlayMonitorChoice.ItemsSource = new[] { new MonitorChoice("Current", "Current monitor") }; }
        OverlayMonitorChoice.SelectedValue = key;
    }
    private void PutOverlayControls()
    {
        var options = preferences.Overlay.Normalize();PutGamingControls(); overlayX = options.X; overlayY = options.Y;
        OverlayWidthChoice.ItemsSource=new[]{220,280,340,640,960,1280,options.Width}.Distinct().OrderBy(v=>v).ToArray();
        OverlayHeightChoice.ItemsSource=new[]{0,200,400,640,960,options.Height}.Distinct().OrderBy(v=>v).ToArray();
        OverlayHeightChoice.SelectedItem=options.Height;OverlayLayoutChoice.SelectedItem=options.Layout;OverlayAlignmentChoice.SelectedItem=options.Alignment;
        OverlayTransparentChoice.IsChecked=options.TransparentBackground;OverlayWidgetsChoice.IsChecked=options.Widgets;widgetLayoutDraft=options.WidgetLayoutJson;PutTemperatureControls();
        OverlayStartupChoice.IsChecked = options.Enabled; OverlayCpuChoice.IsChecked = options.Cpu;
        OverlayMemoryChoice.IsChecked = options.Memory; OverlayNetworkChoice.IsChecked = options.Network;
        OverlayDiskChoice.IsChecked = options.DiskSpace; OverlayUptimeChoice.IsChecked = options.Uptime;
        loadingOverlayViews = true; overlayViewDraft = options; overlayViewIndex = 0;
        OverlayViewMetricChoice.SelectedIndex = 0; LoadOverlayViews(); loadingOverlayViews = false;
        OverlayNetworkScaleChoice.SelectedItem = options.NetworkScaleMiB;
        OverlayTopmostChoice.IsChecked = options.Topmost;
        OverlayDesktopChoice.IsChecked = options.PinToDesktop;
        OverlayLockedChoice.IsChecked = options.Locked; OverlayClickThroughChoice.IsChecked = options.ClickThrough;
        OverlayHotkeyChoice.IsChecked = options.Hotkey; OverlayIntervalChoice.SelectedItem = options.IntervalSeconds;
        OverlayTextChoice.SelectedItem = options.TextSize; OverlayWidthChoice.SelectedItem = options.Width;
        OverlayOpacityChoice.SelectedItem = options.OpacityPercent; OverlayFontChoice.SelectedItem = options.Font;
        OverlayPositionChoice.SelectedItem = options.Position; RefreshOverlayDisplays(options.Monitor);
        RefreshOverlayLabels(reload: true);
    }
    private MetricViewPreferences DraftViews() => overlayViewIndex switch { 1 => overlayViewDraft.MemoryView!, 2 => overlayViewDraft.NetworkView!, 3 => overlayViewDraft.DiskView!, 4 => overlayViewDraft.UptimeView!, 5 => overlayViewDraft.Temperatures.Views, 6 => overlayViewDraft.Gaming.Views, _ => overlayViewDraft.CpuView! };
    private void LoadOverlayViews()
    {
        var views = DraftViews();
        OverlayViewNumbers.IsChecked = views.Numbers; OverlayViewCircle.IsChecked = views.Circle;
        OverlayViewCircleValue.IsChecked = views.CircleWithValue; OverlayViewBar.IsChecked = views.Bar; OverlayViewGraph.IsChecked = views.Graph;
    }
    private void CaptureOverlayViews()
    {
        var views = new MetricViewPreferences { Numbers = OverlayViewNumbers.IsChecked == true, Circle = OverlayViewCircle.IsChecked == true,
            CircleWithValue = OverlayViewCircleValue.IsChecked == true, Bar = OverlayViewBar.IsChecked == true, Graph = OverlayViewGraph.IsChecked == true };
        overlayViewDraft = overlayViewIndex switch { 1 => overlayViewDraft with { MemoryView = views }, 2 => overlayViewDraft with { NetworkView = views },
            3 => overlayViewDraft with { DiskView = views }, 4 => overlayViewDraft with { UptimeView = views }, 5 => overlayViewDraft with { Temperatures=overlayViewDraft.Temperatures with {Views=views} }, 6 => overlayViewDraft with { Gaming=overlayViewDraft.Gaming with {Views=views} }, _ => overlayViewDraft with { CpuView = views } };
    }
    private void OverlayViewMetric_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (loadingOverlayViews || OverlayViewNumbers is null || OverlayViewMetricChoice.SelectedIndex < 0) return;
        CaptureOverlayViews(); overlayViewIndex = OverlayViewMetricChoice.SelectedIndex; LoadOverlayViews();
    }
    private OverlayPreferences OverlayChoices()
    {
        CaptureOverlayViews();
        var result = new OverlayPreferences
        {
        LabelsJson = CaptureOverlayLabels(),
        TransparentBackground=OverlayTransparentChoice.IsChecked==true,Widgets=OverlayWidgetsChoice.IsChecked==true,WidgetLayoutJson=widgetLayoutDraft,Temperatures=TemperatureChoices(overlayViewDraft.Temperatures.Views),
        Gaming=GamingChoices(), Enabled = OverlayStartupChoice.IsChecked == true, Cpu = OverlayCpuChoice.IsChecked == true,
        Memory = OverlayMemoryChoice.IsChecked == true, Network = OverlayNetworkChoice.IsChecked == true,
        DiskSpace = OverlayDiskChoice.IsChecked == true, Uptime = OverlayUptimeChoice.IsChecked == true,
        CpuView = overlayViewDraft.CpuView, MemoryView = overlayViewDraft.MemoryView, NetworkView = overlayViewDraft.NetworkView,
        DiskView = overlayViewDraft.DiskView, UptimeView = overlayViewDraft.UptimeView,
        NetworkScaleMiB = OverlayNetworkScaleChoice.SelectedItem is int scale ? scale : 10, Topmost = OverlayTopmostChoice.IsChecked == true, PinToDesktop = OverlayDesktopChoice.IsChecked == true,
        Height=int.TryParse(OverlayHeightChoice.Text,out int height)?height:preferences.Overlay.Height,Layout=OverlayLayoutChoice.SelectedItem as string??"Vertical",Alignment=OverlayAlignmentChoice.SelectedItem as string??"Left",
        Locked = OverlayLockedChoice.IsChecked == true, ClickThrough = OverlayClickThroughChoice.IsChecked == true,
        Hotkey = OverlayHotkeyChoice.IsChecked == true, IntervalSeconds = OverlayIntervalChoice.SelectedItem is int interval ? interval : 2,
        TextSize = OverlayTextChoice.SelectedItem is int text ? text : 14, Width = int.TryParse(OverlayWidthChoice.Text,out int width)?width:preferences.Overlay.Width,
        OpacityPercent = OverlayOpacityChoice.SelectedItem is int opacity ? opacity : 90, Font = OverlayFontChoice.SelectedItem as string ?? "App font",
        Monitor = OverlayMonitorChoice.SelectedValue as string ?? "Current", Position = OverlayPositionChoice.SelectedItem as string ?? "Top right", X = overlayX, Y = overlayY
        }.Normalize();
        return result.Width!=preferences.Overlay.Width||result.Height!=preferences.Overlay.Height?result.WithDimensions(result.Width,result.Height):result;
    }
    private void ApplyOverlayPreferences(bool startup = false)
    {
        if (!overlayReady || (TestMode && !SyntheticOverlayForChecks)) return;
        if(!TestMode && !preferences.Overlay.Temperatures.ShareTemperatures)TemperatureFeedFile.RemoveExpiredPrevious();
        if (startup ? preferences.Overlay.Enabled : monitoringOverlay?.SessionVisible == true) ShowOverlay(preferences.Overlay);
        else SetOverlayHotkey(preferences.Overlay.Hotkey && overlayHotkeyRegistered);
    }
    private void ResetOverlaySession() { monitoringOverlay?.HideSession(); SetOverlayHotkey(false); }
    private void OverlayDesktop_Checked(object sender, RoutedEventArgs e)
    {
        if (OverlayTopmostChoice is null || OverlayDesktopChoice is null) return;
        OverlayTopmostChoice.IsEnabled = OverlayDesktopChoice.IsChecked != true;
        if (!OverlayTopmostChoice.IsEnabled) OverlayTopmostChoice.IsChecked = false;
    }
    private void ShowOverlay(OverlayPreferences options)
    {
        if (TestMode && !SyntheticOverlayForChecks) return;
        try
        {
            if (monitoringOverlay is null)
            {
                monitoringOverlay = new MonitoringOverlay(this, TestMode);
                monitoringOverlay.Issue += message => OverlayStatus.Text = message;
                monitoringOverlay.ChangeRequested += ApplyOverlayFromMenu;
                monitoringOverlay.GeometryChangeRequested += ApplyOverlayGeometry;
                monitoringOverlay.SettingsRequested += OpenOverlaySettings;
                monitoringOverlay.SessionVisibilityChanged += () => { if (monitoringOverlay?.SessionVisible == false) OverlayStatus.Text = "Overlay/widgets hidden; sampling stopped. Reopen from Settings, tray or shortcut."; };
            }
            monitoringOverlay.Configure(options); monitoringOverlay.ShowSession();
            if (monitoringOverlay.Error is string error) { monitoringOverlay.HideSession(); OverlayStatus.Text = error; return; }
            if (!TestMode) SetOverlayHotkey(options.Hotkey);
            OverlayStatus.Text = "Overlay visible; gaming capture and ICMP probes start separately on request. No monitoring history is saved. " +
                (options.Hotkey ? overlayHotkeyRegistered ? "Ctrl+Alt+O toggles visibility." : "Shortcut unavailable; use Settings or the tray." : "Shortcut off; use Settings or the tray.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException)
        {
            monitoringOverlay?.Dispose(); monitoringOverlay = null; SetOverlayHotkey(false);
            OverlayStatus.Text = "Overlay unavailable in this session. No maintenance was started.";
        }
    }
    // Overlay right-click menu: apply immediately and save like "Save overlay settings". Automatic
    // display on launch is left as saved. Unsaved overlay edits in the Settings form are replaced.
    private void ApplyOverlayFromMenu(OverlayPreferences choice)
    {
        var next = preferences with { Overlay = (choice with { Enabled = preferences.Overlay.Enabled }).Normalize() };
        bool saved = true;
        try { if (!TestMode) SettingsStore.Save(next); }
        catch { saved = false; }
        preferences = next.Normalize(); PutOverlayControls();
        if (!TestMode) ShowOverlay(preferences.Overlay);
        OverlayStatus.Text = saved ? "Overlay updated from its right-click menu and saved." : "Overlay updated for this session only; the change could not be saved. Previous saved choices remain on disk.";
    }
    private void ApplyOverlayGeometry(OverlayPreferences choice)
    {
        var geometry=preferences.Overlay with{Width=choice.Width,Height=choice.Height,Monitor=choice.Monitor,Position=choice.Position,X=choice.X,Y=choice.Y,WidgetLayoutJson=choice.WidgetLayoutJson};
        var next=preferences with{Overlay=geometry.Normalize()};
        bool saved=true;try{if(!TestMode)SettingsStore.Save(next);}catch{saved=false;}
        preferences=next;
        OverlayWidthChoice.Text=geometry.Width.ToString();OverlayHeightChoice.Text=geometry.Height.ToString();widgetLayoutDraft=geometry.WidgetLayoutJson;
        overlayX=geometry.X;overlayY=geometry.Y;OverlayPositionChoice.SelectedItem=geometry.Position;RefreshOverlayDisplays(geometry.Monitor);
        OverlayStatus.Text=saved?"Overlay size and position saved.":"Overlay resized for this session. The size and position could not be saved.";
    }
    // The overlay has its own page (Monitoring > System overlay); Settings keeps a pointer to it.
    private void OpenOverlaySettings()
    {
        ShowFromTray();
        OpenOverlayPage_Click(this, new RoutedEventArgs());
    }
    private void OpenOverlayPage_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Overlay");
        UpdateLayout(); OverlayPanel.BringIntoView(new Rect(0, 0, 1, 1));
    }
    internal void ToggleOverlayFromTray()
    {
        if (TestMode && !SyntheticOverlayForChecks) return;
        if (monitoringOverlay?.SessionVisible == true)
        {
            overlayReady = true;
            monitoringOverlay.HideSession(); OverlayStatus.Text = "Overlay/widgets hidden; sampling stopped. Use Settings, tray or shortcut to show them again.";
        }
        else
        {
            ShowOverlay(preferences.Overlay);
            if (monitoringOverlay?.SessionVisible == true) overlayReady = true;
        }
    }
    private void OverlayToggle_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        if (monitoringOverlay?.SessionVisible == true) ToggleOverlayFromTray(); else ShowOverlay(OverlayChoices());
    }
    private void OverlayApply_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        if(!int.TryParse(OverlayWidthChoice.Text,out int width)||width is <180 or >1600||!int.TryParse(OverlayHeightChoice.Text,out int height)||height!=0&&height is <120 or >1600)
        {OverlayStatus.Text="Enter a width from 180 to 1600 and a height of 0 (fit content) or 120 to 1600. Sizes are scaled with Windows.";return;}
        try
        {
            var next = preferences with { Overlay = OverlayChoices() };
            if(next.Overlay.Width!=preferences.Overlay.Width||next.Overlay.Height!=preferences.Overlay.Height)next=next with{Overlay=next.Overlay.WithDimensions(next.Overlay.Width,next.Overlay.Height)};
            if(!TestMode)SettingsStore.Save(next); preferences = next.Normalize(); PutOverlayControls();
            if (!TestMode && (next.Overlay.Enabled || monitoringOverlay?.SessionVisible == true)) ShowOverlay(preferences.Overlay);
            else if(!TestMode)SetOverlayHotkey(preferences.Overlay.Hotkey && overlayHotkeyRegistered);
            OverlayStatus.Text="Overlay settings saved.";
            if (!next.Overlay.Enabled) OverlayStatus.Text = "Overlay settings saved. Automatic display is off. " + (monitoringOverlay?.SessionVisible == true ? "The current overlay/widgets stay visible until hidden." : "Show / hide opens them for this session.");
        }
        catch { OverlayStatus.Text = "Overlay settings could not be saved. Previous saved choices remain active."; }
    }
    private void OverlayRemember_Click(object sender, RoutedEventArgs e)
    {
        if (monitoringOverlay?.SessionVisible != true) { OverlayStatus.Text = "Show the overlay/widgets and drag them into place first."; return; }
        try
        {
            if(OverlayWidgetsChoice.IsChecked==true){widgetLayoutDraft=monitoringOverlay.CaptureWidgetLayouts();OverlayStatus.Text="Widget positions and individual locks copied into the form. Save overlay settings to keep them.";return;}
            var position = monitoringOverlay.CapturePosition(); overlayX = position.X; overlayY = position.Y;
            OverlayWidthChoice.Text=position.Width.ToString();OverlayHeightChoice.Text=position.Height.ToString();
            OverlayLockedChoice.IsChecked=position.Locked;
            RefreshOverlayDisplays(position.Monitor); OverlayPositionChoice.SelectedItem = "Custom";
            OverlayStatus.Text = "Current position copied into the form. Save overlay settings to keep it.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException)
        { OverlayStatus.Text = "Current display position is unavailable. Refresh displays and choose a corner instead."; }
    }
    private void OverlayDisplays_Click(object sender, RoutedEventArgs e) => RefreshOverlayDisplays(OverlayMonitorChoice.SelectedValue as string ?? "Current");
    private void SetOverlayHotkey(bool enabled)
    {
        if (TestMode || overlayShortcutSource is null) return;
        if (!enabled && overlayHotkeyRegistered) { UnregisterHotKey(overlayShortcutSource.Handle, OverlayHotkeyId); overlayHotkeyRegistered = false; }
        else if (enabled && !overlayHotkeyRegistered) overlayHotkeyRegistered = RegisterHotKey(overlayShortcutSource.Handle, OverlayHotkeyId, 0x4003, 0x4F); // NOREPEAT | CTRL | ALT, O
    }
    private IntPtr OverlayShortcut(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == 0x0312 && wParam.ToInt64() == OverlayHotkeyId && overlayHotkeyRegistered) { ToggleOverlayFromTray(); handled = true; }
        return IntPtr.Zero;
    }
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll", ExactSpelling = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnregisterHotKey(IntPtr window, int id);
}
