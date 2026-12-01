using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

internal static class StartupLocationEditor
{
    private const string BackupPath=@"SOFTWARE\DegeneratesInc\RMPCS\DisabledStartup";
    private const string ApprovalPath=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
    private static string Sid {get{using var identity=WindowsIdentity.GetCurrent();return identity.User!.Value;}}
    internal static string Fingerprint(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    internal static string TaskFingerprint(string xml)
    {
        if(xml.Length>1_048_576)throw new InvalidDataException("Task definition exceeds the review limit.");
        using var input=new StringReader(xml);
        using var reader=System.Xml.XmlReader.Create(input,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1_048_576});
        var document=XDocument.Load(reader);
        var settings=document.Root?.Elements().FirstOrDefault(e=>e.Name.LocalName=="Settings");
        foreach(var field in settings?.Elements().Where(e=>e.Name.LocalName=="Enabled").ToArray()??[])field.Remove();
        return Fingerprint(document.ToString(SaveOptions.DisableFormatting));
    }
    internal static string FolderPath(string scope)=>scope switch
    {"UserFolder"=>Environment.GetFolderPath(Environment.SpecialFolder.Startup),"CommonFolder"=>Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),_=>throw new InvalidOperationException("Unsupported startup folder.")};
    private static RegistryHive Hive(string scope)=>scope is "UserFolder" or "User64"?RegistryHive.CurrentUser:RegistryHive.LocalMachine;
    private static string ApprovalKey(StartupEditSnapshot item)=>item.Kind=="Folder"?ApprovalPath:@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\"+(item.Scope=="Machine32"?"Run32":"Run");
    private static StartupEditSnapshot ReadApprovalSnapshot(StartupEditSnapshot item)=>item.Kind=="Folder"?FolderSnapshot(item.Scope,item.Name):RunApprovalSnapshot(item.Scope,item.Name);
    internal static StartupEditSnapshot RunApprovalSnapshot(string scope,string name)
    {
        var basis=new StartupEditSnapshot("RunApproval",scope,name,new string('A',64),true,null);StartupEditorPolicy.Validate(basis);
        using var runRoot=RegistryKey.OpenBaseKey(Hive(scope),scope=="Machine32"?RegistryView.Registry32:RegistryView.Registry64);
        using var run=runRoot.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")??throw new IOException("Run entry no longer exists.");
        var kind=run.GetValueKind(name);
        if(kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString) || run.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not string command)throw new IOException("Unsupported Run value.");
        using var approvedRoot=RegistryKey.OpenBaseKey(Hive(scope),RegistryView.Registry64);
        using var key=approvedRoot.OpenSubKey(ApprovalKey(basis));
        object? value=key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);byte[]? data=value as byte[];
        bool? enabled=value is null || value is byte[]?StartupEditorPolicy.ApprovalEnabled(data):null;
        return basis with{Fingerprint=Fingerprint(kind+"|"+command),Enabled=enabled==true,Approval=data is null||enabled is null?null:Convert.ToBase64String(data),Allowed=enabled is not null};
    }
    internal static StartupEditSnapshot FolderSnapshot(string scope,string name)
    {
        StartupEditorPolicy.Validate(new("Folder",scope,name,new string('A',64),true,null));
        string root=Path.GetFullPath(FolderPath(scope)),path=Path.Combine(root,name);
        if(path.StartsWith(@"\\",StringComparison.Ordinal))throw new IOException("Network startup folders cannot be changed here.");
        SafeFileScope.NoLinks(path);
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(file.Length>2L*1024*1024)throw new IOException("Startup file exceeds the review limit.");
        string hash=Convert.ToHexString(SHA256.HashData(file));
        using var machine=RegistryKey.OpenBaseKey(scope=="UserFolder"?RegistryHive.CurrentUser:RegistryHive.LocalMachine,RegistryView.Registry64);
        using var approval=machine.OpenSubKey(ApprovalPath);
        object? value=approval?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        byte[]? bytes=value as byte[];
        bool? enabled=value is null || value is byte[]?StartupEditorPolicy.ApprovalEnabled(bytes):null;
        return new("Folder",scope,name,hash,enabled==true,bytes is null||enabled is null?null:Convert.ToBase64String(bytes),enabled is not null);
    }
    internal static void Change(StartupEditSnapshot snapshot,bool requested)
    {
        using var identity=WindowsIdentity.GetCurrent();
        if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))throw new UnauthorizedAccessException("Administrator rights are required.");
        StartupEditorPolicy.Validate(snapshot);
        if(snapshot.Enabled==requested)return;
        using var lease=RunLease.AcquireStartup()??throw new InvalidOperationException("Another startup change is in progress. Try again when it finishes.");
        StartupBackupSecurity.Protect(true);
        using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
        using var backups=machine.OpenSubKey(BackupPath,true)??throw new IOException("Protected startup backup is unavailable.");
        string id="Location-"+StartupEditorPolicy.Id(snapshot,Sid);
        object? savedValue=backups.GetValue(id);
        if(savedValue is not null and not string)throw new InvalidDataException("Startup backup has an unexpected value type; it was preserved.");
        string? saved=savedValue as string;
        if(saved?.Length>32768)throw new InvalidDataException("Startup backup exceeds its limit.");
        var backup=saved is null?null:JsonSerializer.Deserialize<StartupEditBackup>(saved)??throw new InvalidDataException("Invalid startup backup.");
        var journal=backup;
        void Save(StartupEditSnapshot applied,StartupEditSnapshot? pending=null)
        {
            journal=pending is null?StartupEditJournal.Complete(journal??throw new InvalidOperationException("Missing startup journal."),applied):StartupEditJournal.Begin(Sid,applied,pending,journal);
            backups.SetValue(id,JsonSerializer.Serialize(journal));backups.Flush();
        }
        if(snapshot.Kind is "Folder" or "RunApproval")
        {
            var current=ReadApprovalSnapshot(snapshot);
            if(current!=snapshot)throw new InvalidOperationException("The shortcut or Windows approval changed. Refresh before retrying.");
            byte[]? before=snapshot.Approval is null?null:Convert.FromBase64String(snapshot.Approval);
            byte[]? next=backup is not null && backup.Original.Enabled==requested
                ? backup.Original.Approval is null?null:Convert.FromBase64String(backup.Original.Approval)
                : StartupEditorPolicy.SetApproval(before,requested,DateTime.UtcNow.ToFileTimeUtc());
            var applied=snapshot with{Enabled=requested,Approval=next is null?null:Convert.ToBase64String(next)};
            // Persist recovery data before a write. Nothing writes or moves the shortcut itself.
            Save(snapshot,applied);
            using var registry=RegistryKey.OpenBaseKey(Hive(snapshot.Scope),RegistryView.Registry64);
            using var key=registry.CreateSubKey(ApprovalKey(snapshot),true);
            if(ReadApprovalSnapshot(snapshot)!=snapshot)throw new InvalidOperationException("Startup entry changed before the write.");
            if(next is null)key.DeleteValue(snapshot.Name,false);else key.SetValue(snapshot.Name,next,RegistryValueKind.Binary);
            key.Flush();
            if(ReadApprovalSnapshot(snapshot)!=applied)throw new IOException("The changed startup state could not be verified. Refresh the list.");
            Save(applied);
        }
        else
        {
            object? service=null,folder=null,task=null;
            try
            {
                service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true)!);((dynamic)service!).Connect();
                int split=snapshot.Name.LastIndexOf('\\');folder=((dynamic)service).GetFolder(split==0?"\\":snapshot.Name[..split]);
                task=((dynamic)folder!).GetTask(snapshot.Name[(split+1)..]);
                if(TaskFingerprint((string)((dynamic)task).Xml)!=snapshot.Fingerprint || (bool)((dynamic)task).Enabled!=snapshot.Enabled)throw new InvalidOperationException("The task changed. Refresh before retrying.");
                Save(snapshot,snapshot with{Enabled=requested});
                ((dynamic)task).Enabled=requested; // Never RegisterTask, Run, Stop, change credentials or rewrite triggers.
                if((bool)((dynamic)task).Enabled!=requested || TaskFingerprint((string)((dynamic)task).Xml)!=snapshot.Fingerprint)throw new IOException("Task state could not be verified; refresh the list.");
                Save(snapshot with{Enabled=requested});
            }
            finally{TemperatureProbe.Release(task);TemperatureProbe.Release(folder);TemperatureProbe.Release(service);}
        }
    }
}
