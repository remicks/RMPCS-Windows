using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RMPCS.Bootstrap
{
    // Windows Installer retains ownership of transaction rollback and product registration.
    // Only presentation is replaced; no second MSI wizard is displayed.
    internal sealed partial class SetupForm
    {
        // Native INSTALLMESSAGE values from msi.h; low bits carry message-box flags.
        private enum InstallerMessageKind : uint
        {
            Fatal=0, Error=0x01000000, Warning=0x02000000, User=0x03000000,
            Info=0x04000000, FilesInUse=0x05000000, ResolveSource=0x06000000,
            OutOfDiskSpace=0x07000000, ActionStart=0x08000000, ActionData=0x09000000,
            Progress=0x0A000000, RestartFilesInUse=0x19000000
        }
        private bool msiActive;
        private volatile bool msiCancel;
        private string msiError;
        private long msiTotal, msiPosition, msiStep;
        private bool msiReverse;
        private static bool Elevated()
        { using(var identity=WindowsIdentity.GetCurrent()) return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator); }
        internal static bool IsElevated { get { return Elevated(); } }
        private async Task<int> InstallPackageAsync(string path, bool repair)
        {
            if(!Elevated())throw new UnauthorizedAccessException("Restart RMPCS Setup and approve the Windows administrator prompt.");
            foreach(var running in System.Diagnostics.Process.GetProcessesByName("RMPCS"))
                using(running) { if(!running.HasExited)throw new InvalidOperationException("RMPCS is still running. Choose Quit RMPCS in the app or tray, then Retry setup."); }
            installing=msiActive=true;msiCancel=false;msiError=null;msiTotal=msiPosition=msiStep=0;
            cancel.Enabled=true;cancel.Text="Cancel";
            status.Text="Installing RMPCS. Progress and any errors appear here.";
            operationHint.Text="Cancel requests a safe rollback. Keep setup open until Windows finishes. No restart will be requested automatically.";
            string properties=SetupChoices.MsiProperties(desktopChoice.Checked,menuChoice.Checked,repair);
            try
            {
                int result=await Task.Run(delegate {
                    NativeInstallerUi callback=InstallerMessage;
                    IntPtr owner=IntPtr.Zero;
                    uint previous=MsiSetInternalUI(2,ref owner); // INSTALLUILEVEL_NONE
                    IntPtr old=MsiSetExternalUIW(callback,0x7FFF | (1u<<25),IntPtr.Zero);
                    try{return unchecked((int)MsiInstallProductW(path,properties));}
                    finally{MsiRestoreExternalUI(old,0,IntPtr.Zero);MsiSetInternalUI(previous,ref owner);GC.KeepAlive(callback);}
                });
                if(!BootstrapPolicy.AcceptedExit(result) && !String.IsNullOrEmpty(msiError))
                    throw new InvalidOperationException("Windows Installer returned "+result+". "+msiError);
                return result;
            }
            finally{msiActive=installing=false;cancel.Enabled=true;}
        }
        private int InstallerMessage(IntPtr context,uint type,string message)
        {
            try { return HandleInstallerMessage(type,message,ShowInstallerDialog); }
            catch(Exception){return -1;} // Never unwind managed exceptions through native MSI.
        }
        private int HandleInstallerMessage(uint type,string message,Func<uint,string,DialogResult> dialog)
        {
            var kind=(InstallerMessageKind)(type&0xFF000000);
            // INFO includes successful "Action ended ... Return value 1" diagnostics.
            // These are log-only messages, never a dialog or an installation error.
            if(kind==InstallerMessageKind.Info)return 1;
            if(msiCancel && (kind==InstallerMessageKind.Progress || kind==InstallerMessageKind.ActionStart))
            {msiCancel=false;return 2;} // IDCANCEL once; subsequent rollback must finish.
            if(kind==InstallerMessageKind.Error || kind==InstallerMessageKind.Fatal || kind==InstallerMessageKind.OutOfDiskSpace)msiError=message;
            if(kind==InstallerMessageKind.FilesInUse || kind==InstallerMessageKind.RestartFilesInUse)
            {msiError="Files are in use. Close RMPCS and retry setup.";return 3;} // Abort; never close another application.
            if(kind==InstallerMessageKind.Progress || kind==InstallerMessageKind.ActionData)
            {
                if(kind==InstallerMessageKind.Progress)ReadInstallerProgress(message);
                else msiPosition+=msiReverse?-msiStep:msiStep;
                int percent=msiTotal>0?(int)Math.Max(0,Math.Min(100,msiPosition*100d/msiTotal)):-1;
                Invoke((Action)delegate {progress.Style=percent<0?ProgressBarStyle.Marquee:ProgressBarStyle.Blocks;if(percent>=0)progress.Value=percent;});
            }
            else if(kind==InstallerMessageKind.ActionStart)
                Invoke((Action)delegate {status.Text=message;});
            else if(kind==InstallerMessageKind.Error || kind==InstallerMessageKind.Warning || kind==InstallerMessageKind.User || kind==InstallerMessageKind.Fatal || kind==InstallerMessageKind.OutOfDiskSpace)
            {
                return (int)dialog(type,message);
            }
            return kind==InstallerMessageKind.ResolveSource?0:1; // ResolveSource must be left to the engine.
        }
        private DialogResult ShowInstallerDialog(uint type,string message)
        {
            int buttons=(int)(type&0xF),defaultButton=(int)(type&0x300);
            var kind=(InstallerMessageKind)(type&0xFF000000);
            var icon=(MessageBoxIcon)(type&0xF0);
            if(icon==MessageBoxIcon.None)icon=kind==InstallerMessageKind.Warning?MessageBoxIcon.Warning:kind==InstallerMessageKind.User?MessageBoxIcon.Question:MessageBoxIcon.Error;
            return (DialogResult)Invoke((Func<DialogResult>)delegate {
                return MessageBox.Show(this,message,"RMPCS Setup",buttons<=5?(MessageBoxButtons)buttons:MessageBoxButtons.OK,
                    icon,defaultButton<=0x200?(MessageBoxDefaultButton)defaultButton:MessageBoxDefaultButton.Button1);
            });
        }
        private void ReadInstallerProgress(string message)
        {
            // MSI progress fields are labelled "1: n 2: n ..." independently of UI language.
            var fields=System.Text.RegularExpressions.Regex.Matches(message??"",@"\d+:\s*(-?\d+)");
            long[] n=new long[4];for(int i=0;i<Math.Min(n.Length,fields.Count);i++)long.TryParse(fields[i].Groups[1].Value,out n[i]);
            if(fields.Count<2)return;
            if(n[0]==0){msiTotal=Math.Max(0,n[1]);msiReverse=n[2]!=0;msiPosition=msiReverse?msiTotal:0;msiStep=0;}
            else if(n[0]==1)msiStep=n[2]!=0?n[1]:0;
            else if(n[0]==2)msiPosition+=msiReverse?-n[1]:n[1];
            else if(n[0]==3)msiTotal+=Math.Max(0,n[1]);
        }
        [UnmanagedFunctionPointer(CallingConvention.Winapi,CharSet=CharSet.Unicode)]
        private delegate int NativeInstallerUi(IntPtr context,uint type,[MarshalAs(UnmanagedType.LPWStr)]string message);
        [DllImport("msi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern uint MsiInstallProductW(string package,string properties);
        [DllImport("msi.dll",ExactSpelling=true)]private static extern uint MsiSetInternalUI(uint level,ref IntPtr owner);
        [DllImport("msi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern IntPtr MsiSetExternalUIW(NativeInstallerUi handler,uint filter,IntPtr context);
        [DllImport("msi.dll",EntryPoint="MsiSetExternalUIW",ExactSpelling=true)]private static extern IntPtr MsiRestoreExternalUI(IntPtr handler,uint filter,IntPtr context);
    }
}
