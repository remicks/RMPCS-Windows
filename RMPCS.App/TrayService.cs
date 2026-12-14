using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace RMPCS.App;

// WPF-owned notification icon: no background maintenance or command execution.
internal sealed class TrayService : IDisposable
{
    private readonly HwndSource source;
    private readonly Action show, exit;
    private readonly Action toggleWindow;
    private readonly Func<bool>? canHideWindow;
    private readonly Action? openSettings;
    private readonly Func<uint, bool>? notificationOverride;
    private readonly Action? toggleOverlay, checkUpdates, toggleCarePause;
    private readonly Func<bool?>? carePaused;
    private readonly Func<IReadOnlyList<Control>>? actions;
    private readonly Action<RMPCS.Core.CompletionNotice>? completion;
    private readonly uint taskbarCreated;
    private IntPtr icon;
    // Status variants are drawn on first use; the shipped icon is the Ready look and the fallback.
    private readonly Dictionary<RMPCS.Core.TrayLook, IntPtr> looks = [];
    private RMPCS.Core.TrayLook look = RMPCS.Core.TrayLook.Ready;
    private bool added, disposed;
    private const int Callback = 0x8001;
    public bool Available => added && !disposed;
    public string Diagnostic { get; private set; } = "Not initialized";
    public TrayService(Action show, Action exit, Action<RMPCS.Core.CompletionNotice>? completion = null, Action? toggleOverlay = null, Func<IReadOnlyList<Control>>? actions = null, Action? toggleWindow = null, Func<uint, bool>? notificationOverride = null, Action? checkUpdates = null, Func<bool?>? carePaused = null, Action? toggleCarePause = null, Func<bool>? canHideWindow = null, Action? openSettings = null)
    {
        this.carePaused = carePaused; this.toggleCarePause = toggleCarePause;
        this.actions = actions;
        this.show = show; this.exit = exit;
        this.canHideWindow = canHideWindow; this.openSettings = openSettings;
        this.toggleWindow = toggleWindow ?? show;
        this.notificationOverride = notificationOverride;
        this.toggleOverlay = toggleOverlay;
        this.checkUpdates = checkUpdates;
        this.completion = completion;
        source = new HwndSource(new HwndSourceParameters(CompletionRelay.CurrentCaption) { Width = 0, Height = 0, WindowStyle = 0 });
        source.AddHook(Message);
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        icon = LoadImage(IntPtr.Zero, System.IO.Path.Combine(AppContext.BaseDirectory, "RMPCS.ico"), 1, 32, 32, 0x10);
        Diagnostic = "Icon handle created: " + (icon != IntPtr.Zero) + "; Win32 error: " + Marshal.GetLastWin32Error();
        if (icon != IntPtr.Zero) Add();
    }
    private NotifyData Data() => new() { Size = (uint)Marshal.SizeOf<NotifyData>(), Window = source.Handle, Id = 1,
        Flags = 1 | 2 | 4, CallbackMessage = Callback, Icon = IconFor(look), Tip = RMPCS.Core.TrayStatus.Tip(look), Info = "", InfoTitle = "" };
    private IntPtr IconFor(RMPCS.Core.TrayLook wanted)
    {
        if (wanted == RMPCS.Core.TrayLook.Ready || disposed) return icon;
        if (looks.TryGetValue(wanted, out var drawn)) return drawn;
        try { drawn = TrayIconFactory.Create(wanted); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Diagnostic = "Tray status icon unavailable: " + ex.Message; drawn = IntPtr.Zero; }
        if (drawn == IntPtr.Zero) return icon; // the tooltip still names the state
        looks[wanted] = drawn; return drawn;
    }
    public RMPCS.Core.TrayLook Look => look;
    /// <summary>True when the given look has a drawn status icon (checks only).</summary>
    internal bool HasDrawnIcon(RMPCS.Core.TrayLook wanted) => IconFor(wanted) != icon;
    private bool Send(uint message, ref NotifyData data) => notificationOverride?.Invoke(message) ?? ShellNotifyIcon(message, ref data);
    private void Add() { var data = Data(); added = Send(0, ref data); Diagnostic = "Tray registered: " + added + "; Win32 error: " + Marshal.GetLastWin32Error(); }
    public void Status(RMPCS.Core.TrayLook next)
    {
        bool changed = next != look; look = next;
        if (!Available || !changed) return;
        var data = Data(); Send(1, ref data);
    }
    // Runs when the user clicks the most recent notice (NIN_BALLOONUSERCLICK); cleared when it closes or times out.
    private Action? noticeClick;
    public void Notify(string text, Action? onClick = null)
    {
        noticeClick = onClick;
        if (!Available) return;
        var data = Data(); data.Flags = 0x10; data.InfoTitle = "Rusty's PC Toolkit"; data.Info = text; data.InfoFlags = 1;
        Send(1, ref data);
    }
    private IntPtr Message(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CompletionRelay.Message)
        {
            long value = wParam.ToInt64();
            if (lParam.ToInt64() == CompletionRelay.Marker && value is >= 1 and <= 6 && Enum.IsDefined((RMPCS.Core.CompletionNotice)(int)value)) completion?.Invoke((RMPCS.Core.CompletionNotice)(int)value);
            handled = true; return IntPtr.Zero;
        }
        if ((uint)message == taskbarCreated) { if (!disposed && icon != IntPtr.Zero) { Add(); if (!Available) show(); } }
        if (message == Callback)
        {
            int mouse = unchecked((int)lParam.ToInt64());
            // Act once per button release. WM_LBUTTONDBLCLK is an additional down event,
            // so handling it too would toggle three times for two clicks.
            if (HandleLeftButtonMessage(mouse)) { }
            else if (HandleNoticeMessage(mouse)) { }
            else if (mouse == 0x205)
            {
                var menu = BuildMenu();
                SetForegroundWindow(source.Handle);
                menu.Closed += (_, _) => PostMessage(source.Handle, 0, IntPtr.Zero, IntPtr.Zero);
                menu.IsOpen = true;
            }
            handled = true;
        }
        return IntPtr.Zero;
    }
    internal ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        bool hide = canHideWindow?.Invoke() == true;
        var open = new MenuItem { Header = hide ? "Hide RMPCS" : "Open RMPCS" };
        open.Click += (_, _) => { if (hide) { if (canHideWindow?.Invoke() == true) toggleWindow(); } else show(); };
        var quit = new MenuItem { Header = "Exit RMPCS" }; quit.Click += (_, _) => exit();
        menu.Items.Add(open);
        if (openSettings is not null)
        {
            var settings = new MenuItem { Header = "Settings" };
            settings.Click += (_, _) => openSettings();
            menu.Items.Add(settings);
        }
        if (toggleOverlay is not null) { var overlay = new MenuItem { Header = "Show / hide system overlay" }; overlay.Click += (_, _) => toggleOverlay(); menu.Items.Add(overlay); }
        if (checkUpdates is not null) { var updates = new MenuItem { Header = "Check for updates" }; updates.Click += (_, _) => checkUpdates(); menu.Items.Add(updates); }
        if (toggleCarePause is not null)
        {
            bool? paused = carePaused?.Invoke();
            var pause = new MenuItem { Header = paused == true ? "Resume automatic care" : "Pause automatic care", IsEnabled = paused is not null,
                ToolTip = paused is null ? "The pause setting could not be read." : "Holds scheduled maintenance until you resume it. Manual tools keep working." };
            pause.Click += (_, _) => toggleCarePause(); menu.Items.Add(pause);
        }
        // User-configured actions (Settings > Tray menu actions), built fresh on each right-click.
        try { var extra = actions?.Invoke() ?? []; if (extra.Count > 0) { menu.Items.Add(new Separator()); foreach (var item in extra) menu.Items.Add(item); } }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Diagnostic = "Tray actions unavailable: " + ex.Message; }
        menu.Items.Add(new Separator()); menu.Items.Add(quit);
        return menu;
    }
    public void Dispose()
    {
        if (disposed) return;
        if (added) { var data = Data(); Send(2, ref data); }
        disposed = true; added = false; source.Dispose();
        if (icon != IntPtr.Zero) { DestroyIcon(icon); icon = IntPtr.Zero; }
        foreach (var drawn in looks.Values) DestroyIcon(drawn);
        looks.Clear();
    }
    // 0x405 NIN_BALLOONUSERCLICK runs the notice's action once; 0x403 hide and 0x404 timeout drop it.
    internal bool HandleNoticeMessage(int message)
    {
        if (message is not (0x403 or 0x404 or 0x405)) return false;
        var click = noticeClick; noticeClick = null;
        if (message == 0x405) click?.Invoke();
        return true;
    }
    internal bool HandleLeftButtonMessage(int message)
    {
        if (message != 0x202) return false;
        toggleWindow(); return true;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyData
    {
        public uint Size; public IntPtr Window; public uint Id, Flags, CallbackMessage; public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags; public Guid Guid; public IntPtr BalloonIcon;
    }
    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyData data);
    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
