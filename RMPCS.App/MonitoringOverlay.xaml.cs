using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using RMPCS.Core;

namespace RMPCS.App;

internal partial class MonitoringOverlay : Window, IDisposable
{
    private readonly Window main;
    private readonly bool testMode;
    private readonly string? widgetKey;
    private readonly MonitorProbe probe = new();
    private readonly DispatcherTimer timer;
    private MonitorSample? previous;
    private OverlayPreferences options = new OverlayPreferences().Normalize();
    private bool disposed, inFlight, moving, placing, queued;
    private int generation;
    private long sampleStarted;
    private HwndSource? source;
    internal bool Sampling => timer.IsEnabled;
    private MetricDisplay[] Displays => new[]{CpuDisplay, MemoryDisplay, DownloadDisplay, UploadDisplay, DiskDisplay, UptimeDisplay}.Concat(temperatureDisplays.Values).Concat(gamingDisplays.Values).ToArray();
    internal int HistoryCount => Displays.Max(d => d.HistoryCount);
    internal MetricDisplay[] DisplaysForChecks => Displays;
    internal string? Error { get; private set; }
    internal int SensorRestartsForChecks { get; private set; }
    internal event Action<string>? Issue;
    internal ScreenArea BoundsForChecks => Rectangle(this);
    internal long StyleForChecks => GetWindowLongPtrW(new WindowInteropHelper(this).Handle, -20).ToInt64();
    internal void SaveSyntheticPreview(string path)
    {
        if (!testMode) throw new InvalidOperationException("Preview export requires synthetic test mode.");
        UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(ActualWidth)), Math.Max(1, (int)Math.Ceiling(ActualHeight)), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(this);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None); encoder.Save(stream);
    }
    internal MonitoringOverlay(Window main, bool testMode, string? widgetKey = null)
    {
        this.main = main; this.testMode = testMode; this.widgetKey = widgetKey;
        InitializeComponent();
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += Tick;
        SourceInitialized += (_, _) => { source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle); source?.AddHook(Hook); ApplyVisuals(); };
        SizeChanged += (_, _) => {ReflowMetrics();QueuePosition();};
        MetricsScroll.SizeChanged += (_,_)=>ReflowMetrics();
        IsVisibleChanged += (_, _) =>
        {
            generation++; previous = null; ClearReadings();
            if(widgetKey is null && !options.Widgets && !suppressVisibility){activeSession=IsVisible;SessionVisibilityChanged?.Invoke();}
            if (IsVisible && !disposed) { SyncSampling(); QueuePosition(); }
            else {timer.Stop();if(widgetKey is null && !suppressVisibility){temperaturePoller.Reset();StopGaming();}}
        };
        Closing += (_, e) => { if (!disposed) { e.Cancel = true; HideSession(); } };
        ThemeManager.Applied += ApplyVisuals;
    }
    internal void Configure(OverlayPreferences next)
    {
        var before = options; options = next.Normalize(); generation++; previous = null;
        // Reopening hardware sensors re-probes CPU/GPU/motherboard through the driver and can stutter the
        // whole PC, so only a change of temperature sources (not appearance or layout) restarts them.
        if(widgetKey is null && SensorSourcesChanged(before.Temperatures, options.Temperatures)){temperaturePoller.Reset();SensorRestartsForChecks++;}
        else if(widgetKey is null && before.Temperatures.ShareTemperatures && !options.Temperatures.ShareTemperatures)temperaturePoller.InvalidateFeed();
        ClearReadings();
        timer.Interval = TimeSpan.FromSeconds(options.IntervalSeconds);
        ApplyVisuals(); QueuePosition();
        SyncSampling();
    }
    // A layered (AllowsTransparency) window passes clicks through pixels with zero alpha, so a fully
    // transparent background would leave only the text clickable. Alpha 3 stays invisible yet remains
    // hit-testable at the lowest 50% overlay opacity, keeping drag and the right-click menu available.
    internal static bool SensorSourcesChanged(TemperaturePreferences a, TemperaturePreferences b) =>
        a.Enabled != b.Enabled || a.Onboard != b.Onboard || a.Views.Any() != b.Views.Any() || !string.Equals(a.SelectionJson, b.SelectionJson, StringComparison.Ordinal);
    private static readonly SolidColorBrush HitBackground = CreateHitBackground();
    private static SolidColorBrush CreateHitBackground() { var brush = new SolidColorBrush(Color.FromArgb(3, 0, 0, 0)); brush.Freeze(); return brush; }
    internal bool CatchesClicksForChecks()
    {
        var rect = Rectangle(this); var hwnd = new WindowInteropHelper(this).Handle;
        var hit = WindowFromPoint(new NativePoint { X = (rect.Left + rect.Right) / 2, Y = rect.Bottom - 5 });
        return hwnd != IntPtr.Zero && GetAncestor(hit, 2) == hwnd;
    }
    private void ApplyVisuals()
    {
        if (disposed) return;
        Opacity = SystemParameters.HighContrast ? 1 : options.OpacityPercent / 100d;
        FontSize = options.TextSize;
        if (options.Font == "App font") SetResourceReference(FontFamilyProperty, "UiFontFamily"); else FontFamily = FontManager.Family(options.Font);
        Topmost = options.Topmost;
        bool transparent=options.TransparentBackground && !SystemParameters.HighContrast;
        if(transparent){OverlayFrame.Background=HitBackground;OverlayFrame.BorderBrush=Brushes.Transparent;OverlayFrame.BorderThickness=new(0);}
        else{OverlayFrame.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty,"SurfaceBrush");OverlayFrame.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty,"BorderBrush");OverlayFrame.BorderThickness=new(1);}
        OverlayHeader.Visibility=transparent&&options.Locked?Visibility.Collapsed:Visibility.Visible;
        WidgetLockButton.Content=options.Locked?"Unlock":"Lock";
        HeaderCaption.Text=widgetKey is null?"RMPCS · SYSTEM":widgetKey.StartsWith("Temp:",StringComparison.Ordinal)?"TEMPERATURE":widgetKey.ToUpperInvariant();
        if(widgetKey is not null) HeaderCaption.Text=options.Label(widgetKey,HeaderCaption.Text);
        CpuDisplay.Configure(options.Label("CPU", "CPU"), "Usage · 0–100%", options.Cpu && Owns("CPU"), options.CpuView!);
        MemoryDisplay.Configure(options.Label("RAM", "RAM"), "Used memory · 0–100%", options.Memory && Owns("RAM"), options.MemoryView!);
        string networkScale = $"Reference {options.NetworkScaleMiB} MiB/s · not link capacity";
        DownloadDisplay.Configure(options.Label("Download", "NETWORK DOWNLOAD"), networkScale, options.Network && Owns("Download"), options.NetworkView!);
        UploadDisplay.Configure(options.Label("Upload", "NETWORK UPLOAD"), networkScale, options.Network && Owns("Upload"), options.NetworkView!);
        DiskDisplay.Configure(options.Label("Drive", "SYSTEM DRIVE AVAILABLE"), "Available space · % of total capacity", options.DiskSpace && Owns("Drive"), options.DiskView!);
        UptimeDisplay.Configure(options.Label("Uptime", "WINDOWS UPTIME"), "Current 24-hour uptime cycle", options.Uptime && Owns("Uptime"), options.UptimeView!);
        ConfigureTemperatures();ConfigureGaming();ApplyGeometry();
        NoViews.Visibility = options.HasVisibleMetrics() ? Visibility.Collapsed : Visibility.Visible;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            long style = GetWindowLongPtrW(hwnd, -20).ToInt64();
            style = (style | 0x08000080L) & ~0x20L; // NOACTIVATE | TOOLWINDOW; explicit click-through opt-in
            if (options.ClickThrough) style |= 0x20L;
            Marshal.SetLastPInvokeError(0);
            if (SetWindowLongPtrW(hwnd, -20, new IntPtr(style)) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0 || !SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x37))
            { Error = "Overlay window controls are unavailable. The overlay has been hidden; use Settings to retry."; Hide(); }
            else Error = null;
        }
    }
    private bool unexpectedReported;
    private async void Tick(object? sender, EventArgs e)
    {
        if (disposed || !activeSession || testMode || widgetKey is not null || !options.HasVisibleMetrics()) return;
        if (inFlight)
        {
            if (!Monitoring.Fresh(System.Diagnostics.Stopwatch.GetElapsedTime(sampleStarted).TotalSeconds, options.IntervalSeconds))
            { previous = null; ClearReadings("Waiting for Windows; earlier readings are stale."); }
            return;
        }
        inFlight = true; sampleStarted = System.Diagnostics.Stopwatch.GetTimestamp(); int ticket = generation; var selected = options;
        try
        {
            var sampling=EffectiveSampling();
            var sample = await Task.Run(() => probe.Read(sampling));
            if (disposed || !activeSession || ticket != generation) return;
            if (!Monitoring.Fresh(System.Diagnostics.Stopwatch.GetElapsedTime(sampleStarted).TotalSeconds, selected.IntervalSeconds))
            { previous = null; ClearReadings("Windows returned a stale sample; waiting for a fresh reading."); return; }
            Render(Monitoring.Read(previous, sample)); previous = sample;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception or NotSupportedException or ArgumentException or System.Security.SecurityException)
        { if (!disposed && ticket == generation) { previous = null; ClearReadings("Windows counters are unavailable. Retrying at the selected interval."); } }
        catch (Exception ex)
        {
            // Anything else would reach the app's error handler every few seconds: record it once and keep retrying.
            if (!unexpectedReported) { unexpectedReported = true; ProblemReporter.Save("Overlay sampling error", ex.ToString()); }
            if (!disposed && ticket == generation) { previous = null; ClearReadings("Sampling hit an unexpected problem. Retrying at the selected interval."); }
        }
        finally { inFlight = false; }
    }
    private void ClearReadings(string text = "")
    {
        // When counters are unavailable or the displayed readings are cleared,
        // do not continue exporting the previous display snapshot.
        if(widgetKey is null && !testMode)temperaturePoller.InvalidateFeed();
        foreach (var display in Displays) display.Clear();
        SampleStatus.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        SampleStatus.Text = options.HasVisibleMetrics() ? text : "Sampling paused · no visible metric views";
        if(widgetKey is null)foreach(var child in widgets)child.ClearReadings(text);
    }
    internal void Render(MonitorReading value)
    {
        if(widgetKey is null)SampleGaming();
        if(widgetKey is null && options.Widgets)
        {
            if(!testMode)temperatureValues=temperaturePoller.Snapshot(EffectiveSampling().Temperatures);
            foreach(var child in widgets.Where(w=>w.IsVisible)){child.temperatureValues=temperatureValues;child.gameFrames=gameFrames;child.gameLatency=gameLatency;child.gamingMessage=gamingMessage;child.Render(value);}
            return; // The hidden host owns sampling, not duplicate graph rendering.
        }
        static string Percent(double? number) => number is double n && double.IsFinite(n) ? $"{n:F0}%" : "—";
        CpuDisplay.Update(Percent(value.Cpu), Percent(value.Cpu), value.Cpu);
        MemoryDisplay.Update(value.MemoryUsed is ulong used && value.MemoryTotal is ulong total ? $"{used / 1073741824d:F1} / {total / 1073741824d:F1} GiB ({value.MemoryPercent:F0}%)" : "—", Percent(value.MemoryPercent), value.MemoryPercent);
        static string Rate(double? number) => number is double n && double.IsFinite(n) && n >= 0 ? n >= 1048576 ? $"{n / 1048576:F1} MiB/s" : $"{n / 1024:F1} KiB/s" : "—";
        DownloadDisplay.Update(Rate(value.DownloadBytes), Rate(value.DownloadBytes).Replace(" ", "\n"), Monitoring.RelativePercent(value.DownloadBytes, options.NetworkScaleMiB * 1048576d));
        UploadDisplay.Update(Rate(value.UploadBytes), Rate(value.UploadBytes).Replace(" ", "\n"), Monitoring.RelativePercent(value.UploadBytes, options.NetworkScaleMiB * 1048576d));
        DiskDisplay.Update(value.DiskFree is ulong free ? $"{free / 1073741824d:F1} GiB available" : "—", Percent(value.DiskAvailablePercent), value.DiskAvailablePercent);
        var uptime = TimeSpan.FromMilliseconds(Math.Clamp(value.UptimeMilliseconds, 0, TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond));
        UptimeDisplay.Update($"{(int)uptime.TotalDays}d {uptime.Hours:00}:{uptime.Minutes:00}:{uptime.Seconds:00}", $"{(int)uptime.TotalDays}d\n{uptime.Hours:00}:{uptime.Minutes:00}", uptime.TotalMilliseconds % 86400000 / 86400000d * 100);
        SampleStatus.Text = "";
        SampleStatus.Visibility = Visibility.Collapsed;
        if(widgetKey is null && !testMode)temperatureValues=temperaturePoller.Snapshot(EffectiveSampling().Temperatures);
        RenderTemperatures(temperatureValues);RenderGaming();
    }
    private void Hide_Click(object sender, RoutedEventArgs e) { e.Handled = true; HideSession(); }
    private void Frame_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (options.Locked || options.ClickThrough || InteractiveChild(e.OriginalSource)) return;
        moving = true;
        try { DragMove(); options = CapturePosition(); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ArgumentException) { }
        finally { moving = false; QueuePosition(); }
    }
    internal OverlayPreferences CapturePosition()
    {
        var screens = SidebarDock.Screens(); var rect = Rectangle(this);
        var screen = screens.OrderByDescending(s => Overlap(s.Work, rect)).FirstOrDefault();
        if (screen.Work.Width <= 0 || screen.Work.Height <= 0) return options;
        return (options with { Monitor = screen.Device, Position = "Custom",
            X = (rect.Left - screen.Work.Left) / (double)Math.Max(1, screen.Work.Width - rect.Width),
            Y = (rect.Top - screen.Work.Top) / (double)Math.Max(1, screen.Work.Height - rect.Height) }).Normalize();
    }
    private void QueuePosition()
    {
        if (disposed || queued || placing || moving || resizing || !IsVisible) return;
        queued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            queued = false;
            try { Place(); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ArgumentException)
            { Error = "Overlay placement is unavailable. It has been hidden; use Settings to retry."; Hide(); Issue?.Invoke(Error); }
        }));
    }
    private void Place()
    {
        if (disposed || !IsVisible || placing || moving || resizing) return;
        placing = true;
        try
        {
            var screens = SidebarDock.Screens(); if (screens.Count == 0) throw new InvalidOperationException("No monitor available.");
            var owner = Rectangle(main);
            var screen = screens.FirstOrDefault(s => s.Device == options.Monitor);
            if (screen.Work.Width <= 0) screen = screens.OrderByDescending(s => Overlap(s.Work, owner)).First();
            var scale = VisualTreeHelper.GetDpi(this);
            MaxWidth = Math.Max(1, screen.Work.Width / scale.DpiScaleX); MaxHeight = Math.Max(1, screen.Work.Height / scale.DpiScaleY);
            MetricsScroll.MaxHeight = Math.Max(1, MaxHeight - 100);
            ApplyGeometry(); UpdateLayout();
            var current = Rectangle(this);
            var target = Monitoring.Place(screen.Work, current.Width, current.Height, options);
            if (!SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(options.PinToDesktop ? 1 : options.Topmost ? -1 : -2), target.Left, target.Top, target.Width, target.Height, 0x10)) throw new Win32Exception();
        }
        finally { placing = false; }
    }
    private IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // HWND_BOTTOM keeps this ordinary tool window behind applications, without depending on
        // undocumented Explorer/WorkerW parenting. Apply on every z-order change, including drag.
        if (message == 0x0046 && options.PinToDesktop && lParam != IntPtr.Zero)
        {
            var position = Marshal.PtrToStructure<NativeWindowPosition>(lParam);
            if ((position.Flags & 0x4) == 0)
            { position.After = new IntPtr(1); position.Flags |= 0x10; Marshal.StructureToPtr(position, lParam, false); }
        }
        if (message is 0x007E or 0x02E0 or 0x001A) QueuePosition(); // display / DPI / work-area change
        if (message == 0x0021) { handled = true; return new IntPtr(3); } // MA_NOACTIVATE, never steal keyboard focus
        return IntPtr.Zero;
    }
    private static long Overlap(ScreenArea a, ScreenArea b) => (long)Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) * Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top));
    private static ScreenArea Rectangle(Window window) => GetWindowRect(new WindowInteropHelper(window).Handle, out var rect) ? new(rect.Left, rect.Top, rect.Right, rect.Bottom) : new(0, 0, 1, 1);
    public void Dispose()
    {
        if (disposed) return; disposed = true; generation++; timer.Stop(); timer.Tick -= Tick;if(widgetKey is null)StopGaming();
        foreach(var child in widgets)child.Dispose();widgets.Clear();if(widgetKey is null)temperaturePoller.Reset();
        ThemeManager.Applied -= ApplyVisuals; source?.RemoveHook(Hook); Close(); previous = null; foreach (var display in Displays) display.Clear();
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeWindowPosition { public IntPtr Window, After; public int X, Y, Width, Height; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr GetWindowLongPtrW(IntPtr window, int index);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)] private static extern IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);
}
