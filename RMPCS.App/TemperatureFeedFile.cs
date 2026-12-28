using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using RMPCS.Core;

namespace RMPCS.App;

// Elevated publisher writes only a fixed known filename in the established protected
// per-user RMPCS data tree. A normal user reads it without touching the driver.
// No input comes from the consumer and no network/IPC listener is created.
internal static class TemperatureFeedFile
{
    internal const string Name="temperatures-v1.json";
    private static readonly SecurityIdentifier Admins=new(WellKnownSidType.BuiltinAdministratorsSid,null);
    private static readonly SecurityIdentifier SystemSid=new(WellKnownSidType.LocalSystemSid,null);
    // TrustedInstaller may own an existing protected ancestor, never the data file.
    private static readonly SecurityIdentifier Installer=new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
    internal static FileSecurity SecurityFor(SecurityIdentifier reader)
    {
        var security=new FileSecurity();
        security.SetAccessRuleProtection(true,false);
        security.SetOwner(Admins);
        security.AddAccessRule(new(Admins,FileSystemRights.FullControl,AccessControlType.Allow));
        security.AddAccessRule(new(SystemSid,FileSystemRights.FullControl,AccessControlType.Allow));
        security.AddAccessRule(new(reader,FileSystemRights.ReadAndExecute,AccessControlType.Allow));
        return security;
    }
    internal static bool ExactFileAcl(FileSecurity security,SecurityIdentifier reader)
    {
        if(!security.AreAccessRulesProtected || security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner ||
            (!owner.Equals(Admins)&&!owner.Equals(SystemSid)))return false;
        var rules=security.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        if(rules.Length!=3 || rules.Any(r=>r.IsInherited || r.AccessControlType!=AccessControlType.Allow))return false;
        var required=FileSystemRights.ReadAndExecute|FileSystemRights.Synchronize;
        return rules.Count(r=>r.IdentityReference.Equals(Admins)&&r.FileSystemRights==FileSystemRights.FullControl)==1 &&
               rules.Count(r=>r.IdentityReference.Equals(SystemSid)&&r.FileSystemRights==FileSystemRights.FullControl)==1 &&
               rules.Count(r=>r.IdentityReference.Equals(reader)&&r.FileSystemRights==required)==1;
    }
    private static bool Trusted(IdentityReference? sid) => sid is not null &&
        (sid.Equals(Admins)||sid.Equals(SystemSid)||sid.Equals(Installer));

