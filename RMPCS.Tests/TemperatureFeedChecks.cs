using System.Text.Json;
using RMPCS.Core;

internal static class TemperatureFeedChecks
{
    public static void Run(Action<bool,string> check)
    {
        long now=1750000000000;
        var cpu=new TemperatureSource("In-app hardware","CPU",TemperaturePolicy.Key("In-app hardware","/cpu/0"),"CPU hardware / Core (Tctl/Tdie)");
        var package=new TemperatureSource("LibreHardwareMonitor WMI","CPU",TemperaturePolicy.Key("LibreHardwareMonitor WMI","/cpu/0"),"CPU Package");
        var gpu=new TemperatureSource("In-app hardware","GPU",TemperaturePolicy.Key("In-app hardware","/gpu/0"),"GPU hardware / GPU Hot Spot");
        var edge=gpu with { Key=TemperaturePolicy.Key("In-app hardware","/gpu/1"),Name="GPU Edge" };
        var storage=new TemperatureSource("Windows storage","Storage",TemperaturePolicy.Key("Windows storage","/disk/0"),"Drive temperature");
        TemperaturePreferences Opt(params TemperatureSource[] sources)=>new() {
            Enabled=true,ShareTemperatures=true,SelectionJson=JsonSerializer.Serialize(sources),Views=new(){Numbers=true}};
        var opts=Opt(cpu,gpu,storage);
        var cache=new Dictionary<string,CachedTemperature>(){
            [cpu.Key]=new(61.5,now-5000,cpu),[gpu.Key]=new(83,now-100,gpu),
            [storage.Key]=new(30,now,storage),[package.Key]=new(50,now,package),[edge.Key]=new(63,now,edge)};
        var pair=TemperatureFeedPolicy.Select(opts,cache,now);
        check(pair.Cpu==new TemperatureFeedReading("CPU Tctl/Tdie",61.5,now-5000),"explicit AMD package sensor semantic preserved");
        check(pair.Gpu==new TemperatureFeedReading("GPU Hotspot",83,now-100),"hotspot not mislabeled edge");
        check(TemperatureFeedPolicy.Select(Opt(cpu,gpu with {Name="GPU Edge"}),cache,now).Gpu!.Label=="GPU Hotspot","observed provider semantic wins over editable saved label");
        cache[gpu.Key]=new(83,now-100,gpu with{Provider="OpenHardwareMonitor WMI"});
        check(TemperatureFeedPolicy.Select(opts,cache,now).Gpu is null,"mismatched provider rejected");
        cache[gpu.Key]=new(83,now-100,gpu);
        check(TemperatureFeedPolicy.Select(Opt(package,edge),cache,now)==(new TemperatureFeedReading("CPU Package",50,now),new TemperatureFeedReading("GPU Edge",63,now)),"package and edge labels explicit");
        check(TemperatureFeedPolicy.Select(Opt(cpu,package,gpu),cache,now).Cpu is null,"ambiguous CPU sources not automatically selected");
        check(TemperatureFeedPolicy.Select(Opt(cpu,gpu,edge),cache,now).Gpu is null,"ambiguous GPU sources not automatically selected");
        check(TemperatureFeedPolicy.Select(Opt(cpu),cache,now).Gpu is null,"unselected GPU cannot be exported");
        check(TemperatureFeedPolicy.Select(Opt(gpu),cache,now).Cpu is null,"unselected CPU cannot be exported");
        check(TemperatureFeedPolicy.Select(Opt(storage),cache,now)==(null,null),"storage sensor not exported");
        check(TemperatureFeedPolicy.Select(opts with {ShareTemperatures=false},cache,now)==(null,null),"sharing disabled by opt-in");
        check(TemperatureFeedPolicy.Select(opts with {Enabled=false},cache,now)==(null,null),"display disabled");
        check(TemperatureFeedPolicy.Select(opts with {Views=new(){Numbers=false}},cache,now)==(null,null),"no visible temperature views");
        check(!new TemperaturePreferences().ShareTemperatures,"new/legacy preferences default to no export");
        check(JsonSerializer.Deserialize<TemperaturePreferences>(JsonSerializer.Serialize(opts))!.ShareTemperatures,"explicit opt-in preference roundtrip");
        var prefs=new AppPreferences{Overlay=new OverlayPreferences{Temperatures=opts}};
        string backup=SettingsBackup.Export(prefs,"2.0.7");
        check(!AppPreferences.Parse(JsonSerializer.Deserialize<SettingsBackupDocument>(backup)!.PreferencesJson).Overlay.Temperatures.ShareTemperatures,
            "portable backup excludes the account-specific disclosure opt-in");
        // Simulate an older/manually authored valid backup which contains true.
        string raw=prefs.ToJson();
        var incoming=new SettingsBackupDocument("RMPCS.Settings",1,"2.0.6",DateTimeOffset.UtcNow,raw,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw))));
        check(!SettingsBackup.Import(JsonSerializer.Serialize(incoming)).Overlay.Temperatures.ShareTemperatures,
            "import cannot implicitly enable sharing even if a valid backup requests it");
        check(TemperatureFeedPolicy.Label(cpu with{Name="private unknown label / different reading"})=="CPU Selected Sensor","no raw CPU label leakage");
        check(TemperatureFeedPolicy.Label(gpu with{Name="device custom serial"} )=="GPU Selected Sensor","no raw GPU label leakage");
        check(TemperatureFeedPolicy.Label(gpu with{Name="GPU Core"})=="GPU Core","core is not renamed edge");
        cache[cpu.Key]=new(64,now-15000,cpu);
        check(TemperatureFeedPolicy.Select(opts,cache,now).Cpu is not null,"freshness exact boundary accepted");
        cache[cpu.Key]=new(64,now-15001,cpu);
        check(TemperatureFeedPolicy.Select(opts,cache,now).Cpu is null,"sample older than 15 seconds absent");
        cache[cpu.Key]=new(64,now+1,cpu);
        check(TemperatureFeedPolicy.Select(opts,cache,now).Cpu is null,"future time rejected");
        foreach(double? n in new double?[]{null,0,-50.01,200.01,double.NaN,double.PositiveInfinity,double.NegativeInfinity})
        {
            cache[cpu.Key]=new(n,now,cpu);
            check(TemperatureFeedPolicy.Select(opts,cache,now).Cpu is null,"invalid/sentinel value omitted");
        }
        cache[cpu.Key]=new(60,now,cpu);
        cache[gpu.Key]=new(83,now,gpu);
        var records=new List<TemperatureFeedSnapshot>();
        var p=new TemperatureFeedPublisher(records.Add);
        p.Observe(opts with {ShareTemperatures=false},cache,now,1);check(records.Count==0,"opt-out causes no startup write");
        p.Observe(opts,cache,now,1000);check(records.Count==1,"opt-in publishes one cached sample");
        p.Observe(opts,cache,now+2000,3000);check(records.Count==1,"same display snapshot causes no extra output");
        cache[gpu.Key]=new(81,now+5000,gpu);p.Observe(opts,cache,now+5000,6000);check(records.Count==2,"new sample publishes new sequence");
        check(records[1].Instance==records[0].Instance&&records[1].Sequence==records[0].Sequence+1,"producer instance sequence monotonic");
        p.Observe(Opt(cpu),cache,now+6000,7000);check(records.Count==3&&records[^1].Gpu is null,"hidden or deselected metric disappears");
        p.Invalidate(now+6010,7010);check(records.Count==4&&records[^1].Cpu is null&&records[^1].Gpu is null,"hide/reset immediately publishes unavailable");
        p.Invalidate(now+6020,7020);check(records.Count==4,"redundant reset no write");
        p.Observe(opts,cache,now+16000,18000);check(records.Count==5&&records[^1].Cpu is null&&records[^1].Gpu is not null,"staleness separate by metric");
        p.Observe(opts,cache,now+20001,22001);check(records.Count==6&&records[^1].Cpu is null&&records[^1].Gpu is null,"expired samples are null");
        var bytes=TemperatureFeedPolicy.Serialize(records[0]);
        using(var doc=JsonDocument.Parse(bytes)){
            var root=doc.RootElement;
            check(root.EnumerateObject().Select(v=>v.Name).ToHashSet().SetEquals(new[]{"schema","instance","sequence","publishedUnixMs","cpu","gpu"}),"fixed schema fields");
            check(root.GetProperty("cpu").EnumerateObject().Select(v=>v.Name).ToHashSet().SetEquals(new[]{"label","celsius","sampleUnixMs"}),"only fixed reading fields");
            check(root.GetProperty("schema").GetInt32()==1&&bytes.Length<=4096&&records[0].Instance.Length==32,"bounded v1 wire contract");
            string json=System.Text.Encoding.UTF8.GetString(bytes);
            check(!json.Contains(cpu.Key)&&!json.Contains("CPU hardware")&&!json.Contains(storage.Key)&&!json.Contains("Drive temperature"),"no source identity/path/raw label or other reading exported");
        }
        int attempts=0;
        var blocked=new TemperatureFeedPublisher(_=>{attempts++;throw new UnauthorizedAccessException();});
        blocked.Observe(opts,cache,now+5000,1000);
        blocked.Observe(opts,cache,now+5000,1100);
        check(attempts==1,"failed write does not spin or retry on every display call");
        blocked.Invalidate(now+5000,1101);
        check(attempts==2,"invalidation attempts once on opt-out/hide without fallback");
        blocked.Invalidate(now+5000,1102);
        check(attempts==2,"rate limit prevents an immediate hidden retry");
        blocked.Invalidate(now+6100,2201);
        check(attempts==3,"a later existing lifecycle call retries a failed clear without a new timer");

        var clears=new List<TemperatureFeedSnapshot>();bool denyNull=false;
        var retry=new TemperatureFeedPublisher(snapshot=>{
            if(denyNull && snapshot.Cpu is null && snapshot.Gpu is null)throw new IOException("synthetic reader excludes delete sharing");
            clears.Add(snapshot);
        });
        retry.Observe(opts,cache,now+5000,1000);
        denyNull=true;retry.Invalidate(now+5001,1001);
        check(clears.Count==1,"failed null replacement does not claim revocation succeeded");
        denyNull=false;retry.Invalidate(now+5500,1500);
        check(clears.Count==1,"failed clear retry does not spin before one second");
        retry.Observe(opts with {ShareTemperatures=false},cache,now+6001,2001);
        check(clears.Count==2&&clears[^1].Cpu is null&&clears[^1].Gpu is null&&clears[^1].Sequence==3,
            "existing opted-out display tick retries clear after reader releases the file");
        retry.Invalidate(now+9000,5000);
        check(clears.Count==2,"successful revocation stops all extra writes");

        var uncertain=new List<TemperatureFeedSnapshot>();bool failAfterWrite=false;
        var afterRename=new TemperatureFeedPublisher(snapshot=>{
            uncertain.Add(snapshot);
            if(failAfterWrite)throw new IOException("synthetic final ACL check fails after replacement");
        });
        var empty=new Dictionary<string,CachedTemperature>();
        afterRename.Observe(opts,empty,now+5000,1000); // successful null
        failAfterWrite=true;afterRename.Observe(opts,cache,now+6000,2000); // actual value landed but writer reports failure
        failAfterWrite=false;afterRename.Observe(opts,empty,now+7000,3000);
        check(uncertain.Count==3&&uncertain[^1].Cpu is null&&uncertain[^1].Gpu is null&&uncertain[^1].Sequence>uncertain[^2].Sequence,
            "failed publication cannot cause stale on-disk values to be mistaken for a successfully published null pair");

        var previous=TemperatureFeedPolicy.Serialize(clears[0]);
        check(!TemperatureFeedPolicy.ExpiredPreviousSnapshot(previous,clears[0].PublishedUnixMs+15000),
            "prior producer snapshot is not removed at exact expiry boundary");
        check(TemperatureFeedPolicy.ExpiredPreviousSnapshot(previous,clears[0].PublishedUnixMs+15001),
            "recognized prior producer snapshot is eligible only after expiry");
        check(!TemperatureFeedPolicy.ExpiredPreviousSnapshot(previous,clears[0].PublishedUnixMs-1),
            "clock regression or future publication is not treated as a safe removal");
        check(!TemperatureFeedPolicy.ExpiredPreviousSnapshot(new byte[4097],now+60000) &&
            !TemperatureFeedPolicy.ExpiredPreviousSnapshot(System.Text.Encoding.UTF8.GetBytes("{}"),now+60000),
            "oversized and unrecognized records cannot authorize deletion");
        string extra=System.Text.Encoding.UTF8.GetString(previous).Replace("{\"schema\":1","{\"schema\":1,\"extra\":true");
        check(!TemperatureFeedPolicy.ExpiredPreviousSnapshot(System.Text.Encoding.UTF8.GetBytes(extra),now+60000),
            "unexpected fields cannot authorize removal of prior file");
    }
}
