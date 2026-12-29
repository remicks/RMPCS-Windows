using System.Xml.Linq;
using RMPCS.Core;

internal static class ScheduledWorkloadAdmissionChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        var options = new ScheduleLaunch(true,12,0,60,15,null,true,true);
        var quiet = new WorkloadSample(10,20,0.1,false,false,true,TimeSpan.FromMinutes(11));
        var conditions = new WorkloadStartConditions(true,TimeSpan.FromMinutes(11));
        bool? paused=false;
        DateTime now=new(2026,12,27,12,30,0);
        TimeSpan clock=TimeSpan.Zero;
        int samples=0, quickReads=0, serviceReads=0;
        TimeSpan Elapsed()=>clock;
        Task<WorkloadSample> Sample(WorkloadSample value)
        {
            samples++;
            clock+=TimeSpan.FromSeconds(1);
            return Task.FromResult(value);
        }
        WorkloadStartConditions Conditions(){quickReads++;return conditions;}
        string? Service(){serviceReads++;return null;}
        ScheduledAdmissionDecision Final(ScheduleLaunch launch,ScheduledWorkloadEvidence? evidence,Func<string?>? service=null,
            Func<WorkloadStartConditions>? readConditions=null,Func<TimeSpan>? readElapsed=null)
            => ScheduledAdmission.CheckFinal(launch,()=>paused,()=>now,service??Service,readElapsed??Elapsed,evidence,readConditions??Conditions);

        var early = await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(early.Decision.Allowed&&early.Evidence!.StartedAt==TimeSpan.Zero&&samples==1,"initial observation is timed from the start of sampling");
        clock+=TimeSpan.FromSeconds(20); // Synthetic real run-conditions snapshot wait.
        check(ScheduledAdmission.Check(options,()=>paused,()=>now,Service).Allowed,
            "old admission shape reproduces the bug: ignores workload age after snapshot");
        var stale = Final(options,early.Evidence);
        check(!stale.Allowed && stale.Reason!.Contains("stale"),"initial quiet evidence cannot authorize work after the slow snapshot");
        var fresh = await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(fresh.Decision.Allowed&&samples==2&&fresh.Evidence!.StartedAt==TimeSpan.FromSeconds(21)&&Final(options,fresh.Evidence).Allowed,
            "repeated sample after snapshot permits a timely quiet start");

        foreach(var (reading,label) in new (WorkloadSample,string)[]{
            (quiet with{CpuPercent=70},"CPU"),(quiet with{MemoryPercent=85},"RAM"),(quiet with{TrafficMiBPerSecond=5},"network"),
            (quiet with{FullscreenOrPresentation=true},"full-screen"),(quiet with{CaptureActive=true},"microphone"),
            (quiet with{AcPower=false},"AC"),(quiet with{IdleFor=TimeSpan.Zero},"input"),
            (quiet with{CaptureActive=null},"unknown"),(quiet with{TrafficMiBPerSecond=double.NaN},"invalid")})
        {
            clock = TimeSpan.FromSeconds(25);
            var observed = await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(reading));
            var decision = Final(options,observed.Evidence);
            var operations=new InertOperations();
            if(decision.Allowed) await MaintenanceRunner.RunAsync(MaintenancePlan.Care,operations,_=>{});
            check(observed.Decision.Allowed&&!decision.Allowed&&operations.Calls==0,$"fresh {label} signals block every maintenance operation");
        }
        clock=TimeSpan.FromSeconds(40);
        var current=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        foreach(var (changed,label) in new (WorkloadStartConditions,string)[]{
            (conditions with{AcPower=false},"AC lost"),(conditions with{AcPower=null},"AC unknown"),
            (conditions with{IdleFor=TimeSpan.FromSeconds(1)},"resumed input"),(conditions with{IdleFor=null},"idle unknown")})
            check(!Final(options,current.Evidence,readConditions:()=>changed).Allowed,$"cheap final recheck blocks {label} after a quiet full sample");
        check(!Final(options,current.Evidence,readConditions:()=>throw new IOException()).Allowed,"fault in cheap signal recheck is not quiet");
        check(!Final(options,null).Allowed,"missing fresh observation fails closed");
        clock = current.Evidence!.StartedAt+TimeSpan.FromMilliseconds(4999);
        check(Final(options,current.Evidence).Allowed,"evidence remains eligible just before the five-second boundary");
        clock+=TimeSpan.FromMilliseconds(1);
        check(!Final(options,current.Evidence).Allowed,"exact five-second age expires evidence");
        clock=TimeSpan.FromSeconds(100);
        current=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(!Final(options,current.Evidence,service:()=>{clock+=TimeSpan.FromSeconds(4);return null;}).Allowed,"slow final servicing check expires quiet evidence under lease");
        clock=TimeSpan.FromMinutes(15)-TimeSpan.FromSeconds(2);
        current=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(current.Decision.Allowed&&!Final(options,current.Evidence,service:()=>{clock+=TimeSpan.FromSeconds(1);return null;}).Allowed,"original wait budget expires during final servicing despite fresh evidence");
        int before=samples;
        var expired=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(!expired.Decision.Allowed&&expired.Evidence is null&&samples==before,"no new sampling or budget reset once original wait expires");
        clock=TimeSpan.FromMinutes(15)-TimeSpan.FromSeconds(1);
        var during = await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(!during.Decision.Allowed && during.Decision.Reason!.Contains("expired"),"deadline expires during fresh final capture");
        clock=TimeSpan.FromSeconds(200);
        var slow=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>{clock+=TimeSpan.FromSeconds(10);return Task.FromResult(quiet);});
        check(!slow.Decision.Allowed&&slow.Decision.Reason!.Contains("time limit"),"a completed but late probe cannot evade timeout using a delayed continuation");
        clock=TimeSpan.FromMinutes(15)-TimeSpan.FromMilliseconds(10);
        var pending=new TaskCompletionSource<WorkloadSample>(TaskCreationOptions.RunContinuationsAsynchronously);
        var timed=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>pending.Task);
        pending.SetResult(quiet);
        check(!timed.Decision.Allowed&&timed.Evidence is null&&timed.Decision.Reason!.Contains("time limit"),"actual bounded wait refuses a stalled probe at the remaining budget");
        clock=TimeSpan.FromSeconds(2);
        var fault=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Task.FromException<WorkloadSample>(new IOException()));
        check(fault.Decision.Allowed&&!Final(options,fault.Evidence).Allowed,"probe exception yields unknown evidence, never authorization");
        var rollback=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>{clock=TimeSpan.Zero;return Task.FromResult(quiet);});
        check(!rollback.Decision.Allowed,"monotonic clock rollback during probe fails closed");
        check(!(await ScheduledWorkloadAdmission.CaptureAsync(options,()=>throw new InvalidOperationException(),()=>Sample(quiet))).Decision.Allowed,"elapsed clock failure before probe fails closed");

        clock=TimeSpan.FromSeconds(20);
        current=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        check(!Final(options,current.Evidence,readElapsed:()=>current.Evidence!.StartedAt-TimeSpan.FromTicks(1)).Allowed,"monotonic rollback before dispatch fails closed");
        paused=true;
        before=serviceReads;int quickBefore=quickReads;
        var pauseDecision=Final(options,current.Evidence);
        check(!pauseDecision.Allowed&&pauseDecision.Quiet&&serviceReads==before&&quickReads==quickBefore,"quiet pause policy survives final workload gate");
        paused=false;
        now=new(2026,12,27,13,0,0);
        check(!Final(options,current.Evidence).Allowed,"closed wall-clock window remains independent of monotonic budget");
        now=new(2026,12,27,12,30,0);
        check(!Final(options,current.Evidence,service:()=>"Restart pending").Allowed,"servicing refusal preserved");
        var resume=Final(options,current.Evidence,readConditions:()=>{paused=true;return conditions;});
        check(!resume.Allowed&&resume.Quiet,"pause changing during quick recheck is quiet refusal");
        paused=false;
        var closeDuring=Final(options,current.Evidence,readConditions:()=>{now=new(2026,12,27,13,0,0);return conditions;});
        check(!closeDuring.Allowed,"window closing during quick recheck prevents dispatch");
        now=new(2026,12,27,12,30,0);

        var unguarded=new ScheduleLaunch(false);
        before=samples;quickBefore=quickReads;
        clock=TimeSpan.FromHours(10);
        var bypass=await ScheduledWorkloadAdmission.CaptureAsync(unguarded,()=>throw new Exception("no clock needed"),()=>Sample(quiet));
        check(bypass.Decision.Allowed&&bypass.Evidence is null&&samples==before,"legacy deferral-off launch does not sample workload or start a deadline");
        check(Final(unguarded,null,readConditions:()=>throw new Exception("no conditions"),readElapsed:()=>throw new Exception("no clock")).Allowed&&quickReads==quickBefore,
            "unguarded legacy deferral-off launch retains existing timing-only policy");
        var idleAcOff=options with{DeferMinutes=0,WindowMinutes=0};
        bypass=await ScheduledWorkloadAdmission.CaptureAsync(idleAcOff,Elapsed,()=>Sample(quiet));
        check(bypass.Decision.Allowed&&bypass.Evidence is null&&samples==before&&Final(idleAcOff,null).Allowed,
            "explicit idle/AC rules with deferral off check only selected rules, not full workload or expired wait");
        check(!Final(idleAcOff,null,readConditions:()=>conditions with{AcPower=false}).Allowed &&
            !Final(idleAcOff,null,readConditions:()=>conditions with{IdleFor=TimeSpan.Zero}).Allowed,"deferral-off still enforces explicitly selected power/input safety");
        check(Final(idleAcOff with{RequireIdle=false},null,readConditions:()=>conditions with{IdleFor=null}).Allowed &&
            Final(idleAcOff with{RequireAc=false},null,readConditions:()=>conditions with{AcPower=null}).Allowed,"unselected idle/AC observations do not impose new policy");
        check(!Final(idleAcOff,null,readConditions:()=>{clock+=TimeSpan.FromSeconds(5);return conditions;}).Allowed,"stale quick observations fail closed without enabling workload deferral");

        XNamespace ns="http://schemas.microsoft.com/windows/2004/02/mit/task";
        string exe=OperatingSystem.IsWindows()?@"C:\Program Files\RMPCS\RMPCS.exe":"/fixture/RMPCS.exe";
        foreach(bool idle in new[]{false,true}) foreach(bool ac in new[]{false,true})
        {
            var xml=XDocument.Parse(TaskDefinition.Build("S-1-5-21-1",exe,false,new(ScheduleFrequency.Daily,DayOfWeek.Sunday,12,0,false,idle,ac)));
            string args=xml.Descendants(ns+"Arguments").Single().Value;
            check(ScheduleLaunch.TryParse(args.Split(' '),out var launch)&&launch.DeferMinutes==0&&launch.RequireIdle==idle&&launch.RequireAc==ac,
                $"new deferral-off schedule retains selected idle={idle} and AC={ac} gates");
            check((args=="--scheduled-light")==(!idle&&!ac),"legacy one-argument shape retained only when new launch has no additional guards");
            check(xml.Descendants(ns+"RunOnlyIfIdle").Single().Value==(idle?"true":"false")&&xml.Descendants(ns+"DisallowStartIfOnBatteries").Single().Value==(ac?"true":"false"),"OS scheduler idle/AC controls remain identical");
        }

        clock=TimeSpan.FromSeconds(10);
        current=await ScheduledWorkloadAdmission.CaptureAsync(options,Elapsed,()=>Sample(quiet));
        var inert=new InertOperations();
        if(Final(options,current.Evidence).Allowed) await MaintenanceRunner.RunAsync(MaintenancePlan.Care,inert,_=>{});
        check(inert.Calls==5,"timely quiet admission preserves normal operation dispatch");
    }
    private sealed class InertOperations : IMaintenanceOperations
    {
        public int Calls;
        public Task<CleanupResult> CleanAsync(CleanupArea area,int minimumAgeDays){Calls++;return Task.FromResult(new CleanupResult(0,0,0));}
        public Task<int> RunAsync(SystemCommand command){Calls++;return Task.FromResult(0);}
        public string? RepairBlockReason()=>null;
        public Task ResetSearchAsync()=>Task.CompletedTask;
    }
}
