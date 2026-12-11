using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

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
        // v1.0.8: every parent folder is opened without delete sharing and re-checked for links before the move, so
        // none of them can be renamed or swapped for a link while the elevated shell moves the item.
        var held = LockParents(path);
        try
        {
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
        }
        finally { foreach (var handle in held) handle.Dispose(); }
        if (failure is not null) throw new IOException("The Recycle Bin could not be used: " + failure.Message, failure);
        return ok && !Path.Exists(path);
    }

    internal static List<SafeFileHandle> LockParents(string path)
    {
        var held = new List<SafeFileHandle>();
        try
        {
            var chain = new List<string>();
            for (string? folder = Path.GetDirectoryName(Path.GetFullPath(path)); folder is not null; folder = Path.GetDirectoryName(folder)) chain.Add(folder);
            chain.Reverse();
            foreach (string folder in chain)
            {
                // FILE_LIST_DIRECTORY | FILE_READ_ATTRIBUTES (an attributes-only handle is ignored by sharing rules),
                // share read+write but not delete, OPEN_EXISTING, BACKUP_SEMANTICS | OPEN_REPARSE_POINT.
                var handle = CreateFileW(folder, 0x81, 0x1 | 0x2, IntPtr.Zero, 3, 0x02000000 | 0x00200000, IntPtr.Zero);
                if (handle.IsInvalid) { handle.Dispose(); throw new IOException("A parent folder is in use or could not be checked, so nothing was moved: " + folder); }
                held.Add(handle);
                var final = new StringBuilder(32768);
                uint length = GetFinalPathNameByHandleW(handle, final, (uint)final.Capacity, 0);
                string resolved = final.ToString();
                if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) resolved = resolved[4..];
                if (length == 0 || length >= final.Capacity || !GetFileInformationByHandle(handle, out var info) || (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0 ||
                    !string.Equals(resolved.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("A parent folder is a link or changed while it was checked, so nothing was moved: " + folder);
            }
            return held;
        }
        catch { foreach (var handle in held) handle.Dispose(); throw; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Information
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint length, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Information info);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOperation
    {
        public nint Window; public uint Function; public string From; public string? To; public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool Aborted; public nint NameMappings; public string? ProgressTitle;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern int SHFileOperationW(ref FileOperation operation);
}
