using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using RMPCS.Core;

namespace RMPCS.App;

// Runs tray menu actions. Programs, settings pages and custom commands are always started as the
// signed-in user: when RMPCS is elevated they are handed to the running Windows shell (Explorer)
// so they never inherit RMPCS's administrator token. If that hand-off is unavailable, the action
// is refused rather than run elevated. Tools that need administrator rights show Windows' own UAC prompt.
internal static class TrayActionRunner
{
    internal static bool Elevated => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    // Absolute path for a fixed built-in program, or null when it is not present on this PC.
    internal static string? ProgramPath(TrayActionDefinition action)
    {
        if (action.Kind != TrayActionKind.Program) return null;
        string[] parts = action.Target.Split(':', 2);
        string root = parts[0] switch { "System32" => Environment.GetFolderPath(Environment.SpecialFolder.System), "Windows" => Environment.GetFolderPath(Environment.SpecialFolder.Windows), _ => "" };
        if (root.Length == 0 || parts.Length != 2) return null;
        string path = Path.GetFullPath(Path.Combine(root, parts[1]));
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
    }
    internal static bool Available(TrayActionDefinition action) => action.Kind switch
    {
        TrayActionKind.Program => ProgramPath(action) is not null,
        TrayActionKind.Native => action.Key != "power.hibernate" || IsPwrHibernateAllowed(),
        _ => true
    };

    internal static void Run(TrayActionDefinition action, Action<string> app)
    {
        switch (action.Kind)
        {
            case TrayActionKind.App: app(action.Key); return;
            case TrayActionKind.Native: Native(action.Key); return;
            case TrayActionKind.Program:
                Launch(ProgramPath(action) ?? throw new FileNotFoundException(action.Label + " is not available on this PC."), action.Arguments, Path.GetDirectoryName(ProgramPath(action))!);
                return;
            case TrayActionKind.Uri: Launch(action.Target, "", Environment.GetFolderPath(Environment.SpecialFolder.System)); return;
            case TrayActionKind.Custom:
                if (TrayActions.ValidateCustom(action.Label, action.Target, action.Arguments) is string problem) throw new InvalidDataException(problem);
                bool link = action.Target.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                if (!link && !File.Exists(action.Target) && !Directory.Exists(action.Target)) throw new FileNotFoundException("The custom command's program, file or folder was not found: " + action.Target);
                string folder = link ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : Directory.Exists(action.Target) ? action.Target : Path.GetDirectoryName(action.Target)!;
                Launch(action.Target, action.Arguments, folder); return;
        }
    }

