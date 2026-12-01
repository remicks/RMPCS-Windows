using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

// #9 read-only startup inventory. Opens registry keys and task definitions for reading only and never
// writes, saves shortcuts or changes task state. Bounded: 1,000 tasks, 10 folder levels, 200 items per location.
internal static class StartupInventoryReader
{
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    internal static (IReadOnlyList<StartupLocationItem> Items, int HiddenWindowsTasks, string? TaskError) Read(bool includeWindowsTasks,string? selectedLocation=null)
    {
        var items = new List<StartupLocationItem>();
        if(selectedLocation is null or "User64" or "Approvals")RunEntries(items, RegistryHive.CurrentUser, RegistryView.Registry64, "Run", "Registry Run (this user)");
        if(selectedLocation is null or "Machine64" or "Approvals")RunEntries(items, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", "Registry Run (all users)");
        if(selectedLocation is null or "Machine32" or "Approvals")RunEntries(items, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", "Registry Run (all users, 32-bit)");
        if(selectedLocation is null or "UserFolder")Folder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, "Startup folder (this user)");
        if(selectedLocation is null or "CommonFolder")Folder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, "Startup folder (all users)");
        int hidden = 0; string? error = null;
        try { if(selectedLocation is null or "Tasks"){var result=Tasks(items,includeWindowsTasks);hidden=result.Hidden;if(result.Limited)error="The bounded task inventory or hidden-task count reached its limit; results are partial.";} }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidOperationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { error = ex.Message; }
        return (items, hidden, error);
    }
    private static byte[]? Approval(RegistryHive hive, string subkey, string name)
    {
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = root.OpenSubKey(Approved + subkey);
        return key?.GetValue(name) as byte[]; // missing value (no Windows override) or a non-binary value both read as null
    }
    private static void RunEntries(List<StartupLocationItem> items, RegistryHive hive, RegistryView view, string approvedKey, string location)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var run = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (run is null) return;
            foreach (string name in run.GetValueNames().Where(n => n.Length > 0).Take(200))
            {
                string target = run.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "(not a text value)";
                StartupEditSnapshot? edit=null;
                try{edit=StartupLocationEditor.RunApprovalSnapshot(hive==RegistryHive.CurrentUser?"User64":view==RegistryView.Registry32?"Machine32":"Machine64",name);}
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException){ }
                items.Add(new(StartupInventory.Clean(name, 120), location, StartupInventory.Clean(target), edit is not {Allowed:true}?"Unknown / unavailable":edit.Enabled?"On":"Turned off in Windows",edit));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { items.Add(new("(unreadable)", location, ex.Message, "Unknown")); }
    }
    private static void Folder(List<StartupLocationItem> items, string folder, RegistryHive hive, string location)
    {
        if (folder.Length == 0 || !Directory.Exists(folder)) return;
        object? shell = null;
        try
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles().Where(f => !f.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)).Take(200))
            {
                string target = file.FullName;
                if (file.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) && (file.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    try
                    {
                        shell ??= Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!);
                        dynamic link = ((dynamic)shell!).CreateShortcut(file.FullName); // reads the shortcut; never saved
                        try { target = ((string)link.TargetPath + " " + (string)link.Arguments).Trim(); } finally { TemperatureProbe.Release(link); }
                    }
                    catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { target = file.FullName + " (shortcut target unreadable)"; }
                }
                StartupEditSnapshot? edit=null;
                try{edit=StartupLocationEditor.FolderSnapshot(hive==RegistryHive.CurrentUser?"UserFolder":"CommonFolder",file.Name);}
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException){ }
                items.Add(new(StartupInventory.Clean(Path.GetFileNameWithoutExtension(file.Name), 120), location, StartupInventory.Clean(target), edit is not {Allowed:true}?"Unknown / unavailable":edit.Enabled?"On":"Turned off in Windows",edit));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { items.Add(new("(unreadable)", location, ex.Message, "Unknown")); }
        finally { TemperatureProbe.Release(shell); }
    }
    private static (int Hidden,bool Limited) Tasks(List<StartupLocationItem> items, bool includeWindows)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        int seen = 0, hidden = 0, hiddenSeen=0;
        var pending = new Stack<(object Folder, int Depth)>();
        try
        {
            service.Connect();
            pending.Push(((object)service.GetFolder("\\"), 0));
            while (pending.TryPop(out var entry) && seen < 1000)
            {
                dynamic folder = entry.Folder;
                try
                {
                    string path = folder.Path;
                    bool windows = StartupInventory.IsWindowsTask(path + "\\");
                    if (windows && !includeWindows) { hidden += Count(folder,entry.Depth,ref hiddenSeen); continue; }
                    foreach (dynamic task in folder.GetTasks(1)) // TASK_ENUM_HIDDEN
                    {
                        try
                        {
                            if (++seen > 1000) break;
                            bool boot = false, logon = false;
                            foreach (dynamic trigger in task.Definition.Triggers) { try { int type = trigger.Type; boot |= type == 8; logon |= type == 9; } finally { TemperatureProbe.Release(trigger); } }
                            if (!boot && !logon) continue;
                            string action = "";
                            foreach (dynamic step in task.Definition.Actions) { try { if (action.Length == 0 && (int)step.Type == 0) action = ((string)step.Path + " " + (string)step.Arguments).Trim(); } finally { TemperatureProbe.Release(step); } }
                            string taskPath=task.Path;bool enabled=task.Enabled;
                            var edit=new StartupEditSnapshot("Task","Tasks",taskPath,new string('0',64),enabled,null);
                            try{StartupEditorPolicy.Validate(edit);}catch(InvalidOperationException){edit=edit with{Allowed=false};}
                            if(edit.Allowed)edit=edit with{Fingerprint=StartupLocationEditor.TaskFingerprint((string)task.Xml)};
                            items.Add(new(StartupInventory.Clean(taskPath, 160), StartupInventory.TriggerLocation(boot, logon), StartupInventory.Clean(action.Length > 0 ? action : "(not a program action)"), enabled ? "On" : "Off (task disabled)",edit));
                        }
                        finally { TemperatureProbe.Release(task); }
                    }
                    if (entry.Depth < 10) foreach (dynamic child in folder.GetFolders(0)) pending.Push(((object)child, entry.Depth + 1));
                }
                finally { TemperatureProbe.Release(entry.Folder); }
            }
            return (hidden,seen>=1000||hiddenSeen>=1000);
        }
        finally {while(pending.TryPop(out var remaining))TemperatureProbe.Release(remaining.Folder); TemperatureProbe.Release(service); }
    }
    // Counts sign-in/startup tasks in a skipped Windows folder tree without listing them.
    private static int Count(dynamic folder,int depth,ref int seen)
    {
        int count = 0;
        foreach (dynamic task in folder.GetTasks(1)) { try { if(++seen>1000)break;foreach (dynamic trigger in task.Definition.Triggers) { try { if (StartupInventory.IsStartupTrigger((int)trigger.Type)) { count++; break; } } finally { TemperatureProbe.Release(trigger); } } } finally { TemperatureProbe.Release(task); } }
        if(depth<10&&seen<1000)foreach (dynamic child in folder.GetFolders(0)) { try { count += Count(child,depth+1,ref seen); } finally { TemperatureProbe.Release(child); } if(seen>=1000)break; }
        return count;
    }
}
