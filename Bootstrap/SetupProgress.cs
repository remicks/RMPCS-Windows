using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace RMPCS.Bootstrap
{
    internal sealed partial class SetupForm
    {
        private readonly Label operationHeading=new Label(),operationDetail=new Label(),operationHint=new Label();
        private void BuildOperationPage()
        {
            operationHeading.SetBounds(22,22,546,36);operationHeading.Font=new Font("Segoe UI",15,FontStyle.Bold);operationHeading.ForeColor=Ink;
            operationDetail.SetBounds(22,72,546,66);operationDetail.ForeColor=Muted;
            progress.SetBounds(22,155,546,22);progress.Minimum=0;progress.Maximum=100;progress.MarqueeAnimationSpeed=25;progress.AccessibleName="Setup progress";
            operationHint.SetBounds(22,202,546,94);operationHint.ForeColor=Muted;
            operationPage.Controls.AddRange(new Control[]{operationHeading,operationDetail,progress,operationHint});
            status.TextChanged+=delegate {operationDetail.Text=status.Text;};
        }
        private void Stage(string title,string message)
        {
            ShowPage(2);operationHeading.Text=title;status.Text=message;
            progress.Visible=true;progress.Style=ProgressBarStyle.Marquee;
            operationHint.Text="Setup stays open until the operation finishes. A moving bar indicates activity, not an overall percentage.";
        }
        private void PreviewOperation()
        {
            proceed.Text="Working...";proceed.Enabled=cancel.Enabled=false;
            operationHeading.Text="Installing or upgrading RMPCS";operationDetail.Text="Example progress display only. No installation is running.";
            progress.Visible=true;progress.Style=ProgressBarStyle.Blocks;progress.Value=40;
            operationHint.Text="Installation progress appears here. Cancel requests a safe rollback; setup waits for Windows to finish.";
        }
        private void OperationDidNotComplete()
        {
            ShowPage(2);heading.Text="Setup did not complete";caption.Text="Review the message below before retrying or closing setup.";
            operationHeading.Text="Changes were not confirmed";operationDetail.Text=status.Text;
            progress.Style=ProgressBarStyle.Blocks;progress.Value=0;progress.Visible=true;
            operationHint.Text="Any earlier completed prerequisite installation is kept. Windows Installer handles cancellation and rollback; it is never forcibly terminated by this launcher.";
        }
        private void PortableSessionFinished()
        {
            ShowPage(2);heading.Text="Session finished";caption.Text="The portable application has closed.";operationHeading.Text="RMPCS session finished";
            operationDetail.Text=status.Text;progress.Style=ProgressBarStyle.Blocks;progress.Value=100;
            operationHint.Text="You can close this launcher or open RMPCS again.";proceed.Text="Open again";
        }
        internal void EndProgressCheck(){busy=installing=false;}
        internal async Task<int> VerifyProgressUiAsync()
        {
            int count=0;Action<bool> check=delegate(bool ok){if(!ok)throw new InvalidOperationException("Progress UI check "+(count+1)+" failed.");count++;};
            bool versionFooter=false;foreach(Control parent in Controls)foreach(Control child in parent.Controls)if(child is Label&&child.Text=="DEGENERATES INC.\nVersion "+Program.VersionLabel)versionFooter=true;
            check(!sensorChoice.Checked&&optionsPage.Controls.Contains(sensorChoice)&&sensorChoice.Enabled);
            check(sensorChoice.Bottom<optionsPage.Height&&sensorChoice.Top>adminChoice.Bottom);
            check(Text.EndsWith(Program.VersionLabel)&&versionFooter);
            VerifyInstallerMessages(check);
            ReadInstallerProgress("1: 0 2: 200 3: 0 4: 0");ReadInstallerProgress("1: 2 2: 60");check(msiTotal==200&&msiPosition==60);
            ReadInstallerProgress("1: 3 2: 100");check(msiTotal==300);
            ReadInstallerProgress("1: 0 2: 200 3: 1 4: 0");ReadInstallerProgress("1: 2 2: 30");check(msiPosition==170&&msiReverse);
            check(SetupChoices.MsiProperties(false,true,true).Contains("REBOOT=ReallySuppress")&&SetupChoices.MsiProperties(false,true,true).Contains("REINSTALL=ALL")&&SetupChoices.MsiProperties(false,true,true).Contains("CREATE_DESKTOP=0 CREATE_STARTMENU=1 ALWAYS_ADMIN=1"));
            msiCancel=true;check(InstallerMessage(IntPtr.Zero,0x0A000000,"1: 2 2: 10")==2&&!msiCancel);
            check(InstallerMessage(IntPtr.Zero,0x0A000000,"1: 2 2: 10")==1&&msiPosition==160);
            ShowPage(1);Stage("Preparing setup","Checking fixture status...");
            check(operationPage.Visible&&!optionsPage.Visible&&!finishPage.Visible);
            check(progress.Visible&&progress.Height>=20&&progress.Style==ProgressBarStyle.Marquee);
            status.Text="Fixture phase changed";check(operationDetail.Text==status.Text);
            busy=installing=true;cancel.Enabled=false;
            Close();check(!IsDisposed&&Visible&&operationPage.Visible);
            check(operationDetail.Text.Contains("will not be terminated"));
            busy=installing=false;cancel.Enabled=true;
            status.Text="Fixture error";OperationDidNotComplete();
            check(operationPage.Visible&&!finishPage.Visible&&progress.Value==0&&!completed);
            CompleteSetup(0);check(finishPage.Visible&&!operationPage.Visible&&completed&&proceed.Text=="Finish");
            CompleteSetup(3010);check(finishPage.Visible&&!runAfter.Checked&&!runAfter.Enabled&&summary.Text.Contains("Restart Windows"));
            completed=false;bool failedCompletionBlocked=false;try{CompleteSetup(1603);}catch(InvalidOperationException){failedCompletionBlocked=true;}check(failedCompletionBlocked&&!completed);
            completed=false;status.Text="Fixture portable session finished";PortableSessionFinished();
            check(operationPage.Visible&&progress.Value==100&&proceed.Text=="Open again");
            cancellation.Cancel();bool blocked=false;
            try {await ExecuteAsync(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"never-launch-"+Guid.NewGuid().ToString("N")+".exe"),"",false);}
            catch(OperationCanceledException){blocked=true;}
            check(blocked&&!installing);
            return count;
        }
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
