using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace RMPCS.Bootstrap
{
    internal sealed partial class SetupForm
    {
        // Installing page: the current step, a progress bar and a live log of every step and Windows Installer action.
        private readonly Label operationHeading=new Label(),operationHint=new Label();
        private readonly TextBox log=new TextBox();
        private void BuildOperationPage()
        {
            operationHeading.SetBounds(0,0,ContentWidth,26);operationHeading.Font=SetupTheme.Strong(11.5f);operationHeading.ForeColor=Ink;operationHeading.UseMnemonic=false;
            status.SetBounds(0,28,ContentWidth,40);status.ForeColor=Muted;status.Font=SetupTheme.Ui(9.5f);status.UseMnemonic=false;
            progress.SetBounds(0,72,ContentWidth,10);progress.Minimum=0;progress.Maximum=100;progress.MarqueeAnimationSpeed=25;progress.AccessibleName="Setup progress";
            log.SetBounds(0,94,ContentWidth,224);log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.WordWrap=true;log.MaxLength=0;
            log.BackColor=SetupTheme.Raised;log.ForeColor=Ink;log.BorderStyle=BorderStyle.FixedSingle;log.Font=SetupTheme.Ui(9);log.TabStop=true;log.AccessibleName="Setup log";
            operationHint.SetBounds(0,326,ContentWidth,48);operationHint.ForeColor=Muted;operationHint.Font=SetupTheme.Ui(9);operationHint.UseMnemonic=false;
            operationPage.Controls.AddRange(new Control[]{operationHeading,status,progress,log,operationHint});
            operationHeading.TextChanged+=delegate {Log(operationHeading.Text);};
            status.TextChanged+=delegate {Log(status.Text);};
        }
        private string lastLogged;
        private void Log(string line)
        {
            if(String.IsNullOrEmpty(line)||line==lastLogged)return;
            lastLogged=line;
            // Keep the log bounded on very long Windows Installer runs.
            if(log.TextLength>60000)log.Text=log.Text.Substring(log.TextLength-40000);
            log.AppendText((log.TextLength>0?Environment.NewLine:"")+line.Replace("\n"," "));
        }
        private void Stage(string title,string message)
        {
            ShowPage(2);operationHeading.Text=title;status.Text=message;
            progress.Visible=true;progress.Style=ProgressBarStyle.Marquee;
            operationHint.Text="Setup stays open until this finishes. A moving bar shows activity, not an overall percentage.";
        }
        private void PreviewOperation()
        {
            proceed.Text="Working...";proceed.Enabled=cancel.Enabled=false;
            operationHeading.Text="Installing RMPCS";status.Text="Example progress only. Nothing is being installed.";
            foreach(string line in new[]{"Checking the embedded Windows Installer package...","Action: InstallFiles. Copying new files","Action: CreateShortcuts. Creating shortcuts"})Log(line);
            progress.Visible=true;progress.Style=ProgressBarStyle.Blocks;progress.Value=40;
            operationHint.Text="Cancel asks Windows Installer to roll back safely; setup waits for it to finish.";
        }
        private void OperationDidNotComplete()
        {
            ShowPage(2);heading.Text="Setup did not complete";caption.Text="Read the message below, then choose Retry or Close.";
            operationHeading.Text="Nothing more was changed";
            progress.Style=ProgressBarStyle.Blocks;progress.Value=0;progress.Visible=true;
            operationHint.Text="Windows Installer rolls back its own changes; setup never forces it to stop.";
        }
        private void PortableSessionFinished()
        {
            ShowPage(2);heading.Text="Session finished";caption.Text="The portable RMPCS has closed.";operationHeading.Text="RMPCS session finished";
            progress.Style=ProgressBarStyle.Blocks;progress.Value=100;
            operationHint.Text="Close this launcher, or open RMPCS again.";proceed.Text="Open again";
        }
        internal void EndProgressCheck(){busy=installing=false;}

        // --progress-ui-check <report>: walks every page with fixture data (no install), checks the layout and
        // behaviour, and saves a screenshot of each page next to the report as <report name>-<n>-<page>.png.
        internal async Task<int> VerifyProgressUiAsync(string report)
        {
            int count=0;Action<bool> check=delegate(bool ok){if(!ok)throw new InvalidOperationException("Progress UI check "+(count+1)+" failed.");count++;};
            string prefix=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),Path.GetFileNameWithoutExtension(report));
            var saved=new List<string>();
            Func<string,Task> snap=async delegate(string name){
                await Task.Delay(60);Refresh();
                string file=prefix+"-"+name+".png";
                using(var bitmap=new Bitmap(Width,Height))
                {
                    DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                    bitmap.Save(file,System.Drawing.Imaging.ImageFormat.Png);
                    var origin=PointToScreen(Point.Empty)-new Size(Location);
                    var client=new Rectangle(origin,ClientSize);
                    if(!new Rectangle(Point.Empty,bitmap.Size).Contains(client))throw new InvalidOperationException("The setup client falls outside its capture.");
                    using(var crop=bitmap.Clone(client,bitmap.PixelFormat))crop.Save(prefix+"-"+name+"-client.png",System.Drawing.Imaging.ImageFormat.Png);
                }
                saved.Add(file);
            };
            bool versionShown=versionNote!=null&&versionNote.Text==BrandVersionText&&BrandVersionText.Contains("Needs administrator rights.");
            check(Text.EndsWith(Program.VersionLabel)&&versionShown&&SetupTheme.BundledFont);
            // Welcome
            ShowPage(0);check(welcomePage.Visible&&proceed.Text==(Program.Installer?"Next":"Open RMPCS")&&!back.Visible&&cancel.Visible&&heading.Text.Contains(Program.VersionLabel));
            check(Fits(welcomePage)&&HeaderFits()&&ButtonsInOrder()&&Opacity==0&&!ShowInTaskbar&&ShowWithoutActivation);
            await snap("1-welcome");
            // Options
            if(Program.Installer)
            {
                ShowPage(1);check(optionsPage.Visible&&proceed.Text=="Install"&&back.Visible&&!sensorChoice.Checked&&sensorChoice.Enabled&&runAfter.Checked);
                check(optionsPage.Controls.Contains(sensorChoice)&&optionsPage.Controls.Contains(startupChoice)&&optionsPage.Controls.Contains(menuChoice)&&optionsPage.Controls.Contains(desktopChoice));
                check(Fits(optionsPage)&&ButtonsInOrder());
                // Every hint variant fits, not only the ones this PC shows (PawnIO installed or not, all-users startup or not).
                foreach(string startupHint in new[]{StartupHint,StartupAllUsersHint})foreach(string sensorHint in new[]{SensorHint,SensorReadyHint})
                    using(var probe=new Panel{Width=ContentWidth,Height=PageHeight,BackColor=Canvas})
                    {
                        int y=94;
                        y=Switch(probe,new SwitchBox(),"Start menu shortcut",null,y,true);y=Switch(probe,new SwitchBox(),"Desktop shortcut",null,y,true);
                        y=Switch(probe,new SwitchBox(),"Start RMPCS in the tray when I sign in to Windows",startupHint,y,true);
                        y=Switch(probe,new SwitchBox(),"Set up temperature sensors (optional)",sensorHint,y,false);
                        y=Switch(probe,new SwitchBox(),"Open RMPCS when setup finishes",null,y,true);
                        check(y<=PageHeight&&Fits(probe,true));
                    }
                bool before=desktopChoice.Checked;desktopChoice.Checked=!before;check(desktopChoice.Checked!=before);desktopChoice.Checked=before;
                await snap("2-options");
            }
            VerifyInstallerMessages(check);
            ReadInstallerProgress("1: 0 2: 200 3: 0 4: 0");ReadInstallerProgress("1: 2 2: 60");check(msiTotal==200&&msiPosition==60);
            ReadInstallerProgress("1: 3 2: 100");check(msiTotal==300);
            ReadInstallerProgress("1: 0 2: 200 3: 1 4: 0");ReadInstallerProgress("1: 2 2: 30");check(msiPosition==170&&msiReverse);
            check(SetupChoices.MsiProperties(false,true,true).Contains("REBOOT=ReallySuppress")&&SetupChoices.MsiProperties(false,true,true).Contains("REINSTALL=ALL")&&SetupChoices.MsiProperties(false,true,true).Contains("CREATE_DESKTOP=0 CREATE_STARTMENU=1 ALWAYS_ADMIN=1"));
            msiCancel=true;check(InstallerMessage(IntPtr.Zero,0x0A000000,"1: 2 2: 10")==2&&!msiCancel);
            check(InstallerMessage(IntPtr.Zero,0x0A000000,"1: 2 2: 10")==1&&msiPosition==160);
            // Installing
            ShowPage(1);Stage("Preparing setup","Checking fixture status...");
            check(operationPage.Visible&&!optionsPage.Visible&&!finishPage.Visible&&!back.Visible);
            check(progress.Visible&&progress.Height>=8&&progress.Style==ProgressBarStyle.Marquee);
            status.Text="Fixture phase changed";check(log.Text.EndsWith("Fixture phase changed")&&log.Text.Contains("Preparing setup"));
            check(InstallerMessage(IntPtr.Zero,0x08000000,"Action 12:00:00: InstallFiles. Copying new files")==1&&log.Text.EndsWith("Copying new files"));
            busy=installing=true;cancel.Enabled=false;ShowPage(2);
            check(proceed.Text=="Working..."&&Fits(operationPage));
            progress.Style=ProgressBarStyle.Blocks;progress.Value=45;
            log.Clear();lastLogged=null;
            operationHeading.Text="Installing package";
            status.Text="Copying RMPCS files...";
            Log("Verified the embedded Windows Installer package.");
            Log("Creating shortcuts after files are copied.");
            cancel.Enabled=true;proceed.Enabled=false;
            await snap("3-installing");
            proceed.Enabled=true;
            Close();check(!IsDisposed&&Visible&&operationPage.Visible);
            check(status.Text.Contains("will not be terminated"));
            busy=installing=false;cancel.Enabled=true;
            // Failure stays on the Installing page with Retry, e.g. RMPCS still open during an update.
            status.Text="RMPCS is still open. Choose Quit RMPCS in its tray menu. Then choose Retry.";OperationDidNotComplete();
            check(operationPage.Visible&&!finishPage.Visible&&progress.Value==0&&!completed&&proceed.Text=="Retry"&&cancel.Visible);
            await snap("3b-retry");
            // All set, with one optional part reported but the install still a success.
            problems.Clear();
            CompleteSetup(0);check(finishPage.Visible&&!operationPage.Visible&&completed&&proceed.Text=="Finish"&&!cancel.Visible&&!back.Visible);
            check(summary.Text.Contains("is installed in")&&summary.Text.Contains("Start when you sign in: no")&&runAfter.Enabled&&Fits(finishPage));
            await snap("4-done");
            problems.Clear();
            CompleteSetup(3010);check(finishPage.Visible&&!runAfter.Checked&&!runAfter.Enabled&&summary.Text.Contains("Restart Windows"));
            completed=false;bool failedCompletionBlocked=false;try{CompleteSetup(1603);}catch(InvalidOperationException){failedCompletionBlocked=true;}check(failedCompletionBlocked&&!completed);
            completed=false;status.Text="Fixture portable session finished";PortableSessionFinished();
            check(operationPage.Visible&&progress.Value==100&&proceed.Text=="Open again");
            cancellation.Cancel();bool blocked=false;
            try {await ExecuteAsync(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"never-launch-"+Guid.NewGuid().ToString("N")+".exe"),"",false);}
            catch(OperationCanceledException){blocked=true;}
            check(blocked&&!installing);
            foreach(string file in saved)check(File.Exists(file)&&new FileInfo(file).Length>2000);
            return count;
        }
        // Every visible control sits inside its page and wrapped text is not cut off.
        private static bool Fits(Panel page,bool unshown=false)
        {
            foreach(Control control in page.Controls)
            {
                if(!unshown&&!control.Visible)continue; // unshown: a probe panel that is never displayed
                if(control.Left<0||control.Top<0||control.Right>page.Width||control.Bottom>page.Height)return false;
                if(control is Label&&control.Text.Length>0)
                {
                    Size needed=TextRenderer.MeasureText(control.Text,control.Font,new Size(control.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
                    if(needed.Height>control.Height+2)return false;
                }
            }
            return true;
        }
        private bool HeaderFits()
        {
            foreach(Label label in new[]{heading,caption})
                if(TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height>label.Height+2)return false;
            return true;
        }
        private bool ButtonsInOrder()
        { return cancel.Left<back.Left&&back.Right<proceed.Left&&proceed.Right<=ClientSize.Width&&cancel.Top==proceed.Top&&back.Width==proceed.Width&&back.Height==proceed.Height&&back.TextAlign==ContentAlignment.MiddleCenter&&proceed.TextAlign==ContentAlignment.MiddleCenter; }
        private void VerifyInstallerMessages(Action<bool> check)
        {
            int dialogs=0;
            Func<uint,string,DialogResult> dialog=delegate(uint type,string message){dialogs++;return DialogResult.Retry;};
            msiError=null;
            check(HandleInstallerMessage(0x04000000,"=== Logging started: fixture ===",dialog)==1&&dialogs==0&&msiError==null);
            for(int i=0;i<2000;i++)
                if(InstallerMessage(IntPtr.Zero,0x04000000,"Action ended 21:26:11: CostInitialize. Return value 1.")!=1)
                    throw new InvalidOperationException("Informational message callback failed.");
            check(dialogs==0&&msiError==null);
            check(HandleInstallerMessage(0x02000000,"Fixture warning",dialog)==(int)DialogResult.Retry&&dialogs==1&&msiError==null);
            check(HandleInstallerMessage(0x01000000,"Fixture installation error",dialog)==(int)DialogResult.Retry&&dialogs==2&&msiError=="Fixture installation error");
            check(HandleInstallerMessage(0x04000000,"Action ended with Return value 3.",dialog)==1&&dialogs==2&&msiError=="Fixture installation error");
            check(HandleInstallerMessage(0x03000105,"Fixture retry/cancel request",dialog)==(int)DialogResult.Retry&&dialogs==3);
            check(HandleInstallerMessage(0x00000000,"Fixture fatal exit",dialog)==(int)DialogResult.Retry&&dialogs==4&&msiError=="Fixture fatal exit");
            check(HandleInstallerMessage(0x07000000,"Fixture disk space error",dialog)==(int)DialogResult.Retry&&dialogs==5&&msiError=="Fixture disk space error");
            check(HandleInstallerMessage(0x06000000,"Fixture source request",dialog)==0&&dialogs==5);
            msiError=null;
        }
    }
}
