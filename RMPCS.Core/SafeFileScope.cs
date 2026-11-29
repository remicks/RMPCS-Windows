namespace RMPCS.Core;
public static class SafeFileScope
{
    public static bool Inside(string path,string root)=>Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    public static void NoLinks(string path)
    {
        // Same rule as before (missing ancestors are skipped, any existing reparse point rejects), using one attribute read per ancestor.
        for(string? p=Path.GetFullPath(path);p is not null;p=Path.GetDirectoryName(p))if(WindowsFile.Attributes(p) is FileAttributes a&&(a&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folders, files and cloud placeholders are not supported.");
    }
    public static string LocalFolder(string path)
    {
        if(!OperatingSystem.IsWindows()||path.Length<3||!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0)throw new IOException("Choose a normal local folder, without network or device paths.");
        string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));if(!Directory.Exists(full)||full.Equals(Path.TrimEndingDirectorySeparator(Path.GetPathRoot(full)!),StringComparison.OrdinalIgnoreCase)||new DriveInfo(Path.GetPathRoot(full)!).DriveType!=DriveType.Fixed)throw new IOException("Choose a folder on a local fixed drive, rather than the whole drive.");NoLinks(full);return full;
    }
    public static void LocalFile(string path)
    {
        if(path.Length<3||!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0)throw new IOException("Choose a normal local file without alternate streams.");
        string full=Path.GetFullPath(path);string parent=Path.GetDirectoryName(full)??throw new IOException("Choose a file, not a drive.");
        var type=new DriveInfo(Path.GetPathRoot(full)!).DriveType;
        if(!Directory.Exists(parent)||type is not (DriveType.Fixed or DriveType.Removable))throw new IOException("Choose a file on a local or removable drive.");
        NoLinks(full);
    }
    public static string PersonalFolder(string path)
    {
        string full=LocalFolder(path);
        var forbidden=new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),AppContext.BaseDirectory};
        if(forbidden.Where(p=>p.Length>0).Any(p=>full.Equals(Path.TrimEndingDirectorySeparator(p),StringComparison.OrdinalIgnoreCase)||Inside(full,p)))throw new IOException("System, installed-program, app-data and RMPCS folders are excluded. Choose personal documents, photos or media.");return full;
    }
    public static bool FileError(Exception ex)=>ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
