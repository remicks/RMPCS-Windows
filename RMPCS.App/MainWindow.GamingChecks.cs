using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    internal async Task VerifyGamingUiAsync(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Synthetic checks only.");
        int checks=0;void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);checks++;}
        var initial=preferences;int tab=MainTabs.SelectedIndex;
        try
        {
            MainTabs.SelectedIndex=Array.IndexOf(AppPreferences.Pages,"Overlay");
            Check(GamingEnabledChoice.IsChecked!=true && GamingProcessChoice.Items.Count==0 && !gamingDownload,"gaming controls start without capture, target selection or downloads");
            GamingEnabledChoice.IsChecked=true;OverlayViewMetricChoice.SelectedIndex=6;
            OverlayViewCircleValue.IsChecked=true;OverlayViewGraph.IsChecked=true;
            var choice=OverlayChoices().Gaming;
            Check(choice.Enabled && choice.Fps && choice.FrameTime && choice.Views.CircleWithValue && choice.Views.Graph && !preferences.Overlay.Gaming.Enabled,"gaming display options are captured independently without saving or starting capture: "+System.Text.Json.JsonSerializer.Serialize(choice));
            GamingProcesses_Click(this,new());GamingDownload_Click(this,new());GamingStart_Click(this,new());GamingPing_Click(this,new());GamingStop_Click(this,new());
            Check(!readingGames && !gamingDownload && monitoringOverlay is null,"synthetic main-window handlers cannot enumerate processes, download, capture or probe networks");
            var game=new GamingPreferences{Enabled=true,P95=true,GpuBusy=true,DisplayLatency=true,Jitter=true,Loss=true,Views=new(){Graph=true,CircleWithValue=true}};
            var options=new OverlayPreferences{Cpu=false,Memory=false,Network=false,DiskSpace=false,Uptime=false,Topmost=false,Gaming=game,Width=340};
            using var overlay=new MonitoringOverlay(this,true);overlay.Configure(options);overlay.ShowSession();await Task.Delay(50);
            overlay.SyntheticGaming(new(120,8.33,80,12,4,20,500,"0x1"),new(25,3,0,30));overlay.UpdateLayout();
            Check(overlay.DisplaysForChecks.Count(d=>d.Visibility==Visibility.Visible)==9 && overlay.DisplaysForChecks.Count(d=>d.HistoryCount==1)==9,"nine gaming readings share themed display views and bounded graph histories");
            bool frameBlocked=false,pingBlocked=false;
            try{overlay.StartGamingCapture(new(42,1,"fixture"));}catch(InvalidOperationException){frameBlocked=true;}
            try{overlay.StartGamingNetwork("127.0.0.1");}catch(InvalidOperationException){pingBlocked=true;}
            Check(frameBlocked && pingBlocked && !overlay.GamingCaptureForChecks,"synthetic overlay rejects actual frame capture and network probing");
            overlay.SaveSyntheticPreview(Path.ChangeExtension(output,".png"));
            overlay.Configure(options with{Widgets=true});overlay.ShowSession();await Task.Delay(50);
            Check(overlay.WidgetCountForChecks==9 && overlay.WidgetsForChecks.All(w=>w.DisplaysForChecks.Count(d=>d.Visibility==Visibility.Visible)==1),"gaming metrics detach into individually positioned widgets with one metric per window");
            overlay.HideSession();Check(!overlay.SessionVisible && !overlay.Sampling && !overlay.ChildSamplingForChecks && !overlay.GamingCaptureForChecks,"hiding gaming widgets stops the shared sampling lifecycle");
            var args=GameFrameCapture.Arguments(42,"RMPCS-fixture");
            Check(args.Contains("--no_track_input") && args.Contains("--output_stdout") && args.Contains("--process_id") && !args.Contains("--output_file") && !args.Contains("--stop_existing_session"),"capture uses one PID, memory-only stdout, no input tracking and no interference with other trace sessions");
            Check(PresentMonComponent.Hash.Length==64 && PresentMonComponent.Size<1024*1024 && PresentMonComponent.Url.StartsWith("https://github.com/GameTechDev/PresentMon/releases/",StringComparison.Ordinal),"optional frame capture has a fixed official URL, size and SHA-256 pin");
        }
        finally{preferences=initial;PutPreferenceControls();ApplyPreferences();MainTabs.SelectedIndex=tab;}
        File.WriteAllText(output,$"{checks} gaming UI/lifecycle checks passed. Synthetic frames/RTTs only; no game capture, network probing, downloads, injection, services or drivers.\n");
    }
}
