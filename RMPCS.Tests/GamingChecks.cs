using RMPCS.Core;

internal static class GamingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var defaults=new OverlayPreferences().Normalize();
        check(!defaults.Gaming.Enabled && !defaults.Gaming.Keys().Any(),"gaming capture/probes are off by default");
        var gaming=new GamingPreferences{Enabled=true,P95=true,GpuBusy=true,DisplayLatency=true,Jitter=true,Loss=true};
        check(gaming.Keys().Count()==9 && gaming.Frames && gaming.Network,"nine optional gaming metrics have stable keys");
        check(gaming.Only(new HashSet<string>{"GamePing"}) is {Frames:false,Network:true,Fps:false,Ping:true},"hidden frame widgets disable frame collection without disabling a visible network probe");
        check(!(gaming with{Views=new(){Numbers=false}}).Keys().Any() && (gaming with{FpsReference=-1}).Normalize().FpsReference==240,"empty gaming views stop demand and invalid graph references normalize");
        var prefs=new AppPreferences{Overlay=new(){Gaming=gaming}}.Normalize();
        check(AppPreferences.Parse(prefs.ToJson())==prefs,"gaming flags/styles round-trip through preferences");
        check(!SettingsBackup.Import(SettingsBackup.Export(prefs,"0.14.11")).Overlay.Gaming.Enabled,"importing a backup cannot turn on gaming collection");

        const string header="Application,ProcessID,SwapChainAddress,FrameTime,GPUBusy,DisplayLatency";
        var csv=new PresentMonCsv(42);csv.Read(header,out _);
        check(csv.HeaderReady && csv.Read("\"game, name.exe\",42,0x123,16.5,4,12",out var frame) && frame==new GameFrame("0x123",16.5,4,12),"PresentMon CSV parses quoted names and v2 metrics by header");
        foreach(string row in new[]{"game,41,0x123,16,4,12","game,42,0x123,NaN,4,12","game,42,0x123,Infinity,4,12","game,42,0x123,-1,4,12","game,42,not-a-chain,16,4,12","game,42,0x123,0,4,12","\"unfinished,42,0x123,16,4,12"})
            check(!csv.Read(row,out _),"malformed/wrong-process/nonfinite frame data is rejected: "+row);
        var reordered=new PresentMonCsv(42);reordered.Read("FrameTime,SwapChainAddress,ProcessID,Application",out _);
        check(reordered.Read("10,0xABC,42,game",out frame) && frame is {GpuBusy:null,DisplayLatency:null},"missing optional GPU/display metrics stay unavailable rather than estimated");
        check(!reordered.Read(new string('a',4097),out _),"oversized frame lines are rejected");
        check(!csv.Read("game,42,0x123,16,4,12,unexpected",out _) && !csv.Read("game,42,0x123,16",out _),"changed or truncated CSV row shapes cannot shift metric values");
        var wrong=new PresentMonCsv(42);wrong.Read("ProcessID,SwapChainAddress,FrameTime,FrameTime",out _);check(!wrong.HeaderReady,"duplicate header columns cannot change metric meaning");
        var window=new FrameWindow();for(int i=0;i<99;i++)window.Add(new("0x1",10,2,8),i*.01);
        check(window.Read(1).LowFps is null && window.Read(1).Fps==100,"1% low waits for at least 100 frames and FPS uses frame time");
        window.Add(new("0x1",100,null,null),1);
        var reading=window.Read(1);
        check(Math.Abs(reading.Fps!.Value-1000/10.9)<.0001 && reading.LowFps==10 && reading.P95==10 && reading.GpuBusy==2 && reading.DisplayLatency==8,"rolling FPS, slowest-1% low, nearest-rank P95 and available-only latency means use explicit definitions");
        for(int i=0;i<5;i++)window.Add(new("0x2",1,null,null),1.1+i*.01);
        check(window.Read(1.2).Chain=="0x1" && window.Read(1.2).Frames==100,"multiple swap chains are not summed into inflated FPS");
        check(window.Read(4.5).Fps is null,"frame readings expire after three seconds without new frames");
        var bounded=new FrameWindow();for(int i=0;i<12000;i++)bounded.Add(new("0x1",10,null,null),i*.0001);
        check(bounded.Count==10000 && bounded.Read(1.3).Frames==10000,"high-FPS capture memory is capped at 10000 frames");
        bounded.Add(new("0x1",10,null,null),50);check(bounded.Count==1 && bounded.Read(50).Fps is null,"old capture windows cannot contaminate a new observation period");
        var pings=new LatencyWindow();pings.Add(10);pings.Add(14);pings.Add(null);pings.Add(30);
        var latency=pings.Read();check(latency is {Ping:30,Jitter:4,Loss:25,Attempts:4},"ICMP jitter uses adjacent successful replies and no-reply rate includes failed attempts");
        pings.Add(null);check(pings.Read().Ping is null,"a missed ping cannot display the previous successful RTT as current");
        for(int i=0;i<40;i++)pings.Add(20);check(pings.Read() is {Ping:20,Jitter:0,Loss:0,Attempts:30},"network statistics are bounded to the last 30 attempts");
        check(LatencyWindow.Target("127.0.0.1").ToString()=="127.0.0.1" && LatencyWindow.Target("2001:4860:4860::8888").AddressFamily==System.Net.Sockets.AddressFamily.InterNetworkV6,"latency target accepts explicit IPv4/IPv6 addresses without DNS");
        foreach(string target in new[]{"example.com","https://1.1.1.1/","0.0.0.0","::","224.0.0.1","ff02::1","255.255.255.255","::ffff:224.0.0.1"})
        {bool refused=false;try{LatencyWindow.Target(target);}catch(ArgumentException){refused=true;}check(refused,"non-unicast/hostname/URL probe targets are refused: "+target);}
        var placements=WidgetLayout.Save(gaming.Keys().Select(k=>new WidgetPlacement(k,"Current",.2,.3,true)));
        check(WidgetLayout.Parse(placements).Length==9,"gaming widgets preserve independent positions and locks");
    }
}
