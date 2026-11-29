using System.Text.Json;
using RMPCS.Core;
internal static class FileToolsChecks
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    private static extern bool CreateHardLinkW(string link,string existing,IntPtr reserved);
    internal static void Run(Action<bool,string> check,string parent)
    {
        var prefs=new AppPreferences{UiFont="Montserrat",ThemeMode="Dark",CheckUpdatesOnLaunch=true,SidebarEnabled=true,SidebarReserveSpace=true,Overlay=new(){Enabled=true,Hotkey=true,Temperatures=new(){Enabled=true,Onboard=true}},TrayMenu=new(){ConfirmPower=false,Custom=[new("abcdef123456","My command",@"C:\Tools\app.exe","private-argument")],Items=[new("custom:abcdef123456","")]}}.Normalize();
        string json=SettingsBackup.Export(prefs,"0.14.0");var restored=SettingsBackup.Import(json);
        check(restored.UiFont==prefs.UiFont&&restored.ThemeMode==prefs.ThemeMode&&!restored.CheckUpdatesOnLaunch&&!restored.SidebarEnabled&&!restored.SidebarReserveSpace&&!restored.Overlay.Enabled&&!restored.Overlay.Hotkey&&!restored.Overlay.Temperatures.Onboard&&!restored.Overlay.Temperatures.Enabled,"portable-compatible settings retain appearance without activating imported monitoring/network/docking behavior");
        check(!json.Contains("private-argument")&&restored.TrayMenu.Custom.Length==0&&restored.TrayMenu.Items.Length==0&&restored.TrayMenu.ConfirmPower,"custom commands are omitted by default and restored power actions require confirmation");
        string custom=SettingsBackup.Export(prefs,"0.14.0",true);
        check(SettingsBackup.Import(custom).TrayMenu.Custom.Length==0&&SettingsBackup.Import(custom,true).TrayMenu.Custom.Length==1,"custom-command export and restore require separate explicit choices");
        foreach(string bad in new[]{"{}","not-json",new string('x',SettingsBackup.MaximumBytes+1),json.Replace("RMPCS.Settings","Other.Settings"),json.Replace("Dark","Light"),json.Replace("\"Schema\": 1","\"Schema\": 99")})
        {bool rejected=false;try{SettingsBackup.Import(bad);}catch(Exception ex)when(ex is InvalidDataException or JsonException){rejected=true;}check(rejected,"malformed, oversized, wrong-format, damaged or future-schema backups cannot restore preferences");}
        string root=Path.Combine(parent,"file-tools");Directory.CreateDirectory(root);
        string a=Path.Combine(root,"a.txt"),b=Path.Combine(root,"b.txt"),c=Path.Combine(root,"c.txt"),other=Path.Combine(root,"other.txt"),backup=Path.Combine(root,"settings.json");
        try
        {
            SettingsBackup.SaveFile(backup,json);check(SettingsBackup.Import(SettingsBackup.ReadFile(backup)).UiFont==prefs.UiFont,"settings backup files round-trip through local verified handles");bool noOverwrite=false;try{SettingsBackup.SaveFile(backup,"bad");}catch(IOException){noOverwrite=true;}check(noOverwrite&&File.ReadAllText(backup)==json,"backup export never overwrites an existing file");
            File.WriteAllText(a,"same fixture bytes");File.WriteAllText(b,"same fixture bytes");File.WriteAllText(c,"same fixture bytes");File.WriteAllText(other,"different fixture");
            string hidden=Path.Combine(root,"hidden.txt");File.WriteAllText(hidden,"same fixture bytes");File.SetAttributes(hidden,FileAttributes.Hidden);
            var inv=FileInventory.Scan(root,true,default);
            check(inv.Entries is {} listed&&listed.Select(e=>e.Path).SequenceEqual(inv.Files)&&listed.All(e=>e.Length==new FileInfo(e.Path).Length&&e.LastWriteUtc==File.GetLastWriteTimeUtc(e.Path)&&e.CreationUtc==File.GetCreationTimeUtc(e.Path))&&!inv.Files.Contains(hidden),"inventory sizes and times from the directory listing match the files and hidden files stay excluded");
            File.SetAttributes(hidden,FileAttributes.Normal);File.Delete(hidden);
            var scan=DuplicateCleaner.Scan(root,default);check(scan.Entries.Count==2&&File.Exists(a)&&File.Exists(b)&&File.Exists(c),"duplicate preview finds extra copies without selecting or deleting any file");
            var removed=scan.Remove([scan.Entries[0].Id],default);check(removed.Deleted==1&&File.Exists(scan.Entries[0].KeepPath)&&File.Exists(other),"explicit extra-copy removal retains the comparison copy and unrelated files");
            File.WriteAllText(b,"same fixture bytes");File.WriteAllText(c,"same fixture bytes");scan=DuplicateCleaner.Scan(root,default);File.WriteAllText(a,"changed keeper bytes");removed=scan.Remove(scan.Entries.Select(e=>e.Id),default);check(removed.Deleted==0&&File.Exists(b)&&File.Exists(c),"changed retained copy blocks deletion of every extra copy in its group");
            File.WriteAllText(a,"same fixture bytes");scan=DuplicateCleaner.Scan(root,default);string changed=scan.Entries[0].Path;File.WriteAllText(changed,"changed extra bytes");removed=scan.Remove([scan.Entries[0].Id],default);check(removed.Deleted==0&&File.Exists(changed),"changed extra copy is preserved after preview");
            File.WriteAllText(a,"same fixture bytes");File.WriteAllText(b,"same fixture bytes");File.WriteAllText(c,"same fixture bytes");File.WriteAllText(b+":fixture","important alternate stream");scan=DuplicateCleaner.Scan(root,default);check(scan.Entries.All(e=>e.Path!=b&&e.KeepPath!=b),"files with extra data streams cannot be selected or used as retained evidence");File.Delete(b+":fixture");
            File.SetAttributes(b,FileAttributes.ReadOnly);scan=DuplicateCleaner.Scan(root,default);check(scan.Entries.All(e=>e.Path!=b&&e.KeepPath!=b),"read-only personal files are excluded");File.SetAttributes(b,FileAttributes.Normal);
            string link=Path.Combine(root,"hardlink.txt");if(CreateHardLinkW(link,b,IntPtr.Zero)){try{scan=DuplicateCleaner.Scan(root,default);check(scan.Entries.All(e=>e.Path!=b&&e.KeepPath!=b&&e.Path!=link&&e.KeepPath!=link),"hard-linked data is excluded from duplicate candidates and retained evidence");}finally{File.Delete(link);}}else Console.WriteLine("SKIP: hard-link fixture blocked by environment: "+System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            scan=DuplicateCleaner.Scan(root,default);using(var locked=new FileStream(b,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){check(scan.Remove(scan.Entries.Where(e=>e.Path==b).Select(e=>e.Id),default).Deleted==0,"an extra copy opened exclusively after preview cannot be removed");}
            bool protectedRoot=false;try{DuplicateCleaner.Scan(Environment.GetFolderPath(Environment.SpecialFolder.Windows),default);}catch(IOException){protectedRoot=true;}check(protectedRoot,"system-folder scans fail before enumerating personal-file candidates");
            using var cancelled=new CancellationTokenSource();cancelled.Cancel();bool stopped=false;try{DuplicateCleaner.Scan(root,cancelled.Token);}catch(OperationCanceledException){stopped=true;}check(stopped&&File.Exists(a),"cancelled scanning performs no removal");
            scan=DuplicateCleaner.Scan(root,default);check(scan.Remove(["forged-id"],default).Deleted==0,"forged or unrelated selections cannot authorize removal");
            check(AppCacheLayout.RelativeFolders("chromium").SequenceEqual(new[]{@"Cache\Cache_Data","Code Cache","GPUCache"})&&AppCacheLayout.RelativeFolders("firefox").Single()==@"cache2\entries","app-cache policies use narrow reviewed subfolders rather than whole profiles");
            string profile=Path.Combine(root,"profile"),cache=Path.Combine(profile,@"Cache\Cache_Data");Directory.CreateDirectory(cache);string settings=Path.Combine(profile,"Preferences"),old=Path.Combine(cache,"old.bin");File.WriteAllText(settings,"important settings");File.WriteAllText(old,"cached fixture");File.SetCreationTimeUtc(old,DateTime.UtcNow.AddDays(-10));File.SetLastWriteTimeUtc(old,DateTime.UtcNow.AddDays(-10));var cleaner=new TempCleaner([cache]);var result=cleaner.Clean(cleaner.Scan(DateTime.UtcNow));check(result.Deleted==1&&File.ReadAllText(settings)=="important settings","cache-only cleanup preserves adjacent profile preferences");
            File.Delete(settings);Directory.Delete(cache);Directory.Delete(Path.Combine(profile,"Cache"));Directory.Delete(profile);
        }
        finally{foreach(string path in new[]{a,b,c,other,backup})if(File.Exists(path)){File.SetAttributes(path,FileAttributes.Normal);File.Delete(path);}if(Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root);}
    }
}
