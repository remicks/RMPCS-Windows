using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace RMPCS.Core;

internal static class WindowsFile
{
    internal static FileStream OpenDuplicate(string path,string root,bool delete,out string identity)
    {
        _=SafeFileScope.PersonalFolder(root);SafeFileScope.NoLinks(path);
        if(!SafeFileScope.Inside(path,root))throw new IOException("File is outside the selected folder.");
        var handle=CreateFileW(path,0x80000000u|(delete?0x10000u:0),1,IntPtr.Zero,3,0x00200000,IntPtr.Zero);
        try
        {
            if(handle.IsInvalid)throw new IOException("File is in use or inaccessible.");
            identity=DuplicateIdentity(handle,path,root);NoExtraStreams(path);return new FileStream(handle,FileAccess.Read);
        }
        catch{handle.Dispose();throw;}
    }
    private static string DuplicateIdentity(SafeFileHandle handle,string path,string root)
    {
        var final=new StringBuilder(32768);uint length=GetFinalPathNameByHandleW(handle,final,(uint)final.Capacity,0);string resolved=final.ToString();if(resolved.StartsWith(@"\\?\",StringComparison.Ordinal))resolved=resolved[4..];
        const uint excluded=(uint)(FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.ReadOnly|FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline|FileAttributes.Encrypted)|0x440000;
        if(length==0||length>=final.Capacity||!resolved.Equals(Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)||!SafeFileScope.Inside(resolved,root)||!GetFileInformationByHandle(handle,out var info)||info.Links!=1||(info.Attributes&excluded)!=0)throw new IOException("Linked, protected, cloud or changed file was skipped.");
        return $"{info.Volume:X8}:{info.IndexHigh:X8}{info.IndexLow:X8}:{info.SizeHigh:X8}{info.SizeLow:X8}:{info.Created.dwHighDateTime:X8}{info.Created.dwLowDateTime:X8}:{info.Written.dwHighDateTime:X8}{info.Written.dwLowDateTime:X8}";
    }
    internal static void RemoveDuplicate(FileStream file,string path,string root,string identity)
    {
        SafeFileScope.NoLinks(path);if(DuplicateIdentity(file.SafeFileHandle,path,root)!=identity)throw new IOException("File changed during comparison.");NoExtraStreams(path);
        var disposition=new Disposition{Delete=true};if(!SetFileInformationByHandle(file.SafeFileHandle,4,ref disposition,(uint)Marshal.SizeOf<Disposition>()))throw new IOException("Windows refused removal.");
    }
    private static void NoExtraStreams(string path)
    {
        IntPtr find=FindFirstStreamW(path,0,out var data,0);if(find==new IntPtr(-1))throw new IOException("Cannot verify file data streams.");
        try{if(data.Name!="::$DATA"||FindNextStreamW(find,out _)||Marshal.GetLastWin32Error()!=38)throw new IOException("Files with extra data streams are excluded.");}finally{FindClose(find);}
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct StreamData{public long Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)]public string Name;}
    // One GetFileAttributesW call: null when the item is missing or unreadable (callers treat that exactly
    // as they did File.Exists=false / a failed File.GetAttributes), without exceptions or extra existence probes.
    internal static FileAttributes? Attributes(string path){uint a=GetFileAttributesW(path);return a==uint.MaxValue?null:(FileAttributes)a;}
    // true = present, false = Windows says the file or a parent folder is missing, null = could not tell (access, device or path errors).
    internal static bool? Exists(string path){if(GetFileAttributesW(path)!=uint.MaxValue)return true;int error=Marshal.GetLastWin32Error();return error is 2 or 3?false:null;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]private static extern uint GetFileAttributesW(string path);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]private static extern IntPtr FindFirstStreamW(string path,int level,out StreamData data,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]private static extern bool FindNextStreamW(IntPtr find,out StreamData data);
    [DllImport("kernel32.dll",ExactSpelling=true)][return:MarshalAs(UnmanagedType.Bool)]private static extern bool FindClose(IntPtr find);
    internal static void ValidateArchiveDestination(FileStream file, string path)
    {
        var final = new StringBuilder(32768);
        uint length = GetFinalPathNameByHandleW(file.SafeFileHandle, final, (uint)final.Capacity, 0);
        string resolved = final.ToString();
        if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) resolved = resolved[4..];
        if (length == 0 || length >= final.Capacity || !resolved.Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) ||
            !GetFileInformationByHandle(file.SafeFileHandle, out var info) || info.Links != 1 || (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0)
            throw new IOException("Archive destination is linked or could not be verified. Choose a local folder.");
    }
    internal static FileStream OpenLogRead(string path, string root, long maximumBytes)
    {
        var handle = CreateFileW(path, 0x80000000, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
        try
        {
            if (handle.IsInvalid) throw new IOException("Log unavailable or still being written.");
            var final = new StringBuilder(32768);
            uint length = GetFinalPathNameByHandleW(handle, final, (uint)final.Capacity, 0);
            if (length == 0 || length >= final.Capacity) throw new IOException("Cannot verify log path.");
            string resolved = final.ToString();
            if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) resolved = resolved[4..];
            if (!resolved.Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) || !resolved.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Log path changed or contains a folder link.");
            if (!GetFileInformationByHandle(handle, out var info) || (info.Attributes & (uint)(FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0 || info.Links != 1) throw new IOException("Linked or unsupported log refused.");
            long bytes = ((long)info.SizeHigh << 32) | info.SizeLow;
            if (bytes < 0 || bytes > maximumBytes) throw new IOException("Log exceeds the archive budget.");
            return new FileStream(handle, FileAccess.Read);
        }
        catch { handle.Dispose(); throw; }
    }
    // Preview identities are captured through a native handle, not from an
    // aggregate directory listing. The final destructive open must match.
    private static string CleanupIdentity(Information info) =>
        $"{info.Volume:X8}:{info.IndexHigh:X8}{info.IndexLow:X8}:{info.SizeHigh:X8}{info.SizeLow:X8}:{info.Created.dwHighDateTime:X8}{info.Created.dwLowDateTime:X8}:{info.Written.dwHighDateTime:X8}{info.Written.dwLowDateTime:X8}";

    private static bool EligibleCleanupInfo(SafeFileHandle handle, string path, string root, DateTime cutoff, out Information info)
    {
        info = default;
        var final = new StringBuilder(32768);
        uint length = GetFinalPathNameByHandleW(handle, final, (uint)final.Capacity, 0);
        if (length == 0 || length >= final.Capacity) return false;
        var resolved = final.ToString();
        if (resolved.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) resolved = @"\\" + resolved[8..];
        else if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) resolved = resolved[4..];
        if (!resolved.Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) ||
            !resolved.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !GetFileInformationByHandle(handle, out info)) return false;
        const uint excluded = (uint)(FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.ReadOnly);
        return (info.Attributes & excluded) == 0 && info.Links == 1 &&
            ToDateTime(info.Created) < cutoff && ToDateTime(info.Written) < cutoff;
    }

    internal static (string Identity, long Bytes)? CaptureCleanupIdentity(string path, string root, DateTime cutoff)
    {
        using var handle = CreateFileW(path, 0x81, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
        if (handle.IsInvalid || !EligibleCleanupInfo(handle, path, root, cutoff, out var info)) return null;
        return (CleanupIdentity(info), ((long)info.SizeHigh << 32) | info.SizeLow);
    }

    // Validate and delete through the same handle so a renamed/replaced path cannot
    // redirect an elevated cleanup to a different file after validation.
    public static long? DeleteEligible(string path, string root, DateTime cutoff, Func<IDisposable>? beforeDelete = null, string? expectedIdentity = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        // Deny concurrent writers and deletion/rename while validating the file.
        using var handle = CreateFileW(path, 0x00010080, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
        if (handle.IsInvalid) throw new IOException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
        if (!EligibleCleanupInfo(handle, path, root, cutoff, out var info)) return null;
        if (expectedIdentity is not null && !string.Equals(expectedIdentity, CleanupIdentity(info), StringComparison.Ordinal)) return null;
        using var admission = beforeDelete?.Invoke();
        var disposition = new Disposition { Delete = true };
        if (!SetFileInformationByHandle(handle, 4, ref disposition, (uint)Marshal.SizeOf<Disposition>()))
            throw new IOException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
        return ((long)info.SizeHigh << 32) | info.SizeLow;
    }

    private static DateTime ToDateTime(System.Runtime.InteropServices.ComTypes.FILETIME time) =>
        DateTime.FromFileTimeUtc(((long)(uint)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct Information
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Disposition { [MarshalAs(UnmanagedType.Bool)] public bool Delete; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint length, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Information info);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, ref Disposition info, uint size);
}

// v1.0.8: copies RMPCS's own files out of the old per-user folder (which the signed-in user controls) into the
// protected data folder. Reads go through a handle whose final path is checked, so a folder link cannot make the
// administrator process read or delete somewhere else.
public static class LegacyFiles
{
    public static bool Copy(string source, string root, string target, long maximumBytes)
    {
        if (File.Exists(target) || WindowsFile.Exists(source) != true) return false;
        string temp = target + ".tmp";
        try
        {
            using (var input = WindowsFile.OpenLogRead(source, root, maximumBytes))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            File.Move(temp, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
    public static bool Delete(string path, string root)
    {
        try { return WindowsFile.Exists(path) == true && WindowsFile.DeleteEligible(path, root, DateTime.MaxValue) is not null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
