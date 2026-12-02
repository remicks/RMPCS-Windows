using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
internal partial class MonitoringOverlay
{
    private readonly GameFrameCapture gameCapture=new();
    private readonly GamingLatencyProbe latencyProbe=new();
    private readonly Dictionary<string,MetricDisplay> gamingDisplays=new(StringComparer.Ordinal);
    private FrameReading gameFrames=new();private LatencyReading gameLatency=new();private string gamingMessage="";
    internal bool GamingCaptureForChecks=>gameCapture.Active||latencyProbe.Active;
    internal void StartGamingCapture(GameTarget target)
    {
        if(testMode || widgetKey is not null || !SessionVisible || !EffectiveSampling().Gaming.Frames)throw new InvalidOperationException("Show the overlay with a visible frame metric first.");
        gameCapture.Start(target);
    }
    internal void StartGamingNetwork(string target)
    {
        if(testMode || widgetKey is not null || !SessionVisible || !EffectiveSampling().Gaming.Network)throw new InvalidOperationException("Show the overlay with a visible network-latency metric first.");
        latencyProbe.Start(target);
    }
    internal void StopGaming(){gameCapture.Stop();latencyProbe.Stop();gameFrames=new();gameLatency=new();}
    private void GamingActivity(bool useWidgetVisibility=true)
    {
        if(widgetKey is not null)return;
        var visible=activeSession?useWidgetVisibility?EffectiveSampling().Gaming:options.Gaming:new GamingPreferences();
        if(!visible.Frames && gameCapture.Active)gameCapture.Stop();
        if(!visible.Network && latencyProbe.Active)latencyProbe.Stop();
    }
    private void SampleGaming()
    {
        if(testMode || widgetKey is not null)return;
        GamingActivity();gameFrames=gameCapture.Read();gameLatency=latencyProbe.Read();
        gamingMessage=(EffectiveSampling().Gaming.Frames?gameCapture.Status+" ":"")+
            (EffectiveSampling().Gaming.Network?latencyProbe.Active?$"ICMP to {latencyProbe.Target}; {gameLatency.Attempts}/30 recent attempts. Not game-server telemetry.":"Latency probe off; start it in System overlay.":"");
    }
    internal static string GamingLabel(string key)=>key switch
    {
        "GameFPS"=>"APP FPS (ROLLING)","GameFrameTime"=>"FRAME TIME (MEAN)","GameLow"=>"1% LOW FPS", "GameP95"=>"FRAME TIME (P95)",
        "GameGPU"=>"GPU BUSY PER FRAME", "GameDisplayLatency"=>"FRAME-TO-DISPLAY LATENCY", "GamePing"=>"NETWORK RTT (ICMP)",
        "GameJitter"=>"NETWORK JITTER (ICMP)","GameLoss"=>"ICMP NO-REPLY RATE",_=>key
    };
    private double GamingScale(string key)=>key is "GameFPS" or "GameLow"?options.Gaming.FpsReference:key=="GamePing"?200:key=="GameLoss"?100:50;
    private void ConfigureGaming()
    {
        var keys=options.Gaming.Keys().Where(Owns).ToHashSet(StringComparer.Ordinal);
        foreach(var old in gamingDisplays.Keys.Where(k=>!keys.Contains(k)).ToArray()){MetricsPanel.Children.Remove(gamingDisplays[old]);gamingDisplays.Remove(old);}
        foreach(string key in keys)
        {
            if(!gamingDisplays.TryGetValue(key,out var display)){display=new();gamingDisplays.Add(key,display);MetricsPanel.Children.Add(display);}
            string detail=key switch{"GameLow"=>"At least 100 frames; slowest 1% mean reciprocal", "GameP95"=>"At least 20 frames; 95th percentile", "GameDisplayLatency"=>"CPU frame start to display; not click/input latency", "GameJitter"=>"Mean adjacent successful RTT difference", "GameLoss"=>"Last 30 ICMP attempts; blocking can look like loss",_=>""};
            display.Configure(options.Label(key, GamingLabel(key)),$"Reference {GamingScale(key)} {(key is "GameFPS" or "GameLow"?"FPS":key=="GameLoss"?"%":"ms")} (not a limit). "+detail,true,options.Gaming.Views);
        }
        GamingStatus.Visibility=gamingDisplays.Count>0?Visibility.Visible:Visibility.Collapsed;
    }
    private void RenderGaming()
    {
        foreach(var pair in gamingDisplays)
        {
            double? value=pair.Key switch{"GameFPS"=>gameFrames.Fps,"GameFrameTime"=>gameFrames.FrameTime,"GameLow"=>gameFrames.LowFps,"GameP95"=>gameFrames.P95,
                "GameGPU"=>gameFrames.GpuBusy,"GameDisplayLatency"=>gameFrames.DisplayLatency,"GamePing"=>gameLatency.Ping,"GameJitter"=>gameLatency.Jitter,"GameLoss"=>gameLatency.Loss,_=>null};
            string unit=pair.Key is "GameFPS" or "GameLow"?"FPS":pair.Key=="GameLoss"?"%":"ms";string label=value is double n?$"{n:F1} {unit}":"-";
            pair.Value.Update(label,label.Replace(" ","\n"),Monitoring.RelativePercent(value,GamingScale(pair.Key)));
        }
        GamingStatus.Text=gamingMessage;
    }
    internal void SyntheticGaming(FrameReading frames,LatencyReading latency)
    {if(!testMode)throw new InvalidOperationException("Synthetic mode only.");gameFrames=frames;gameLatency=latency;gamingMessage="Synthetic gaming metrics; no capture or network requests.";RenderGaming();}
}
