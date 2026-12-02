using System.IO;
using System.Runtime.InteropServices;

namespace RMPCS.App;

// Sends one already re-checked file or folder to the Recycle Bin through the Windows shell.
// If Windows cannot recycle it (for example the bin is turned off for that drive) the shell shows its own
// "delete permanently?" warning instead of deleting silently.
internal static class RecycleBinShell
{
    internal static bool Send(string path)
    {
        if (path.Length < 4 || path.Contains('\0')) return false;
        bool ok = false; Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var operation = new FileOperation { Function = 3, From = path + "\0", Flags = 0x4 | 0x10 | 0x40 | 0x400 | 0x4000 };
                ok = SHFileOperationW(ref operation) == 0 && !operation.Aborted;
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.IsBackground = true; thread.Start(); thread.Join();
        if (failure is not null) throw new IOException("The Recycle Bin could not be used: " + failure.Message, failure);
        return ok && !Path.Exists(path);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOperation
    {
        public nint Window; public uint Function; public string From; public string? To; public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool Aborted; public nint NameMappings; public string? ProgressTitle;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern int SHFileOperationW(ref FileOperation operation);
}
