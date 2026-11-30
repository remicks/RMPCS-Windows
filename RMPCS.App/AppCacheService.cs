using System.Diagnostics;
using System.IO;
using RMPCS.Core;
namespace RMPCS.App;
internal sealed record CacheApp(string Key,string Name,string[] Processes,string Base,string Kind);
internal sealed record CachePreview(CacheApp App,IReadOnlyList<(TempCleaner Cleaner,CleanupPreview Preview)> Parts,int Files,long Bytes,int Skipped,bool Limited);
internal static class AppCacheService
{
    private static string Local=>Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string Roaming=>Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    internal static CacheApp[] Catalog()=>[
        new("chrome","Google Chrome",["chrome"],Path.Combine(Local,@"Google\Chrome\User Data"),"chromium"),
        new("edge","Microsoft Edge",["msedge"],Path.Combine(Local,@"Microsoft\Edge\User Data"),"chromium"),
        new("firefox","Mozilla Firefox",["firefox"],Path.Combine(Local,@"Mozilla\Firefox\Profiles"),"firefox"),
        new("discord","Discord",["Discord"],Path.Combine(Roaming,"discord"),"electron"),
        new("vscode","Visual Studio Code",["Code"],Path.Combine(Roaming,"Code"),"electron"),
        new("brave","Brave Browser",["brave"],Path.Combine(Local,@"BraveSoftware\Brave-Browser\User Data"),"chromium"),
        new("vscode-insiders","Visual Studio Code - Insiders",["Code - Insiders"],Path.Combine(Roaming,"Code - Insiders"),"electron")];
    internal static bool Closed(CacheApp app)
    {
        try{foreach(string name in app.Processes){var processes=Process.GetProcessesByName(name);try{if(processes.Length>0)return false;}finally{foreach(var process in processes)process.Dispose();}}return true;}catch{return false;}
    }
    private static IEnumerable<string> Roots(CacheApp app)
    {
        if(!Catalog().Any(a=>a.Key==app.Key&&a.Base==app.Base&&a.Kind==app.Kind))throw new IOException("Unapproved cache target.");
        if(!SafeFileScope.Inside(app.Base,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))throw new IOException("Redirected cache roots outside this Windows profile are not supported.");
        if(!Directory.Exists(app.Base))yield break;SafeFileScope.NoLinks(app.Base);
        if(app.Kind=="electron"){foreach(string sub in AppCacheLayout.RelativeFolders(app.Kind))yield return Path.Combine(app.Base,sub);yield break;}
        int count=0;foreach(string profile in Directory.EnumerateDirectories(app.Base))
        {
            if(++count>64)yield break;SafeFileScope.NoLinks(profile);string name=Path.GetFileName(profile);
            if(app.Kind=="firefox"){foreach(string sub in AppCacheLayout.RelativeFolders(app.Kind))yield return Path.Combine(profile,sub);continue;}
            if(name!="Default"&&!(name.StartsWith("Profile ",StringComparison.Ordinal)&&name[8..].Length is >0 and <=3&&name[8..].All(char.IsAsciiDigit)))continue;
            foreach(string sub in AppCacheLayout.RelativeFolders(app.Kind))yield return Path.Combine(profile,sub);
        }
    }
    internal static CachePreview Scan(CacheApp app,CancellationToken cancel)
    {
        if(!Closed(app))throw new IOException("Close this app and its background processes before scanning.");
        var parts=new List<(TempCleaner,CleanupPreview)>();int skipped=0,total=0;long bytes=0;bool limited=false;var cutoff=DateTime.UtcNow.AddDays(-7);var clock=Stopwatch.StartNew();
        foreach(string root in Roots(app))
        {
            cancel.ThrowIfCancellationRequested();if(clock.Elapsed>TimeSpan.FromMinutes(2)){limited=true;break;}if(!Directory.Exists(root))continue;var inventory=FileInventory.Scan(root,false,cancel,Math.Max(1,10000-total));skipped+=inventory.Skipped;limited|=inventory.Limited;
            var files=new List<string>();long countBytes=0;
            // Times and sizes come from the inventory listing; Clean() re-verifies age and path per file before deleting.
            foreach(var info in inventory.Entries??[]){cancel.ThrowIfCancellationRequested();if(info.CreationUtc>=cutoff||info.LastWriteUtc>=cutoff)continue;files.Add(info.Path);countBytes=checked(countBytes+info.Length);}
            parts.Add((new TempCleaner([root]),new CleanupPreview(files,countBytes,0,cutoff)));total+=files.Count;bytes+=countBytes;if(total>=10000){limited=true;break;}
        }
        if(!Closed(app))throw new IOException("The app started during scanning. Close it and scan again.");return new(app,parts,total,bytes,skipped,limited);
    }
    internal static CleanupResult Clean(CachePreview preview,CancellationToken cancel)
    {
        int deleted=0,skipped=0;long bytes=0;var lastCheck=Stopwatch.StartNew();bool first=true;
        foreach(var part in preview.Parts)foreach(string path in part.Preview.Files)
        {
            // Listing every process costs ~1-2 ms, so re-check that the app is still closed before the
            // first file and then at most every 250 ms instead of before each of up to 10,000 files.
            bool check=first||lastCheck.ElapsedMilliseconds>=250;first=false;if(check)lastCheck.Restart();
            if(cancel.IsCancellationRequested||check&&!Closed(preview.App))return new(deleted,bytes,skipped+preview.Files-deleted-skipped);
            var result=part.Cleaner.Clean(new CleanupPreview([path],0,0,part.Preview.CutoffUtc));deleted+=result.Deleted;bytes+=result.Bytes;skipped+=result.Skipped;
        }
        return new(deleted,bytes,skipped);
    }
}