    private static bool HasDacl(FileSystemSecurity security)
    {
        // A null DACL grants everyone full access; an empty enumeration of
        // access rules is not proof that a directory is protected.
        var raw=new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(),0);
        return (raw.ControlFlags&ControlFlags.DiscretionaryAclPresent)!=0 && raw.DiscretionaryAcl is not null;
    }

    // An ancestor such as ProgramData can legitimately allow ordinary users
    // to create their own unrelated directories. It must not let them delete
    // or replace protected child directories, or take ownership/change its ACL.
    internal static bool ProtectedAnchorAcl(DirectorySecurity security,bool driveRoot=false)
    {
        if(!HasDacl(security)||!Trusted(security.GetOwner(typeof(SecurityIdentifier))))return false;
        FileSystemRights replace = FileSystemRights.DeleteSubdirectoriesAndFiles |
            FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        // Delete on the volume root itself cannot rename/delete that volume;
        // delete-child and ACL-control rights remain disallowed.
        if(!driveRoot)replace|=FileSystemRights.Delete;
        return !security.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(r =>
            r.AccessControlType==AccessControlType.Allow && (r.PropagationFlags&PropagationFlags.InheritOnly)==0 &&
            (r.FileSystemRights&replace)!=0 && !Trusted(r.IdentityReference));
    }

    private static void ValidateAnchors(string path)
    {
        SensorComponents.AssertPath(path);
        for(DirectoryInfo? dir=new(path);dir is not null;dir=dir.Parent)
        {
            if(!dir.Exists || (dir.Attributes&FileAttributes.ReparsePoint)!=0 || !ProtectedAnchorAcl(dir.GetAccessControl(),dir.Parent is null))
                throw new IOException("Temperature feed ancestor allows untrusted replacement or cannot be verified.");
        }
    }
    internal static void ValidateDirectory(string path)
    {
        if(!Directory.Exists(path))throw new IOException("Protected temperature directory is missing.");
        SensorComponents.AssertPath(path);
        var attrs=File.GetAttributes(path);
        if((attrs&FileAttributes.ReparsePoint)!=0 || (attrs&FileAttributes.Directory)==0)throw new IOException("Temperature directory is not ordinary.");
        SensorComponents.AssertProtected(path);
        // Unlike the existing broad checker, reject inherited-only permissions
        // that could allow a regular user to change the child files.
        var s=new DirectoryInfo(path).GetAccessControl();
        if(!HasDacl(s))throw new IOException("Temperature directory has no protective DACL.");
        foreach(FileSystemAccessRule r in s.GetAccessRules(true,true,typeof(SecurityIdentifier)))
            if(r.AccessControlType==AccessControlType.Allow &&
               (r.FileSystemRights&(FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership))!=0 &&
               !r.IdentityReference.Equals(Admins)&&!r.IdentityReference.Equals(SystemSid)&&!r.IdentityReference.Equals(Installer))
                throw new IOException("Temperature directory permits untrusted modifications.");
    }
    internal static void ValidateFile(string path,SecurityIdentifier reader)
    {
        SensorComponents.AssertPath(path);
        var attrs=File.GetAttributes(path);
        if((attrs&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0 ||
            !ExactFileAcl(new FileInfo(path).GetAccessControl(),reader))throw new IOException("Temperature feed ACL or file type invalid.");
    }
    private static void ValidateExisting(string path,SecurityIdentifier reader)
    {
        try{ValidateFile(path,reader);}
        catch(FileNotFoundException){}
    }
    private static void WithFeedLock(SecurityIdentifier reader,Action action)
    {
        // Account-scoped short lock prevents cooperating sessions from
        // replacing the fixed file while an expired previous snapshot is removed.
        using var gate=new Mutex(false,@"Global\DegeneratesInc.RMPCS.TemperatureFeed."+reader.Value);
        bool owned=false;
        try
        {
            try{owned=gate.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
            if(!owned)throw new IOException("Temperature feed writer is busy.");
            action();
        }
        finally{if(owned)gate.ReleaseMutex();}
    }
    private static (string Common,string Root,string Users,string Folder) Location(SecurityIdentifier reader)
    {
        string common=Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        if(common.StartsWith(@"\\",StringComparison.Ordinal)||new DriveInfo(Path.GetPathRoot(common)!).DriveType!=DriveType.Fixed)
            throw new IOException("Temperature feed must use local fixed storage.");
        string root=Path.Combine(common,"RMPCS"),users=Path.Combine(root,"Users"),folder=Path.Combine(users,reader.Value);
        // Publishing is read/validate only until the fixed feed file is staged.
        // Never create or repair state folders through the elevated optional feed.
        ValidateAnchors(common);
        if(!string.Equals(folder,AppData.Folder,StringComparison.OrdinalIgnoreCase))throw new IOException("Temperature path mismatch.");
        ValidateDirectory(root);ValidateDirectory(users);ValidateDirectory(folder);
        return(common,root,users,folder);
    }
    internal static void Write(TemperatureFeedSnapshot snapshot)
    {
        var data=TemperatureFeedPolicy.Serialize(snapshot);
        using var identity=WindowsIdentity.GetCurrent();
        var reader=identity.User ?? throw new InvalidOperationException("No local user SID.");
        if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Temperature publisher requires existing RMPCS administrator session.");
        WithFeedLock(reader,()=>WriteProtected(data,reader));
    }
    internal static void RemoveExpiredPrevious()
    {
        // No file creation or folder repair for users who never opted in.
        try
        {
            if(!File.Exists(AppData.File(Name)))return;
            using var identity=WindowsIdentity.GetCurrent();
            if(identity.User is not SecurityIdentifier reader || !new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))return;
            WithFeedLock(reader,()=>
            {
                var (common,root,users,folder)=Location(reader);
                string final=Path.Combine(folder,Name);
                ValidateFile(final,reader);
                byte[] previous;
                using(var stream=new FileStream(final,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(stream.Length is <=0 or >TemperatureFeedPolicy.MaximumBytes)return;
                    previous=new byte[(int)stream.Length];stream.ReadExactly(previous);
                    if(stream.ReadByte()!=-1)return;
                }
                if(!TemperatureFeedPolicy.ExpiredPreviousSnapshot(previous,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))return;
                ValidateAnchors(common);ValidateDirectory(root);ValidateDirectory(users);ValidateDirectory(folder);ValidateFile(final,reader);
                File.Delete(final); // Only this fixed, validated, recognized expired feed.
            });
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException or NotSupportedException){}
    }
    private static void WriteProtected(byte[] data,SecurityIdentifier reader)
    {
        var (common,root,users,folder)=Location(reader);
        string final=Path.Combine(folder,Name);
        ValidateExisting(final,reader);
        string staged=Path.Combine(folder,Name+".new-"+Guid.NewGuid().ToString("N"));
        bool created=false;
        try
        {
            using(var f=new FileInfo(staged).Create(FileMode.CreateNew,FileSystemRights.Write,FileShare.None,4096,FileOptions.WriteThrough,SecurityFor(reader)))
            {created=true;f.Write(data);f.Flush(true);}
            ValidateFile(staged,reader);
            ValidateAnchors(common);
            ValidateDirectory(root);ValidateDirectory(users);ValidateDirectory(folder);
            ValidateExisting(final,reader);
            // Same protected directory, no reparse, explicit ACL stays on the new inode.
            File.Move(staged,final,true);
            created=false;
            ValidateFile(final,reader);
        }
        finally
        {
            if(created)
                try{ValidateAnchors(common);ValidateDirectory(root);ValidateDirectory(users);ValidateDirectory(folder);ValidateFile(staged,reader);File.Delete(staged);}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        }
    }
}
