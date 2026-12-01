using System.Diagnostics;
using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    private bool gamingDownload,readingGames;
    private void PutGamingControls()
    {
        var g=preferences.Overlay.Gaming;
        GamingEnabledChoice.IsChecked=g.Enabled;GamingFpsChoice.IsChecked=g.Fps;GamingFrameChoice.IsChecked=g.FrameTime;GamingLowChoice.IsChecked=g.LowFps;
        GamingP95Choice.IsChecked=g.P95;GamingGpuChoice.IsChecked=g.GpuBusy;GamingDisplayChoice.IsChecked=g.DisplayLatency;
        GamingPingChoice.IsChecked=g.Ping;GamingJitterChoice.IsChecked=g.Jitter;GamingLossChoice.IsChecked=g.Loss;
        GamingFpsScaleChoice.SelectedItem=g.FpsReference;
    }
    private GamingPreferences GamingChoices()=>new GamingPreferences
    {
        Enabled=GamingEnabledChoice.IsChecked==true,Fps=GamingFpsChoice.IsChecked==true,FrameTime=GamingFrameChoice.IsChecked==true,
        LowFps=GamingLowChoice.IsChecked==true,P95=GamingP95Choice.IsChecked==true,GpuBusy=GamingGpuChoice.IsChecked==true,DisplayLatency=GamingDisplayChoice.IsChecked==true,
        Ping=GamingPingChoice.IsChecked==true,Jitter=GamingJitterChoice.IsChecked==true,Loss=GamingLossChoice.IsChecked==true,
        FpsReference=GamingFpsScaleChoice.SelectedItem is int fps?fps:240,Views=overlayViewDraft.Gaming.Views
    }.Normalize();
    private async void GamingProcesses_Click(object sender,RoutedEventArgs e)
    {
        if(TestMode || readingGames)return;readingGames=true;GamingProcessButton.IsEnabled=false;var cancel=windowLifetime.Token;
        try
        {
            var items=await Task.Run(()=>
            {
                var result=new List<GameTarget>();using var own=Process.GetCurrentProcess();int session=own.SessionId;
                foreach(var process in Process.GetProcesses())using(process)
                {
                    cancel.ThrowIfCancellationRequested();if(result.Count>=512)continue;
                    try{if(process.Id>4 && process.Id!=Environment.ProcessId && process.SessionId==session)result.Add(new(process.Id,process.StartTime.ToUniversalTime().Ticks,StartupInventory.Clean(process.ProcessName,120)));}
                    catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){}
                }
                return result.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            },cancel);
            GamingProcessChoice.ItemsSource=items;GamingProcessStatus.Text=$"{items.Length} accessible processes in this Windows session. Select the actual game executable, not its launcher. No app was started.";
        }
        catch(OperationCanceledException){}
        finally{readingGames=false;GamingProcessButton.IsEnabled=true;}
    }
    private void GamingStart_Click(object sender,RoutedEventArgs e)
    {
        if(TestMode || busy)return;
        if(!GamingChoices().Frames || GamingProcessChoice.SelectedItem is not GameTarget game){GamingProcessStatus.Text="Enable gaming metrics and a frame metric, refresh running apps, then select a game.";return;}
        try{ShowOverlay(OverlayChoices());monitoringOverlay?.StartGamingCapture(game);GamingProcessStatus.Text="Frame capture requested for "+game+". Readings appear after frames arrive. Hiding all frame widgets/overlay ends capture; restart explicitly.";}
        catch(Exception ex)when(ex is IOException or InvalidOperationException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Security.SecurityException){GamingProcessStatus.Text="Capture unavailable: "+ex.Message+" Download verified frame capture support if it is missing.";}
    }
    private void GamingPing_Click(object sender,RoutedEventArgs e)
    {
        if(TestMode || busy)return;
        if(!GamingChoices().Network){GamingProcessStatus.Text="Enable gaming metrics and at least one ICMP latency metric first.";return;}
        try{var target=LatencyWindow.Target(GamingPingTarget.Text);ShowOverlay(OverlayChoices());monitoringOverlay?.StartGamingNetwork(target.ToString());GamingProcessStatus.Text="ICMP probe started to "+target+". This measures that endpoint, not the game's own latency. Hiding its metrics stops requests.";}
        catch(Exception ex)when(ex is InvalidOperationException or ArgumentException or System.Net.NetworkInformation.PingException){GamingProcessStatus.Text=ex.Message;}
    }
    private void GamingStop_Click(object sender,RoutedEventArgs e)
    {if(TestMode)return;monitoringOverlay?.StopGaming();GamingProcessStatus.Text="Frame capture and latency probing stopped. No game was closed or changed.";}
    private async void GamingDownload_Click(object sender,RoutedEventArgs e)
    {
        if(TestMode || busy || gamingDownload)return;
        if(monitoringOverlay?.GamingCaptureForChecks==true){GamingProcessStatus.Text="Stop gaming capture/probing before changing frame capture support.";return;}
        if(!Confirm("Download optional PresentMon 2.6.0 frame capture support from its official GitHub release?\n\nRMPCS verifies a pinned SHA-256 and size, then stores the 980 KB executable in an administrator-protected Program Files folder. No service or driver is installed, no game is launched and capture does not start automatically. Capture uses Windows ETW and can add overhead; compatibility with every game/anti-cheat is not guaranteed. The MIT license is included with RMPCS."))return;
        gamingDownload=true;GamingDownloadButton.IsEnabled=false;GamingProcessStatus.Text="Downloading and verifying optional frame capture support. No capture has started.";var cancel=windowLifetime.Token;
        try{await Task.Run(()=>PresentMonComponent.Install(cancel),cancel);GamingProcessStatus.Text="PresentMon 2.6.0 size/SHA-256 verified in protected storage. Select a running game and Start frame capture.";}
        catch(OperationCanceledException){GamingProcessStatus.Text="Frame-support download stopped or timed out.";}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Net.Http.HttpRequestException or System.Security.SecurityException){GamingProcessStatus.Text="Frame support unavailable: "+ex.Message;}
        finally{gamingDownload=false;GamingDownloadButton.IsEnabled=true;}
    }
}
