using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RMPCS.Bootstrap
{
    // A separately approved, existing-install-only path. Do not share wizard actions.
    internal static class QuietUpdate
    {
        internal const string Flag="--quiet-update-only";
        internal const string PreviousVersion="2.0.9";
        internal const string TargetVersion="2.0.10";
        internal const string PreviousProduct="{A6035764-408E-4490-9D7C-DF469D56DAD5}";
        internal const string PreviousInventoryHash="f844b8bd925d500a857968b4ad9b60a03764b8493328be0114f544539e536768";
        internal const int PreviousInventoryCount=275;
        // Auxiliary file digest from the exact embedded MSI in the signed 2.0.9 Setup.
        internal const string PreviousCleanupHash="eb110ec9868c3782f6f57e1dfc62edb8cf3ef58be5ac5c55b1acfb9d69f26c19";
        internal const string PreviousExeComponent="{DAAA49F3-5E82-D979-F27A-8E9CFF482B91}";
        internal const string PreviousProductName="RMPCS - Rusty's PC Toolkit";
        internal const string Properties="RMPCSQUIETUPDATE=1 REBOOT=ReallySuppress MSIRESTARTMANAGERCONTROL=Disable MSIDISABLERMRESTART=1";
        private const string Inventory="RMPCS.files.txt";
        private const string Cleanup="TaskCleanup.ps1";
        private static readonly Regex CanonicalDrivePath=new Regex(@"\A[A-Za-z]:\\[^\r\n""]+\z",RegexOptions.CultureInvariant);
        private static readonly Regex Record=new Regex(@"\A([0-9a-f]{64})  ([A-Za-z0-9][A-Za-z0-9._ -]*)\z",RegexOptions.CultureInvariant);

        private static bool Reserved(string arg,string flag)
        { return String.Equals(arg,flag,StringComparison.OrdinalIgnoreCase)||arg.StartsWith(flag+"=",StringComparison.OrdinalIgnoreCase); }

        internal static bool IsQuietRequest(string[] args)
        { foreach(string arg in args)if(Reserved(arg,Flag)||Reserved(arg,"--expected-install-dir")||Reserved(arg,"--expected-installed-version"))return true;return false; }

        internal static bool TryParse(string[] args,string root,out string folder)
        {
            folder=null;
            try
            {
                if(args.Length!=5||args[0]!=Flag||args[1]!="--expected-install-dir"||args[3]!="--expected-installed-version"||
                    args[4]!=PreviousVersion||!CanonicalDrivePath.IsMatch(args[2])||
                    !String.Equals(args[2],Path.GetFullPath(args[2]),StringComparison.OrdinalIgnoreCase)||
                    !String.Equals(root,args[2],StringComparison.OrdinalIgnoreCase))return false;
                folder=root;return true;
            }
            catch(ArgumentException){return false;}
            catch(NotSupportedException){return false;}
            catch(IOException){return false;}
        }
        internal static int NormalizeExit(int code)
        { return code==0||code==3010||code==1618||code==1223?code:1603; }
        private static string Property(string code,string prop)
        {
            var value=new StringBuilder(1024);uint length=(uint)value.Capacity;
            // Null user SID + MSIINSTALLCONTEXT_MACHINE: never accept a per-user registration.
            return MsiGetProductInfoExW(code,null,4,prop,value,ref length)==0?value.ToString():null;
        }
        private static bool ExactRegisteredProduct(string folder)
        {
            Version oldVersion,targetVersion;
            var path=new StringBuilder(32768); uint chars=(uint)path.Capacity;
            if(MsiGetComponentPathExW(PreviousProduct,PreviousExeComponent,null,4,path,ref chars)!=3||
                !String.Equals(path.ToString(),Path.Combine(folder,"RMPCS.exe"),StringComparison.OrdinalIgnoreCase))return false;
            return Version.TryParse(PreviousVersion,out oldVersion)&&Version.TryParse(Program.VersionLabel,out targetVersion)&&targetVersion>oldVersion&&Program.VersionLabel==TargetVersion&&
                !Program.SameProductInstalled()&&Property(PreviousProduct,"State")=="5"&&
                Property(PreviousProduct,"VersionString")==PreviousVersion&&Property(PreviousProduct,"InstalledProductName")==PreviousProductName;
        }
        private static void VerifyInstalled(string folder)
        {
            Program.ProtectedPath(folder);
            // The expected digest is from v2.0.9's release-tag-bound public signature, not the installation.
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var manifest=OpenProtected(Path.Combine(folder,Inventory),65536))
            {
                if(BootstrapPolicy.Hash(manifest,false)!=PreviousInventoryHash)throw new InvalidDataException("Installed inventory is not the signed baseline.");
                manifest.Position=0;
                long total=0; int count=0;
                using(var lines=new StreamReader(manifest,Encoding.ASCII,false))
                {
                    string line;
                    while((line=lines.ReadLine())!=null)
                    {
                        Match row=Record.Match(line);if(!row.Success||++count>PreviousInventoryCount)throw new InvalidDataException("Installed inventory shape is invalid.");
                        string name=row.Groups[2].Value;
                        if(name.EndsWith(".",StringComparison.Ordinal)||name.EndsWith(" ",StringComparison.Ordinal)||!names.Add(name))
                            throw new InvalidDataException("Installed inventory file name is invalid.");
                        using(var file=OpenProtected(Path.Combine(folder,name),512L*1024*1024-total))
                        {
                            total+=file.Length;
                            if(BootstrapPolicy.Hash(file,false)!=row.Groups[1].Value)throw new InvalidDataException("Installed runtime does not match the signed baseline.");
                        }
                    }
                    if(count!=PreviousInventoryCount||!names.Contains("RMPCS.exe"))throw new InvalidDataException("Installed inventory is incomplete.");
                }
            }
            if(!names.Add(Inventory)||!names.Add(Cleanup))throw new InvalidDataException("Unexpected inventory auxiliary file.");
            using(var cleanup=OpenProtected(Path.Combine(folder,Cleanup),262144))
                if(BootstrapPolicy.Hash(cleanup,false)!=PreviousCleanupHash)throw new InvalidDataException("Installed cleanup script does not match the signed baseline package.");
            if(Directory.GetFileSystemEntries(folder).Length!=names.Count)throw new InvalidDataException("Installed runtime includes unexpected files.");
            foreach(string path in Directory.GetFileSystemEntries(folder))
                if(!File.Exists(path)||!names.Remove(Path.GetFileName(path)))throw new InvalidDataException("Installed runtime includes unexpected files.");
            if(names.Count!=0)throw new InvalidDataException("Installed runtime is incomplete.");
        }
        private static FileStream OpenProtected(string path,long capacity)
        {
            Program.ProtectedPath(path);
            var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length>capacity){file.Dispose();throw new InvalidDataException("Installed runtime exceeds verification limits.");}
            return file;
        }
        internal static int Run(string[] args)
        {
            string dir=null,msi=null;
            try
            {
                string canonical=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Degenerates Inc","RMPCS"),folder;
                if(!Program.Installer||!TryParse(args,canonical,out folder))return 1603;
                if(!ExactRegisteredProduct(folder))return 1603;
                if(SetupForm.RunningRmpcsMessage()!=null)return 1618;
                if(!SetupForm.IsElevated)
                {
                    // Only the already validated canonical path and pinned version are forwarded.
                    var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location)
                    { UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden,
                      Arguments=Flag+" --expected-install-dir \""+folder+"\" --expected-installed-version "+PreviousVersion };
                    using(var elevated=Process.Start(start)){if(elevated==null)return 1603;elevated.WaitForExit();return NormalizeExit(elevated.ExitCode);}
                }
                VerifyInstalled(folder);
                dir=SetupForm.StagingDirectory(); msi=Path.Combine(dir,"RMPCS.msi");
                using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("InstallerPayload"))
                using(var output=new FileStream(msi,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {if(source==null||source.Length<=0||source.Length>512L*1024*1024)return 1603; source.CopyTo(output);}
                using(var held=new FileStream(msi,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(BootstrapPolicy.Hash(held,false)!=Program.Manifest()["RMPCS.msi"]||!ExactRegisteredProduct(folder))return 1603;
                    if(SetupForm.RunningRmpcsMessage()!=null)return 1618;
                    IntPtr owner=IntPtr.Zero;
                    uint prior=MsiSetInternalUI(2,ref owner); // INSTALLUILEVEL_NONE; execute sequence only.
                    bool busy=false;
                    InstallerMessage handler=delegate(IntPtr context,uint type,string message){
                        uint kind=type&0xff000000;
                        if(kind==0x05000000||kind==0x19000000){busy=true;return 3;} // Abort; never close a running app.
                        return 0;
                    };
                    IntPtr old=MsiSetExternalUIW(handler,(1u<<5)|(1u<<25),IntPtr.Zero);
                    try
                    {
                        int result=unchecked((int)MsiInstallProductW(msi,Properties));
                        return busy?1618:NormalizeExit(result);
                    }
                    finally{MsiRestoreExternalUI(old,0,IntPtr.Zero);MsiSetInternalUI(prior,ref owner);GC.KeepAlive(handler);}
                }
            }
            catch(Win32Exception ex){return ex.NativeErrorCode==1223?1223:1603;}
            catch(InvalidDataException){return 1603;}
            catch(IOException){return 1603;}
            catch(UnauthorizedAccessException){return 1603;}
            catch(InvalidOperationException){return 1603;}
            catch(System.Security.SecurityException){return 1603;}
            catch(ArgumentException){return 1603;}
            catch(NotSupportedException){return 1603;}
            catch(EntryPointNotFoundException){return 1603;}
            finally
            {
                if(msi!=null)try{File.Delete(msi);}catch(IOException){}catch(UnauthorizedAccessException){}
                if(dir!=null)try{Directory.Delete(dir,false);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        internal static void Test(Action<bool> check)
        {
            string path=@"C:\Program Files\Degenerates Inc\RMPCS", parsed;
            string[] valid={Flag,"--expected-install-dir",path,"--expected-installed-version",PreviousVersion};
            check(IsQuietRequest(valid)&&TryParse(valid,path,out parsed)&&parsed==path);
            check(IsQuietRequest(new[]{"ignored",Flag})&&!TryParse(new[]{Flag},path,out parsed));
            check(IsQuietRequest(new[]{"--QUIET-UPDATE-ONLY"})&&!TryParse(new[]{"--QUIET-UPDATE-ONLY"},path,out parsed));
            foreach(string bad in new[]{@"C:Program Files\Degenerates Inc\RMPCS",@"C:\Program Files\Degenerates Inc\.\RMPCS",path+"\\",@"\\host\share\RMPCS",path+"\n",path+"\""})
            {valid[2]=bad;check(!TryParse(valid,path,out parsed));}
            valid[2]=path;
            foreach(string version in new[]{"2.0.2","2.0.3","2.0.4","2.0.8","2.0.10","2.0.9.0","2.0.09"," 2.0.9","2.0.9 ",""})
            {valid[4]=version;check(!TryParse(valid,path,out parsed));}
            valid[4]=PreviousVersion;check(TryParse(valid,path,out parsed));
            check(new Version(TargetVersion)>new Version(PreviousVersion));
            foreach(string malformed in new[]{Flag+"=true","--QUIET-UPDATE-ONLY=0","--expected-install-dir="+path,"--EXPECTED-INSTALLED-VERSION="+PreviousVersion})
                check(IsQuietRequest(new[]{malformed})&&!TryParse(new[]{malformed},path,out parsed));
            check(!IsQuietRequest(new[]{"--update"})&&Properties.Contains("REBOOT=ReallySuppress")&&!Properties.Contains("REINSTALL"));
            foreach(int code in new[]{0,1603,1618,3010,1223})check(NormalizeExit(code)==code);
            foreach(int code in new[]{1641,1602,1605,1619})check(NormalizeExit(code)==1603);
        }
        [UnmanagedFunctionPointer(CallingConvention.Winapi,CharSet=CharSet.Unicode)]
        private delegate int InstallerMessage(IntPtr context,uint type,[MarshalAs(UnmanagedType.LPWStr)]string message);
        [DllImport("msi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern int MsiGetComponentPathExW(string product,string component,string user,uint context,StringBuilder value,ref uint length);
        [DllImport("msi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern uint MsiGetProductInfoExW(string code,string user,uint context,string property,StringBuilder value,ref uint length);
        [DllImport("msi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern uint MsiInstallProductW(string package,string properties);
        [DllImport("msi.dll",ExactSpelling=true)]private static extern uint MsiSetInternalUI(uint level,ref IntPtr owner);
        [DllImport("msi.dll",ExactSpelling=true)]private static extern IntPtr MsiSetExternalUIW(InstallerMessage handler,uint filter,IntPtr context);
        [DllImport("msi.dll",EntryPoint="MsiSetExternalUIW",ExactSpelling=true)]private static extern IntPtr MsiRestoreExternalUI(IntPtr handler,uint filter,IntPtr context);
    }
}
