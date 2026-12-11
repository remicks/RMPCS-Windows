using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace RMPCS.Bootstrap
{
    internal sealed partial class SetupForm
    {
        private readonly Panel requirementsPage=new Panel(), optionsPage=new Panel(), operationPage=new Panel(), finishPage=new Panel();
        private readonly Label heading=new Label(), caption=new Label(), summary=new Label();
        private readonly CheckBox desktopChoice=new CheckBox(), menuChoice=new CheckBox(), adminChoice=new CheckBox(), runAfter=new CheckBox(), sensorChoice=new CheckBox();
        private string sensorSummary="Optional sensors: not selected; available later in Settings.";
        private readonly Button back=new Button();
        private readonly Label[] steps=new Label[4];
        private int page;
        private bool completed;
        private static readonly Color Ink=SystemInformation.HighContrast?SystemColors.WindowText:Color.FromArgb(242,240,248), Muted=SystemInformation.HighContrast?SystemColors.WindowText:Color.FromArgb(178,173,193), Accent=SystemInformation.HighContrast?SystemColors.Highlight:Color.FromArgb(190,43,78), Surface=SystemInformation.HighContrast?SystemColors.Window:Color.FromArgb(25,22,35), Canvas=SystemInformation.HighContrast?SystemColors.Window:Color.FromArgb(16,15,24);
        private static Label TextLabel(string text,int x,int y,int w,int h,float size,Color color)
        { return new Label { Text=text,Left=x,Top=y,Width=w,Height=h,ForeColor=color,Font=new Font("Segoe UI",size),BackColor=Color.Transparent }; }
        private static void StyleButton(Button button,bool primary)
        {
            button.FlatStyle=FlatStyle.Flat; button.FlatAppearance.BorderSize=primary?0:1;
            button.FlatAppearance.BorderColor=Color.FromArgb(211,218,227);
            button.BackColor=primary?Accent:Surface; button.ForeColor=primary?(SystemInformation.HighContrast?SystemColors.HighlightText:Color.White):Ink;
            button.Font=new Font("Segoe UI",10); button.Cursor=Cursors.Hand; button.UseVisualStyleBackColor=false;
        }
        private static bool ReadChoice(string name)
        {
            try { using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64)) using(var key=machine.OpenSubKey(@"SOFTWARE\DegeneratesInc\RMPCS\InstallOptions")) { object value=key==null?null:key.GetValue(name); return value==null || (value as string)=="1"; } }
            catch { return true; }
        }
        // Matches RMPCS's SensorComponents.DriverReady: PawnIO's uninstall entry reports version 2.2.0 or newer.
        internal static bool PawnIoReady()
        {
            try
            {
                using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64))
                using(var key=machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
                {
                    Version version;
                    return key!=null&&Version.TryParse(key.GetValue("DisplayVersion") as string,out version)&&version>=new Version(2,2,0);
                }
            }
            catch { return false; }
        }
        private static void Choice(Panel page,CheckBox box,string text,string detail,int y,bool selected)
        {
            box.SetBounds(22,y,528,28); box.Text=text; box.Checked=selected; box.ForeColor=Ink; box.Font=new Font("Segoe UI",11); box.Cursor=Cursors.Hand;
            page.Controls.Add(box); page.Controls.Add(TextLabel(detail,45,y+30,494,36,9,Muted));
        }
        public SetupForm()
        {
            Text=(Program.Installer?"RMPCS Setup ":"RMPCS Portable ")+Program.VersionLabel;
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(900,610); StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
            BackColor=Canvas; ForeColor=Ink; Font=new Font("Segoe UI",10);
            Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            Bitmap brandImage;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("BrandArtwork")) using(var image=Image.FromStream(stream)) brandImage=new Bitmap(image);
            var rail=new Panel {Left=0,Top=0,Width=232,Height=610,BackColor=Surface};
            var artwork=new PictureBox {Left=26,Top=30,Width=58,Height=58,SizeMode=PictureBoxSizeMode.Zoom,Image=brandImage,AccessibleName="RMPCS icon"};
            rail.Controls.Add(artwork);
            rail.Controls.Add(TextLabel("RMPCS",94,35,130,32,20,Ink));
            rail.Controls.Add(TextLabel("Rusty\u0027s PC Toolkit",96,70,128,24,9,Muted));
            rail.Controls.Add(TextLabel("Windows\nmaintenance",26,125,186,80,16,Ink));
            string[] labels={"01   Requirements","02   Your preferences","03   Installation","04   Finished"};
            for(int i=0;i<4;i++) {steps[i]=TextLabel(labels[i],26,250+i*52,190,30,11,Muted);rail.Controls.Add(steps[i]);}
            rail.Controls.Add(TextLabel("DEGENERATES INC.\nVersion "+Program.VersionLabel,26,539,190,44,9,Muted));
            Controls.Add(rail);
            heading.SetBounds(270,34,590,44); heading.Font=new Font("Segoe UI",25,FontStyle.Bold);
            caption.SetBounds(272,92,588,50); caption.ForeColor=Muted;
            foreach(var panel in new[] {requirementsPage,optionsPage,operationPage,finishPage}) {panel.SetBounds(270,158,590,331);panel.BackColor=Surface;Controls.Add(panel);}
            requirementsPage.Controls.Add(TextLabel("Everything you need, in one place",22,22,546,32,15,Ink));
            status.SetBounds(22,67,546,84); status.ForeColor=Muted;
            status.Text=Program.RuntimePresent()?"Microsoft .NET 10 Desktop Runtime is ready.\nContinue to choose how RMPCS is installed.":"Microsoft .NET 10 Desktop Runtime is required.\nSetup can install the verified Microsoft runtime for you.";
            requirementsPage.Controls.Add(status);
            offlinePath=BootstrapPolicy.BundledRuntime(AppDomain.CurrentDomain.BaseDirectory);
            if(Program.OfflinePortable)offlinePath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Redist",BootstrapPolicy.RuntimeFileName);
            if(offlinePath!=null)status.Text+="\nBundled Redist runtime selected. Missing or damaged files stop setup; no download fallback.";
            if(Program.OfflineInstaller){offline.Enabled=false;status.Text+="\nOffline setup: prerequisite installers are embedded; no package downloads.";}
            prerequisite.SetBounds(22,160,546,48); prerequisite.Text="Install the missing Microsoft Desktop Runtime"; prerequisite.Checked=true; prerequisite.Visible=!Program.RuntimePresent();
            requirementsPage.Controls.Add(prerequisite);
            offline.SetBounds(22,215,265,36); offline.Text="Use offline runtime installer"; offline.Visible=!Program.RuntimePresent();
            offline.Click+=delegate {using(var dialog=new OpenFileDialog {Filter="Microsoft runtime installer (*.exe)|*.exe"}) if(dialog.ShowDialog(this)==DialogResult.OK){offlinePath=dialog.FileName; prerequisite.Checked=true;status.Text="Offline installer selected. Its checksum and Microsoft signature will be verified before it runs.";}};
            requirementsPage.Controls.Add(offline);
            var help=new LinkLabel {Left=22,Top=275,Width=546,Height=30,Text="Official Microsoft runtime downloads",LinkColor=Accent};
            help.LinkClicked+=delegate {Process.Start(new ProcessStartInfo("https://dotnet.microsoft.com/en-us/download/dotnet/10.0"){UseShellExecute=true});};requirementsPage.Controls.Add(help);
            Choice(optionsPage,desktopChoice,"Create a desktop shortcut","Keep RMPCS within easy reach on your desktop.",8,ReadChoice("Desktop"));
            Choice(optionsPage,menuChoice,"Add RMPCS to the Start Menu","Find the toolkit through Start and Windows Search.",76,ReadChoice("StartMenu"));
            Choice(optionsPage,adminChoice,"Administrator access is required","Windows asks for approval before RMPCS opens. Cancelling stops launch.",144,true);
            adminChoice.Enabled=false;
            // Native disabled checkbox text is nearly black on a dark surface. Keep the mandatory
            // indicator disabled while painting its readable label with the normal theme color.
            adminChoice.AccessibleName=adminChoice.Text;adminChoice.Text="";
            optionsPage.Controls.Add(TextLabel("Administrator access is required",45,147,494,26,11,Ink));
            if(PawnIoReady())
            {
                // Same rule as the app (PawnIO 2.2.0+ registered with Windows): nothing to install, so the option is shown greyed out.
                Choice(optionsPage,sensorChoice,"Temperature sensor driver already installed","PawnIO 2.2.0+ is installed. Verify/install the separate sensor libraries after RMPCS installs; monitoring stays off.",212,false);
                sensorChoice.Enabled=true;
                sensorChoice.Text="Verify / install temperature sensor components";
            }
            else Choice(optionsPage,sensorChoice,"Review / install optional temperature sensor package","After RMPCS installs: separate admin review, verified downloads and visible vendor setup. Low-level reads stay off.",212,false);
            optionsPage.Controls.Add(TextLabel("Installs to Program Files. Startup and schedules remain off by default.",22,294,546,26,9,Muted));
            finishPage.Controls.Add(TextLabel("\u2713",22,20,62,58,34,Color.FromArgb(24,132,89)));
            finishPage.Controls.Add(TextLabel("Your toolkit is ready",95,34,455,38,18,Ink));
            summary.SetBounds(22,100,546,114); summary.ForeColor=Muted;finishPage.Controls.Add(summary);
            Choice(finishPage,runAfter,"Run RMPCS after installation","Opens the app only. No maintenance starts automatically.",221,true);
            BuildOperationPage();
            back.SetBounds(270,538,100,40);back.Text="Back";back.Click+=delegate {ShowPage(0);};
            cancel.SetBounds(638,538,100,40);cancel.Text="Cancel";cancel.Click+=delegate {if(msiActive){msiCancel=true;cancel.Enabled=false;status.Text="Cancellation requested. Waiting for Windows Installer to roll back safely.";}else if(busy && !installing){cancellation.Cancel();status.Text="Cancellation requested. Waiting for the current preparation step to finish.";}else if(!busy)Close();};
            proceed.SetBounds(750,538,110,40);proceed.Text="Continue";proceed.Click+=async delegate {
                if(completed){if(runAfter.Checked&&runAfter.Enabled){try{Process.Start(new ProcessStartInfo(InstalledExe()){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(InstalledExe())});}catch(Exception ex){MessageBox.Show(this,"RMPCS is installed, but could not open.\n\n"+ex.Message,"Launch RMPCS");return;}}Close();}
                else if(Program.Installer && page==0)ShowPage(1);
                else await ContinueAsync();
            };
            StyleButton(back,false);StyleButton(cancel,false);StyleButton(offline,false);StyleButton(proceed,true);
            Controls.AddRange(new Control[]{heading,caption,back,cancel,proceed});
            AcceptButton=proceed;CancelButton=cancel;
            ShowPage(0);
            FormClosed+=delegate {brandImage.Dispose();cancellation.Dispose();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;if(!installing)cancellation.Cancel();status.Text=installing?"Finish or cancel the Windows/Microsoft installer first. It will not be terminated by this launcher.":"Cancellation requested. Waiting for the current preparation step to finish.";}};
        }
        private static string InstalledExe() {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Degenerates Inc","RMPCS","RMPCS.exe");}
        private void ShowPage(int next)
        {
            page=next;requirementsPage.Visible=next==0;optionsPage.Visible=next==1;operationPage.Visible=next==2;finishPage.Visible=next==3;
            heading.Text=next==0?"Welcome to RMPCS":next==1?"Make it yours":next==2?"Working on it":"You're all set";
            caption.Text=next==0?"A clean start for your Windows maintenance toolkit.":next==1?"Choose shortcuts, permissions and optional temperature components.":next==2?"Keep setup open while Windows completes this operation.":"Installation is complete. Choose what happens next.";
            back.Visible=Program.Installer && next==1 && !busy;
            proceed.Text=next==3?"Finish":next==2?(busy?"Working...":"Retry"):next==1?"Install":Program.Installer?"Continue":"Open RMPCS";
            for(int i=0;i<steps.Length;i++){steps[i].ForeColor=i==next?Accent:Muted;steps[i].Font=new Font("Segoe UI",11,i==next?FontStyle.Bold:FontStyle.Regular);}
        }
        internal void PreviewPage(int index)
        {if(index==3){cancel.Text="Close";summary.Text="RMPCS installed successfully.\nYour shortcut and administrator preferences have been saved.";}ShowPage(index);if(index==2)PreviewOperation();}
        private void CompleteSetup(int code)
        {
            if(!BootstrapPolicy.AcceptedExit(code))throw new InvalidOperationException("Installation did not return a success status.");
            completed=true;
            runAfter.Enabled=code==0;
            if(code==3010)runAfter.Checked=false;
            summary.Text="Desktop shortcut: "+(desktopChoice.Checked?"Yes":"No")+"\nStart Menu entry: "+(menuChoice.Checked?"Yes":"No")+"\nAdministrator prompt: "+"Required at every launch"+"\n"+sensorSummary+(code==3010?"\nRestart Windows before opening RMPCS. Automatic launch is disabled.":"");
            ShowPage(3);cancel.Text="Close";
            if(Program.UpdateMode&&code==0)
            {
                try{Process.Start(new ProcessStartInfo(InstalledExe()){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(InstalledExe())});BeginInvoke((Action)Close);} // queued: setup is still marked busy until this step returns
                catch(Exception ex){summary.Text+="\nRMPCS is updated but could not reopen: "+ex.Message+" Open it from the Start Menu.";}
            }
        }
        // RMPCS hands an update here and closes. Wait for it to exit, then install with the saved shortcut choices
        // (ReadChoice) without the welcome and options pages. Failures stay on screen with Retry, as in normal setup.
        internal async Task UpdateAsync()
        {
            ShowPage(2); heading.Text="Updating RMPCS"; caption.Text="Installing RMPCS "+Program.VersionLabel+" with your current choices. RMPCS reopens when it finishes.";
            for(int i=0;i<60&&RunningRmpcsMessage()!=null;i++){status.Text="Waiting for RMPCS to close...";await Task.Delay(1000);}
            string blocking=RunningRmpcsMessage();
            // Stay on the progress page so the reason is visible; Retry installs once RMPCS has closed.
            if(blocking!=null){status.Text=blocking+" Then choose Retry.";OperationDidNotComplete();return;}
            await ContinueAsync();
        }
        // Only the installed RMPCS blocks setup; portable copies elsewhere are left alone. Returns null when nothing blocks.
        internal static string RunningRmpcsMessage()
        {
            int session=Process.GetCurrentProcess().SessionId;bool here=false,elsewhere=false;
            foreach(var running in Process.GetProcessesByName("RMPCS"))
                using(running)
                {
                    string path=ImagePath(running.Id);
                    if(path!=null&&!string.Equals(path,InstalledExe(),StringComparison.OrdinalIgnoreCase))continue; // unknown path counts as installed
                    if(running.SessionId==session)here=true;else elsewhere=true;
                }
            if(here)return "RMPCS is still running. Choose Quit RMPCS in its tray menu.";
            if(elsewhere)return "RMPCS is open in another signed-in Windows account. Close it there, or sign that account out.";
            return null;
        }
        private static string ImagePath(int id)
        {
            IntPtr process=OpenProcess(0x1000,false,id);if(process==IntPtr.Zero)return null;
            try{var name=new System.Text.StringBuilder(32768);int size=name.Capacity;return QueryFullProcessImageNameW(process,0,name,ref size)?name.ToString(0,size):null;}
            finally{CloseHandle(process);}
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr OpenProcess(int access,bool inherit,int id);
        [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true,ExactSpelling=true)] [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] private static extern bool QueryFullProcessImageNameW(IntPtr process,int flags,System.Text.StringBuilder name,ref int size);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
    }
}
