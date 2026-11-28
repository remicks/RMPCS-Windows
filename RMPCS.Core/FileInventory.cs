namespace RMPCS.Core;
public sealed record FileInventoryResult(IReadOnlyList<string> Files,int Skipped,bool Limited);
public static class FileInventory
{
    private static readonly HashSet<string> Excluded=new(StringComparer.OrdinalIgnoreCase){"Windows","Program Files","Program Files (x86)","ProgramData","AppData","WindowsApps","steamapps","SteamLibrary","Epic Games","GOG Games","My Games","Saved Games",".git","node_modules",".venv","venv","$Recycle.Bin","System Volume Information"};
    public static FileInventoryResult Scan(string root,bool personal,CancellationToken cancel,int maximumFiles=20000)
    {
        root=personal?SafeFileScope.PersonalFolder(root):SafeFileScope.LocalFolder(root);var files=new List<string>();var pending=new Stack<string>();pending.Push(root);int skipped=0,entries=0;bool limited=false;var clock=System.Diagnostics.Stopwatch.StartNew();
        while(pending.TryPop(out var folder))
        {
            cancel.ThrowIfCancellationRequested();if(clock.Elapsed>TimeSpan.FromMinutes(2)){limited=true;break;}
            try
            {
                SafeFileScope.NoLinks(folder);
                if(personal&&(Path.GetFileName(folder).StartsWith('.')||Excluded.Contains(Path.GetFileName(folder))||Directory.Exists(Path.Combine(folder,".git"))||File.Exists(Path.Combine(folder,"package.json"))||Directory.EnumerateFiles(folder,"*.csproj").Take(1).Any()||Directory.EnumerateFiles(folder,"*.dll").Take(1).Any())){skipped++;continue;}
                foreach(var path in Directory.EnumerateFileSystemEntries(folder))
                {
                    cancel.ThrowIfCancellationRequested();if(++entries>50000||files.Count>=maximumFiles||clock.Elapsed>TimeSpan.FromMinutes(2)){limited=true;break;}
                    try
                    {
                        if(!SafeFileScope.Inside(path,root)){skipped++;continue;}var a=File.GetAttributes(path);
                        if((a&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden|FileAttributes.Offline|FileAttributes.Encrypted))!=0){skipped++;continue;}
                        if((a&FileAttributes.Directory)!=0){if(!personal||!Excluded.Contains(Path.GetFileName(path)))pending.Push(path);else skipped++;}
                        else if((a&FileAttributes.ReadOnly)==0)files.Add(path);else skipped++;
                    }
                    catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped++;}
                }
                if(limited)break;
            }
            catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped++;}
        }
        return new(files,skipped,limited);
    }
}
