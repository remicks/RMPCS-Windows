using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace RMPCS.Bootstrap
{
    // Pages: 0 Welcome, 1 Options (installer only), 2 Installing, 3 All set.
    // Same shape as the family's other setups: a brand panel on the left, a big heading and a one-line
    // intro on the right, Cancel bottom left and Back / Next bottom right.
    internal sealed partial class SetupForm
    {
        private readonly Panel welcomePage=new Panel(), optionsPage=new Panel(), operationPage=new Panel(), finishPage=new Panel();
        private readonly Label heading=new Label(), caption=new Label(), summary=new Label(), runtimeNote=new Label();
        private readonly SwitchBox desktopChoice=new SwitchBox(), menuChoice=new SwitchBox(), startupChoice=new SwitchBox(), runAfter=new SwitchBox(), sensorChoice=new SwitchBox();
        private string sensorSummary="Temperature sensors: not selected. You can add them later in RMPCS > Monitoring.";
        private readonly List<string> problems=new List<string>();
        private readonly Button back=new Button();
        private Label versionNote;
        private int page;
        private bool completed, startupWasOn;
        private readonly string existingVersion;
        private static readonly Color Ink=SetupTheme.Text, Muted=SetupTheme.Muted, Accent=SetupTheme.Accent, Surface=SetupTheme.Surface, Canvas=SetupTheme.Window;
        private const int ContentLeft=262, ContentWidth=528, PageTop=128, PageHeight=376;
        private static Label TextLabel(string text,int x,int y,int w,int h,float size,Color color)
        { return SetupTheme.MakeLabel(text,x,y,w,h,SetupTheme.Ui(size),color); }
        internal static string BrandVersionText
        { get { return "Version "+Program.VersionLabel+"\n"+(Program.Installer?"Installs for everyone on this PC.":"Portable: runs from this folder.")+"\nNeeds administrator rights."; } }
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
        private static int Switch(Panel page,SwitchBox box,string text,string detail,int y,bool selected)
        {
            box.SetBounds(0,y,ContentWidth,30); box.Text=text; box.Checked=selected; box.BackColor=page.BackColor; page.Controls.Add(box);
            if(detail==null)return y+38;
            // Hints take the height their text needs (one or two lines), so longer text never gets cut off.
            var hint=TextLabel(detail,54,y+29,ContentWidth-54,20,9,Muted);
            hint.Height=Math.Max(20,TextRenderer.MeasureText(detail,hint.Font,new Size(hint.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+2);
            page.Controls.Add(hint); return y+29+hint.Height+8;
        }
        public SetupForm()
        {
            Text=(Program.Installer?"RMPCS Setup ":"RMPCS Portable ")+Program.VersionLabel;
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(820,580); StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
            BackColor=Canvas; ForeColor=Ink; Font=SetupTheme.Ui(10);
            Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            HandleCreated+=delegate {SetupTheme.TitleBar(Handle);};
            existingVersion=InstalledVersion();

            // Left brand panel.
            Bitmap brandImage;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("BrandArtwork")) using(var image=Image.FromStream(stream)) brandImage=new Bitmap(image);
            var rail=new Panel {Left=0,Top=0,Width=230,Height=580,BackColor=Surface};
            rail.Controls.Add(SetupTheme.MakeLabel("RUSTY'S PC TOOLKIT",24,30,190,18,SetupTheme.Strong(9),SetupTheme.AccentText));
            rail.Controls.Add(SetupTheme.MakeLabel("RMPCS",21,46,190,52,SetupTheme.Strong(27),Ink));
            rail.Controls.Add(TextLabel("Bad Decisions.\nGreat PC maintenance.",24,100,190,36,8.5f,Muted));
            rail.Controls.Add(new PictureBox {Left=24,Top=152,Width=150,Height=150,SizeMode=PictureBoxSizeMode.Zoom,Image=brandImage,AccessibleName="RMPCS logo",BackColor=Color.Transparent});
            versionNote=TextLabel(BrandVersionText,24,322,196,64,8.5f,Muted); rail.Controls.Add(versionNote);
            rail.Controls.Add(TextLabel("A Degenerates Inc. project.",24,540,196,20,8,Muted));
            Controls.Add(rail);
            Controls.Add(new Panel {Left=230,Top=0,Width=1,Height=580,BackColor=SetupTheme.SubtleBorder});

            heading.SetBounds(ContentLeft-2,26,ContentWidth,46); heading.Font=SetupTheme.Strong(21); heading.ForeColor=Ink; heading.UseMnemonic=false;
            caption.SetBounds(ContentLeft,74,ContentWidth,44); caption.ForeColor=Muted; caption.Font=SetupTheme.Ui(10.5f); caption.UseMnemonic=false;
            foreach(var panel in new[] {welcomePage,optionsPage,operationPage,finishPage}) {panel.SetBounds(ContentLeft,PageTop,ContentWidth,PageHeight);panel.BackColor=Canvas;Controls.Add(panel);}
            BuildWelcomePage(); BuildOptionsPage(); BuildOperationPage();
            summary.SetBounds(0,0,ContentWidth,PageHeight); summary.ForeColor=Ink; summary.Font=SetupTheme.Ui(10.5f); summary.UseMnemonic=false; finishPage.Controls.Add(summary);

            cancel.SetBounds(ContentLeft,524,100,36);cancel.Text="Cancel";cancel.Click+=delegate {if(msiActive){msiCancel=true;cancel.Enabled=false;status.Text="Cancellation requested. Waiting for Windows Installer to roll back safely.";}else if(busy && !installing){cancellation.Cancel();status.Text="Cancellation requested. Waiting for the current preparation step to finish.";}else if(!busy)Close();};
            back.SetBounds(574,524,100,36);back.Text="Back";back.Click+=delegate {ShowPage(0);};
            proceed.SetBounds(680,524,110,36);proceed.Text="Next";proceed.Click+=async delegate {
                if(completed){if(runAfter.Checked&&runAfter.Enabled){try{Process.Start(new ProcessStartInfo(InstalledExe()){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(InstalledExe())});}catch(Exception ex){MessageBox.Show(this,"RMPCS is installed, but could not open.\n\n"+ex.Message,"Open RMPCS");return;}}Close();}
                else if(Program.Installer && page==0)ShowPage(1);
                else await ContinueAsync();
            };
            SetupTheme.StyleButton(back,false);SetupTheme.StyleButton(cancel,false);SetupTheme.StyleButton(offline,false);SetupTheme.StyleButton(proceed,true);
            Controls.AddRange(new Control[]{heading,caption,back,cancel,proceed});
            AcceptButton=proceed;CancelButton=cancel;
            ShowPage(0);
            FormClosed+=delegate {brandImage.Dispose();cancellation.Dispose();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;if(!installing)cancellation.Cancel();status.Text=installing?"Finish or cancel the Windows/Microsoft installer first. It will not be terminated by this launcher.":"Cancellation requested. Waiting for the current preparation step to finish.";}};
        }
        private void BuildWelcomePage()
        {
            int y=0;
            foreach(string line in new[]{"Clear out junk files, leftovers and duplicate files safely.","Check drives, batteries and system health in one place.","Manage startup apps, app updates and installed programs.","Watch temperatures and get Windows ready for gaming."})
            {welcomePage.Controls.Add(TextLabel("•  "+line,0,y,ContentWidth,26,10.5f,Ink));y+=30;}
            y+=10;
            if(Program.Installer&&existingVersion!=null)
            {
                string action=Program.SameProductInstalled()?"repair":"update";
                welcomePage.Controls.Add(TextLabel("RMPCS "+existingVersion+" is already installed in "+Path.GetDirectoryName(InstalledExe())+". Setup will "+action+" it and keep your settings.",0,y,ContentWidth,44,9.5f,Muted));
                y+=52;
            }
            // Microsoft .NET 10 Desktop Runtime: shown only when it is missing or comes from a bundled package.
            runtimeNote.SetBounds(0,y,ContentWidth,64);runtimeNote.ForeColor=Muted;runtimeNote.Font=SetupTheme.Ui(9.5f);runtimeNote.UseMnemonic=false;
            bool present=Program.RuntimePresent();
            runtimeNote.Text=present?"":"RMPCS needs the Microsoft .NET 10 Desktop Runtime. Setup checks Microsoft's package and signature, then installs it for you.";
            offlinePath=BootstrapPolicy.BundledRuntime(AppDomain.CurrentDomain.BaseDirectory);
            if(Program.OfflinePortable)offlinePath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Redist",BootstrapPolicy.RuntimeFileName);
            if(offlinePath!=null&&!present)runtimeNote.Text+=" The bundled runtime in Redist is used; a missing or damaged file stops setup instead of downloading.";
            if(Program.OfflineInstaller){offline.Enabled=false;if(!present)runtimeNote.Text+=" This offline setup carries everything it needs and downloads nothing.";}
            runtimeNote.Visible=!present;welcomePage.Controls.Add(runtimeNote);
            prerequisite.SetBounds(0,y+70,ContentWidth,30);prerequisite.Text="Install the Microsoft .NET 10 Desktop Runtime";prerequisite.Checked=true;prerequisite.Visible=!present;prerequisite.BackColor=Canvas;
            welcomePage.Controls.Add(prerequisite);
            offline.SetBounds(0,y+112,250,34);offline.Text="Use an offline runtime installer...";offline.Visible=!present;
            offline.Click+=delegate {using(var dialog=new OpenFileDialog {Filter="Microsoft runtime installer (*.exe)|*.exe"}) if(dialog.ShowDialog(this)==DialogResult.OK){offlinePath=dialog.FileName; prerequisite.Checked=true;runtimeNote.Text="Offline installer selected. Setup checks its checksum and Microsoft signature before it runs.";}};
            welcomePage.Controls.Add(offline);
            var help=new LinkLabel {Left=262,Top=y+120,Width=266,Height=22,Text="Microsoft's .NET 10 download page",LinkColor=SetupTheme.AccentText,ActiveLinkColor=SetupTheme.AccentText,Visible=!present,Font=SetupTheme.Ui(9.5f)};
            help.LinkClicked+=delegate {Process.Start(new ProcessStartInfo("https://dotnet.microsoft.com/en-us/download/dotnet/10.0"){UseShellExecute=true});};welcomePage.Controls.Add(help);
        }
        private const string StartupHint="Windows asks for administrator approval when it starts.", StartupAllUsersHint="Already set to start for everyone on this PC. Change it in RMPCS Settings.",
            SensorHint="Opens its own review after RMPCS installs. Sensor reads stay off until you turn them on.", SensorReadyHint="The PawnIO driver is installed. Setup checks the sensor libraries after RMPCS installs.";
        private void BuildOptionsPage()
        {
            optionsPage.Controls.Add(TextLabel("Install folder",0,0,ContentWidth,22,10.5f,Ink));
            var folder=new TextBox {Left=0,Top=26,Width=ContentWidth,ReadOnly=true,Text=Path.GetDirectoryName(InstalledExe()),BackColor=SetupTheme.Raised,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Font=SetupTheme.Ui(10),TabStop=false,AccessibleName="Install folder"};
            optionsPage.Controls.Add(folder);
            optionsPage.Controls.Add(TextLabel("RMPCS always installs here so Windows protects its files. Your settings are kept when you update.",0,56,ContentWidth,20,9,Muted));
            int y=94;
            y=Switch(optionsPage,menuChoice,"Start menu shortcut",null,y,ReadChoice("StartMenu"));
            y=Switch(optionsPage,desktopChoice,"Desktop shortcut",null,y,ReadChoice("Desktop"));
            startupWasOn=StartupEntry(false)!=null; bool allUsers=StartupEntry(true)!=null;
            y=Switch(optionsPage,startupChoice,"Start RMPCS in the tray when I sign in to Windows",allUsers?StartupAllUsersHint:StartupHint,y,startupWasOn||allUsers);
            startupChoice.Enabled=!allUsers;
            if(PawnIoReady())y=Switch(optionsPage,sensorChoice,"Check the temperature sensor components",SensorReadyHint,y,false);
            else y=Switch(optionsPage,sensorChoice,"Set up temperature sensors (optional)",SensorHint,y,false);
            Switch(optionsPage,runAfter,"Open RMPCS when setup finishes",null,y,true);
        }
        private static string InstalledExe() {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Degenerates Inc","RMPCS","RMPCS.exe");}
        private static string InstalledVersion()
        {
            try{if(!File.Exists(InstalledExe()))return null;var info=FileVersionInfo.GetVersionInfo(InstalledExe());return new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart).ToString(3);}
            catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}
        }
        private string InstallingHeading { get { return Program.UpdateMode||Program.Installer&&existingVersion!=null?"Updating RMPCS":Program.Installer?"Installing RMPCS":"Getting RMPCS ready"; } }
        private void ShowPage(int next)
        {
            page=next;welcomePage.Visible=next==0;optionsPage.Visible=next==1;operationPage.Visible=next==2;finishPage.Visible=next==3;
            heading.Text=next==0?(Program.Installer?"Install RMPCS "+Program.VersionLabel:"RMPCS "+Program.VersionLabel):next==1?"Where and how":next==2?InstallingHeading:"All set";
            caption.Text=next==0?"Rusty's PC Toolkit: careful, reviewable Windows maintenance that stays on this PC.":next==1?"Choose shortcuts, startup and the optional temperature sensors.":next==2?"Keep setup open while Windows finishes. This usually takes a minute.":"Here's what setup did.";
            back.Visible=Program.Installer && next==1 && !busy;
            proceed.Text=next==3?"Finish":next==2?(busy?"Working...":"Retry"):next==1?"Install":Program.Installer?"Get started":"Open RMPCS";
            cancel.Visible=next!=3;
        }
        internal void PreviewPage(int index)
        {
            if(index==3){problems.Clear();CompleteSummary(0);}
            ShowPage(index);if(index==2)PreviewOperation();
        }
        private void CompleteSetup(int code)
        {
            if(!BootstrapPolicy.AcceptedExit(code))throw new InvalidOperationException("Installation did not return a success status.");
            completed=true;
            runAfter.Enabled=code==0;
            if(code==3010)runAfter.Checked=false;
            CompleteSummary(code);
            ShowPage(3);
            if(Program.UpdateMode&&code==0)
            {
                try{Process.Start(new ProcessStartInfo(InstalledExe()){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(InstalledExe())});BeginInvoke((Action)Close);} // queued: setup is still marked busy until this step returns
                catch(Exception ex){summary.Text+="\n\nRMPCS is updated but could not reopen: "+ex.Message+" Open it from the Start menu.";}
            }
        }
        private void CompleteSummary(int code)
        {
            string text="RMPCS "+Program.VersionLabel+" is installed in "+Path.GetDirectoryName(InstalledExe())+".\n\n"
                +"Start menu shortcut: "+(menuChoice.Checked?"yes":"no")+"\nDesktop shortcut: "+(desktopChoice.Checked?"yes":"no")
                +"\nStart when you sign in: "+(startupChoice.Checked?"yes, in the tray":"no")+"\n"+sensorSummary;
            if(problems.Count>0)text+="\n\nSome optional parts could not be set up. RMPCS itself is installed and works:\n• "+String.Join("\n• ",problems.ToArray());
            if(code==3010)text+="\n\nRestart Windows before opening RMPCS. It won't open automatically this time.";
            else text+="\n\nRMPCS asks for administrator approval each time it opens. Uninstall it any time from Windows Settings > Apps > Installed apps.";
            summary.Text=text;
        }
        // Optional: the current user's sign-in entry, written exactly as RMPCS Settings writes it. Only changed when the switch was changed.
        private const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run", RunValue="RustysPCToolkit";
        private static string StartupEntry(bool allUsers)
        {
            try{using(var root=RegistryKey.OpenBaseKey(allUsers?RegistryHive.LocalMachine:RegistryHive.CurrentUser,RegistryView.Registry64))using(var key=root.OpenSubKey(RunKey))return key==null?null:key.GetValue(RunValue) as string;}
            catch{return null;}
        }
        private void ApplyStartupChoice()
        {
            if(!startupChoice.Enabled||startupChoice.Checked==startupWasOn)return;
            using(var root=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Registry64))
            {
                if(startupChoice.Checked)
                {
                    string launcher=Path.Combine(Path.GetDirectoryName(InstalledExe()),"RMPCS.Startup.exe");
                    if(!File.Exists(launcher))throw new FileNotFoundException("The startup launcher is missing from the installed copy.");
                    using(var key=root.CreateSubKey(RunKey))key.SetValue(RunValue,"\""+launcher+"\" --windows-startup --start-in-tray",RegistryValueKind.String);
                }
                else using(var key=root.OpenSubKey(RunKey,true))if(key!=null)key.DeleteValue(RunValue,false);
            }
            startupWasOn=startupChoice.Checked;
        }
        // RMPCS hands an update here and closes. Wait for it to exit, then install with the saved shortcut choices
        // (ReadChoice) without the welcome and options pages. Failures stay on screen with Retry, as in normal setup.
        internal async Task UpdateAsync()
        {
            ShowPage(2); caption.Text="Installing RMPCS "+Program.VersionLabel+" with your current choices. RMPCS reopens when it finishes.";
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
            if(here)return "RMPCS is still open. Choose Quit RMPCS in its tray menu.";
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