    internal static void OpenFolder(string path) => Launch(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + path + "\"", Environment.GetFolderPath(Environment.SpecialFolder.Windows));
    internal static void OpenLink(Uri uri) => Launch(uri.AbsoluteUri, "", Environment.GetFolderPath(Environment.SpecialFolder.System));
    private static void Launch(string file, string arguments, string folder)
    {
        if (Elevated) { ShellLaunch(file, arguments, folder); return; }
        using var _ = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true, WorkingDirectory = folder });
    }

    // Asks the desktop's shell view to ShellExecute on our behalf, so the new process inherits
    // Explorer's standard-user token instead of this process's elevated token.
    internal static void ShellLaunch(string file, string arguments, string folder)
    {
        object? windows = null, desktop = null, browserObject = null, view = null, folderView = null, application = null;
        try
        {
            windows = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), true)!);
            object location = 0 /* CSIDL_DESKTOP */, root = null!;
            desktop = ((IShellWindows)windows!).FindWindowSW(ref location, ref root, 8 /* SWC_DESKTOP */, out _, 1 /* SWFO_NEEDDISPATCH */)
                ?? throw new InvalidOperationException("The Windows desktop shell is not available.");
            Guid service = new("4C96BE40-915C-11CF-99D3-00AA004AE837") /* SID_STopLevelBrowser */, browserId = typeof(IShellBrowser).GUID;
            Marshal.ThrowExceptionForHR(((IServiceProvider)desktop).QueryService(ref service, ref browserId, out browserObject));
            ((IShellBrowser)browserObject).QueryActiveShellView(out var activeView); view = activeView;
            Guid dispatch = new("00020400-0000-0000-C000-000000000046");
            ((IShellView)view).GetItemObject(0 /* SVGIO_BACKGROUND */, ref dispatch, out folderView);
            application = ((dynamic)folderView).Application;
            ((dynamic)application).ShellExecute(file, arguments, folder, "open", 1 /* SW_SHOWNORMAL */);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidOperationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            throw new InvalidOperationException("RMPCS is running as administrator and could not hand this action to the Windows desktop to run as your normal account, so it was not started. Make sure File Explorer is running, or open RMPCS without administrator rights.", ex);
        }
        finally { foreach (var item in new[] { application, folderView, view, browserObject, desktop, windows }) if (item is not null && Marshal.IsComObject(item)) Marshal.FinalReleaseComObject(item); }
    }

    private static void Native(string key)
    {
        switch (key)
        {
            case "power.lock": if (!LockWorkStation()) throw new System.ComponentModel.Win32Exception(); break;
            case "power.displayoff": PostMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2)); break; // HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, off
            case "power.sleep": if (!SetSuspendState(false, false, false)) throw new System.ComponentModel.Win32Exception(); break;
            case "power.hibernate": if (!SetSuspendState(true, false, false)) throw new System.ComponentModel.Win32Exception(); break;
            case "quick.recyclebin": CleanupPreviewService.EmptyBin(); break;
            case "quick.clipboard": if (!OpenClipboard(IntPtr.Zero)) throw new System.ComponentModel.Win32Exception(); try { EmptyClipboard(); } finally { CloseClipboard(); } break;
            case "quick.desktop": ShowDesktop(); break;
            case "quick.mute": MediaKey(0xAD); break;      // VK_VOLUME_MUTE
            case "quick.playpause": MediaKey(0xB3); break; // VK_MEDIA_PLAY_PAUSE
            case "dir.temp": OpenFolder(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)); break;
            default: throw new InvalidOperationException("Unknown tray action.");
        }
    }
    private static void ShowDesktop()
    {
        object? shell = null;
        try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!); ((dynamic)shell!).ToggleDesktop(); }
        finally { if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell); }
    }
    private static void MediaKey(ushort key)
    {
        var inputs = new[] { new Input { Type = 1, Key = new KeyInput { Virtual = key } }, new Input { Type = 1, Key = new KeyInput { Virtual = key, Flags = 2 } } };
        if (SendInput(2, inputs, Marshal.SizeOf<Input>()) != 2) throw new System.ComponentModel.Win32Exception();
    }

    [StructLayout(LayoutKind.Sequential)] private struct KeyInput { public ushort Virtual, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] private struct Input { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public KeyInput Key; }
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool LockWorkStation();
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("powrprof.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)] private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool force, [MarshalAs(UnmanagedType.U1)] bool disableWake);
    [DllImport("powrprof.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool IsPwrHibernateAllowed();
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);

    // Dual interface (exdisp.h): vtable order after IDispatch. Unused members only reserve their slots.
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        void get_Count(); void Item(); void _NewEnum(); void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([MarshalAs(UnmanagedType.Struct)] ref object location, [MarshalAs(UnmanagedType.Struct)] ref object root, int options, out int window, int flags);
    }
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object result);
    }
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB(); void SetStatusTextSB();
        void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject(); void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
        void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out IShellView view);
    }
    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView
    {
        void GetWindow(); void ContextSensitiveHelp(); void TranslateAccelerator(); void EnableModeless(); void UIActivate(); void Refresh();
        void CreateViewWindow(); void DestroyViewWindow(); void GetCurrentInfo(); void AddPropertySheetPages(); void SaveViewState(); void SelectItem();
        void GetItemObject(uint item, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object result);
    }
}
