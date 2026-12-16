using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyProduct("RMPCS")]
[assembly: AssemblyCompany("Degenerates Inc.")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace RMPCS.Bootstrap
{
    internal static class Program
    {
        internal static bool OfflinePortable { get {
#if OFFLINEPORTABLE
            return true;
#else
            return false;
#endif
        } }
        internal static bool OfflineInstaller { get {
#if OFFLINE
            return true;
#else
            return false;
#endif
        } }
        internal static async Task ExtractRedist(string root)
        {
            Directory.CreateDirectory(root);
            foreach(string name in BootstrapPolicy.RedistNames)
            {
                using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                using(var output=new FileStream(Path.Combine(root,name),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {if(source==null||source.Length<=0||source.Length>200L*1024*1024)throw new InvalidDataException("Missing or oversized embedded prerequisite.");await source.CopyToAsync(output);}
                // Check the staged copy, not only the embedded resource, before anything elevated reads it.
                using(var staged=new FileStream(Path.Combine(root,name),FileMode.Open,FileAccess.Read,FileShare.Read))
                    if(BootstrapPolicy.Hash(staged,false)!=Manifest("RedistManifest")[name])throw new InvalidDataException("Staged package integrity check failed: "+name);
            }
        }
        // Set by "--update" when RMPCS hands an update to this setup: keep the installed choices, install, then reopen RMPCS.
        internal static bool UpdateMode;
        internal static bool UpdateRequested(string[] args) { return args.Length == 1 && args[0] == "--update"; }
        internal static string VersionLabel { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        internal static bool SameProductInstalled() { return BootstrapPolicy.RequiresRepair(MsiQueryProductStateW(PackageIdentity.ProductCode)); }
        [DllImport("msi.dll", CharSet=CharSet.Unicode, ExactSpelling=true)] private static extern int MsiQueryProductStateW(string productCode);
        internal static bool Installer {
            get {
#if INSTALLER
                return true;
#else
                return false;
#endif
            }
        }
        internal static Dictionary<string, string> Manifest()
        { return Manifest("PayloadManifest"); }
        private static Dictionary<string,string> Manifest(string resource)
        { using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) using (var reader = new StreamReader(stream)) return BootstrapPolicy.ParseManifest(reader.ReadToEnd()); }
        internal static void ProtectedPath(string path)
        {
            for(string current=path;current!=null;current=Path.GetDirectoryName(current))
            {
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked installation paths cannot launch elevated sensor setup.");
                FileSystemSecurity acl=Directory.Exists(current)?(FileSystemSecurity)new DirectoryInfo(current).GetAccessControl():new FileInfo(current).GetAccessControl();
                Func<IdentityReference,bool> trusted=delegate(IdentityReference sid){return sid!=null&&(sid.Value=="S-1-5-32-544"||sid.Value=="S-1-5-18"||sid.Value=="S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");};
                if(!trusted(acl.GetOwner(typeof(SecurityIdentifier))))throw new IOException("Installation path owner is not protected.");
                foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier)))
                    if(rule.AccessControlType==AccessControlType.Allow&&(rule.PropagationFlags&PropagationFlags.InheritOnly)==0&&!trusted(rule.IdentityReference)&&(rule.FileSystemRights&(FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership))!=0)throw new IOException("Installation path allows non-administrator changes.");
                if(String.Equals(current,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),StringComparison.OrdinalIgnoreCase))break;
            }
        }
        internal static HeldPayload OpenInstalledSensorPayload(string root)
        {
            var held=new List<FileStream>();
            try
            {
                ProtectedPath(root);
                foreach(var entry in Manifest("InstalledSensorManifest"))
                {
                    string path=Path.Combine(root,entry.Key);ProtectedPath(path);
                    var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);held.Add(stream);
                    if(BootstrapPolicy.Hash(stream,false)!=entry.Value)throw new InvalidDataException("Installed sensor-setup helper integrity check failed. Use Settings after repairing RMPCS.");
                }
                return new HeldPayload(held);
            }
            catch{foreach(var stream in held)stream.Dispose();throw;}
        }
        internal static List<FileStream> OpenVerifiedPayload()
        {
            var held = new List<FileStream>();
            try
            {
                foreach (var entry in Manifest())
                {
                    var file = new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, entry.Key), FileMode.Open, FileAccess.Read, FileShare.Read);
                    held.Add(file); if (BootstrapPolicy.Hash(file, false) != entry.Value) throw new InvalidDataException("Payload integrity check failed: " + entry.Key);
                }
                return held;
            }
            catch { foreach (var file in held) file.Dispose(); throw; }
        }
        [STAThread]
        private static int Main(string[] args)
        {
            if(QuietUpdate.IsQuietRequest(args))return QuietUpdate.Run(args);
            if (Array.IndexOf(args, "--self-test") >= 0)
            {
                try
                {
                    int count = SelfTests();
                    if (args.Length == 2) File.WriteAllText(args[1], count + " bootstrap checks passed. No downloads, installation or application launch performed.");
                    return 0;
                }
                catch (Exception ex) { if (args.Length == 2) File.WriteAllText(args[1], ex.ToString()); return 1; }
            }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool smoke = Array.IndexOf(args, "--smoke-test") >= 0;
            bool progressCheck=args.Length==2&&args[0]=="--progress-ui-check";
            UpdateMode = Installer && UpdateRequested(args);
            bool preview = args.Length == 2 && (args[0] == "--ui-preview" || args[0] == "--ui-preview-options" || args[0] == "--ui-preview-finish" || args[0] == "--ui-preview-progress");
            try
            {
                if (Installer && !smoke && !preview && !progressCheck && !SetupForm.IsElevated)
                {
                    using(var elevated=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location) {UseShellExecute=true,Verb="runas",WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,Arguments=UpdateMode?"--update":""}))
                    {if(elevated==null)throw new IOException("Setup could not start.");elevated.WaitForExit();return elevated.ExitCode;}
                }
                if (!Installer && !smoke && !preview && !progressCheck && Array.IndexOf(args, "--setup") < 0)
                {
                    using (var ownership = new HeldPayload(OpenVerifiedPayload()))
                    {
                        try { using (var app = Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RMPCS.exe")) { UseShellExecute = true, Verb = "runas", WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory })) app.WaitForExit(); }
                        // Declining the Windows permission prompt is a normal choice, not a setup failure: RMPCS simply does not open.
                        catch (System.ComponentModel.Win32Exception ex) { if (ex.NativeErrorCode == 1223) return 1223; throw; }
                    }
                    return 0;
                }
                int checkExit=0;
                using (var form = new SetupForm(preview || progressCheck))
                {
                    if(progressCheck)form.Shown+=delegate {form.BeginInvoke((Action)(async delegate {
                        try {int count=await form.VerifyProgressUiAsync(args[1]);File.WriteAllText(args[1],count+" setup progress checks passed. No downloads, installation, removal, upgrade or app launch performed.");}
                        catch(Exception ex){checkExit=1;File.WriteAllText(args[1],ex.ToString());}
                        finally {form.EndProgressCheck();form.Close();}
                    }));};
                    if(UpdateMode && !smoke && !preview && !progressCheck)form.Shown+=delegate { form.BeginInvoke((Action)(async delegate { await form.UpdateAsync(); })); };
                    if(preview && args[0]=="--ui-preview-options")form.PreviewPage(1);
                    if(preview && args[0]=="--ui-preview-finish")form.PreviewPage(3);
                    if(preview && args[0]=="--ui-preview-progress")form.PreviewPage(2);
                    if (smoke || preview) form.Shown += delegate { form.BeginInvoke((Action)delegate {
                        if (!smoke) using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(0,0,form.Width,form.Height)); bitmap.Save(args[1], System.Drawing.Imaging.ImageFormat.Png); }
                        form.Close();
                    }); };
                    Application.Run(form);
                }
                return checkExit;
            }
            catch (Exception ex) { if(preview||progressCheck)File.WriteAllText(args[1],ex.ToString());else MessageBox.Show(ex.Message, "RMPCS setup could not continue", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
        }
        private static int SelfTests()
        {
            int count = 0;
            Action<bool> check = delegate(bool ok) { if (!ok) throw new InvalidDataException("Bootstrap self-test failed at " + (count + 1)); count++; };
            check(BootstrapPolicy.AcceptedExit(0) && BootstrapPolicy.AcceptedExit(3010) && !BootstrapPolicy.AcceptedExit(1602) && !BootstrapPolicy.AcceptedExit(1641));
            check(BootstrapPolicy.RequiresRepair(5)&&!BootstrapPolicy.RequiresRepair(-1)&&!BootstrapPolicy.RequiresRepair(0)&&!BootstrapPolicy.RequiresRepair(1));
            check(Guid.Parse(PackageIdentity.ProductCode).ToString("B").ToUpperInvariant()==PackageIdentity.ProductCode);
            for(int mask=0;mask<8;mask++)
            {
                string arguments=SetupChoices.MsiArguments(@"C:\safe path\RMPCS.msi",(mask&1)!=0,(mask&2)!=0,(mask&4)!=0);
                check(arguments.Contains("CREATE_DESKTOP="+((mask&1)!=0?"1":"0")) && arguments.Contains("CREATE_STARTMENU="+((mask&2)!=0?"1":"0")) && arguments.Contains("ALWAYS_ADMIN=1") && !arguments.Contains("RUN_AFTER"));
                check(!arguments.Contains("REINSTALL")&&SetupChoices.MsiArguments(@"C:\safe path\RMPCS.msi",(mask&1)!=0,(mask&2)!=0,(mask&4)!=0,true).EndsWith(" REINSTALL=ALL REINSTALLMODE=omus"));
            }
            QuietUpdate.Test(check);
            check(UpdateRequested(new[]{"--update"})&&!UpdateRequested(new string[0])&&!UpdateRequested(new[]{"--update","x"})&&!UpdateRequested(new[]{"--UPDATE"}));
            bool badPath=false;try{SetupChoices.MsiArguments("bad\"path",true,true,true);}catch(ArgumentException){badPath=true;}check(badPath);
            bool rejected = false; try { BootstrapPolicy.ParseManifest("../bad.exe|" + new string('a', 64)); } catch (InvalidDataException) { rejected = true; } check(rejected);
            using (var bytes = new MemoryStream(new byte[] {1,2,3})) check(BootstrapPolicy.Hash(bytes, false) == "039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81");
            check(BootstrapPolicy.RedistNames.Length == 2 && Array.IndexOf(BootstrapPolicy.RedistNames, "PawnIO_setup.exe") >= 0);
            check(!SetupChoices.OfferSensors(false,0,false)&&SetupChoices.OfferSensors(true,0,false));
            check(!SetupChoices.OfferSensors(true,3010,false)&&!SetupChoices.OfferSensors(true,0,true)&&!SetupChoices.OfferSensors(true,1602,false)&&!SetupChoices.OfferSensors(true,1603,false));
            if (Installer)
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("InstallerPayload")) check(BootstrapPolicy.Hash(stream, false) == Manifest()["RMPCS.msi"]);
                var helper=Manifest("InstalledSensorManifest");check(helper.ContainsKey("RMPCS.exe")&&helper.ContainsKey("RMPCS.dll")&&helper.ContainsKey("RMPCS.Core.dll")&&helper.ContainsKey("RMPCS.runtimeconfig.json"));
            }
            else { using (var held = new HeldPayload(OpenVerifiedPayload())) check(held.Count >= 5); }
            if(OfflineInstaller||OfflinePortable)
            {
                foreach(var entry in Manifest("RedistManifest"))
                    using(var file=OfflineInstaller?Assembly.GetExecutingAssembly().GetManifestResourceStream(entry.Key):(Stream)new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Redist",entry.Key),FileMode.Open,FileAccess.Read,FileShare.Read))
                        check(file!=null&&BootstrapPolicy.Hash(file,false)==entry.Value);
                check(Manifest("RedistManifest").Count==BootstrapPolicy.RedistNames.Length);
                if(OfflineInstaller)using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("RedistSources"))check(file!=null&&file.Length>0);
            }
            return count;
        }
        internal sealed class HeldPayload : IDisposable
        { private readonly List<FileStream> streams; public int Count { get { return streams.Count; } } public HeldPayload(List<FileStream> streams) { this.streams = streams; } public void Dispose() { foreach (var stream in streams) stream.Dispose(); } }
    }

    internal sealed partial class SetupForm : Form
    {
        private readonly Label status = new Label();
        private readonly Button proceed = new SetupButton(), cancel = new SetupButton();
        private readonly ThemedProgress progress = new ThemedProgress();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private bool busy, installing, restartRequired;
        private async Task ContinueAsync()
        {
            if (busy) return;
            busy = true; problems.Clear(); Stage("Preparing setup", "Preparing verified installation files..."); back.Visible=false; proceed.Enabled = false;
            string temp = null;
            bool sessionCompleted=false;
            try
            {
                if (Program.Installer) temp = StagingDirectory();
                if(Program.OfflineInstaller)await Program.ExtractRedist(Path.Combine(temp,"Redist"));
                if (Program.Installer)
                {
                    Stage("Preparing RMPCS", "Extracting and verifying the embedded Windows Installer package...");
                    string msi = Path.Combine(temp, "RMPCS.msi");
                    using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("InstallerPayload")) using (var dest = new FileStream(msi, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await source.CopyToAsync(dest);
                    using (var held = new FileStream(msi, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        await Task.Run((Action)delegate {if (BootstrapPolicy.Hash(held, false) != Program.Manifest()["RMPCS.msi"]) throw new InvalidDataException("Embedded installer integrity check failed.");});
                        bool repair=Program.SameProductInstalled();
                        operationHeading.Text=repair?"Repairing RMPCS":File.Exists(InstalledExe())?"Upgrading RMPCS":"Installing RMPCS";
                        int code = await InstallPackageAsync(msi,repair);
                        if (!BootstrapPolicy.AcceptedExit(code)) throw new InvalidOperationException(code == 1602 ? "RMPCS installation was cancelled." : "Windows Installer returned " + code + ". Review its message and retry.");
                        status.Text="RMPCS is installed.";
                        // Optional parts never turn an installed RMPCS into a failed setup: problems are listed on the All set page.
                        if(!Program.UpdateMode)
                        {
                            try{ApplyStartupChoice();}
                            catch(Exception ex){problems.Add("Start when you sign in: "+ex.Message+" Turn it on later in RMPCS Settings.");status.Text="Sign-in startup could not be changed: "+ex.Message;}
                        }
                        if(sensorChoice.Checked)
                        {
                            sensorSummary="Temperature sensors: put off until after a restart. Set them up later in RMPCS > Monitoring.";
                            if(SetupChoices.OfferSensors(true,code,restartRequired))
                            {
                                Stage("Optional temperature sensor setup","RMPCS is installed. Checking the installed helper before opening its own review window...");
                                try
                                {
                                    using(var helper=Program.OpenInstalledSensorPayload(Path.GetDirectoryName(InstalledExe())))
                                    {
                                        string sensorArgs=Program.OfflineInstaller?"--sensor-setup --redist \""+Path.Combine(temp,"Redist")+"\"":"--sensor-setup";
                                        int sensors=await ExecuteAsync(InstalledExe(),sensorArgs,true,true);
                                        if(sensors==3010)restartRequired=true;
                                        sensorSummary=sensors==0?"Temperature sensors: components checked. Turn on sensor reads in RMPCS Settings.":sensors==3010?"Temperature sensors: restart Windows first. Monitoring stays off.":"Temperature sensors: skipped or not finished. Try again from RMPCS > Monitoring.";
                                    }
                                }
                                catch(Exception ex){sensorSummary="Temperature sensors: not set up.";problems.Add("Temperature sensors: "+ex.Message+" Try again from RMPCS > Monitoring.");status.Text="Temperature sensor setup could not finish: "+ex.Message;}
                            }
                        }
                        CompleteSetup(code == 3010 || restartRequired ? 3010 : 0);
                    }
                }
                else
                {
                    Stage("RMPCS is opening", "Verifying the portable application. This launcher keeps its payload files protected until the app closes.");
                    int code;
                    using (var held = new Program.HeldPayload(Program.OpenVerifiedPayload())) code=await ExecuteAsync(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RMPCS.exe"), "", true);
                    if(code!=0)throw new InvalidOperationException("RMPCS closed with exit code "+code+". Review the application before retrying.");
                    status.Text = "RMPCS session finished.";
                    sessionCompleted=true;
                }
            }
            catch (OperationCanceledException) { status.Text = "Setup was cancelled or timed out before the next step. Close and reopen setup to retry."; }
            catch (System.ComponentModel.Win32Exception ex) { if (ex.NativeErrorCode != 1223) { status.Text = ex.Message; MessageBox.Show(this, ex.Message, "Setup did not complete", MessageBoxButtons.OK, MessageBoxIcon.Warning); } else status.Text = "The Windows permission prompt was declined, so that step did not run. Anything already completed is kept. Open this launcher again and approve the prompt to continue."; }
            catch (Exception ex) { status.Text = ex.Message; MessageBox.Show(this, ex.Message, "Setup did not complete", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally
            {
                installing = busy = false; cancel.Enabled = true; cancel.Text="Close";
                if(completed){progress.Style=ProgressBarStyle.Blocks;progress.Value=100;}else if(sessionCompleted)PortableSessionFinished();else OperationDidNotComplete();
                proceed.Enabled = !cancellation.IsCancellationRequested; progress.Style = ProgressBarStyle.Blocks;
                if (temp != null) { foreach(string name in BootstrapPolicy.RedistNames)try{File.Delete(Path.Combine(temp,"Redist",name));}catch(IOException){}catch(UnauthorizedAccessException){}try{Directory.Delete(Path.Combine(temp,"Redist"),false);}catch(IOException){}catch(UnauthorizedAccessException){}foreach (string name in new[] { "RMPCS.msi" }) try { File.Delete(Path.Combine(temp, name)); } catch (IOException) { } catch (UnauthorizedAccessException) { } try { Directory.Delete(temp, false); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
        }
        private async Task<int> ExecuteAsync(string executable, string arguments, bool elevated,bool sensors=false)
        {
            cancellation.Token.ThrowIfCancellationRequested();
            installing = true; cancel.Enabled = false; progress.Style = ProgressBarStyle.Marquee;
            status.Text = sensors?"RMPCS is installed. Review the optional sensor window, complete or skip setup, then close that window to return here.":"Follow the " + (Program.Installer || elevated ? "Windows/Microsoft installer" : "RMPCS application") + " window. Waiting for it to finish...";
            operationHint.Text=sensors?"This optional step has its own review and vendor setup. Cancelling it does not roll back RMPCS. Nothing enables monitoring automatically.":Program.Installer||elevated?"This window remains open. Windows Installer displays detailed progress in its own window. To cancel, use that window and allow any rollback to finish.":"RMPCS is running. Close the application when you are finished; the portable launcher will keep its verified payload protected until then.";
            var start = new ProcessStartInfo(executable, arguments) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(executable) };
            if (elevated) start.Verb = "runas";
            try { using (var process = Process.Start(start)) { if (process == null) throw new IOException("The process did not start."); await Task.Run((Action)process.WaitForExit); return process.ExitCode; } }
            finally { installing = false; cancel.Enabled = true; }
        }
        // Elevated setup runs the MSI (and, offline, the sensor packages) from here, so the folder must be one that only
        // administrators can write: a new folder under %windir%\Temp (never the user's own %TEMP%, which any program
        // running as the user can write to and plant DLLs in), created by this elevated process with a protected ACL
        // for SYSTEM and Administrators only. Files are hashed again after staging, before they run.
        internal static string StagingDirectory()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
            for (string current = root; current != null; current = Path.GetDirectoryName(PathCompat.TrimEndingDirectorySeparatorCompat(current))) if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("The Windows temporary folder is a folder link. Setup stopped; nothing was installed.");
            string path = Path.Combine(root, "RMPCS-setup-" + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(path) || File.Exists(path)) throw new IOException("The setup staging folder already exists. Setup stopped; nothing was installed.");
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var security = new DirectorySecurity(); security.SetAccessRuleProtection(true, false); security.SetOwner(admins);
            foreach (var sid in new[] { system, admins }) security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.CreateDirectory(path, security);
            AssertAdminOnly(path);
            return path;
        }
        // An existing folder would keep its own ACL, so confirm the one we got: no link, admin owner, no other writers.
        internal static void AssertAdminOnly(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("The setup staging folder is a link. Setup stopped; nothing was installed.");
            var acl = new DirectoryInfo(path).GetAccessControl();
            Func<IdentityReference,bool> trusted = delegate(IdentityReference sid) { return sid != null && (sid.Value == "S-1-5-32-544" || sid.Value == "S-1-5-18"); };
            if (!trusted(acl.GetOwner(typeof(SecurityIdentifier)))) throw new IOException("The setup staging folder is not owned by Administrators. Setup stopped; nothing was installed.");
            foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                if (rule.AccessControlType == AccessControlType.Allow && !trusted(rule.IdentityReference)) throw new IOException("The setup staging folder can be changed by non-administrators. Setup stopped; nothing was installed.");
        }
    }
    internal static class PathCompat
    { internal static string TrimEndingDirectorySeparatorCompat(string path) { string root = Path.GetPathRoot(path); return path.Length > root.Length ? path.TrimEnd('\\', '/') : path; } }
}
