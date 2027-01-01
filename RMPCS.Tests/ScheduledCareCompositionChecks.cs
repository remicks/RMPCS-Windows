using System.Collections.Concurrent;
using RMPCS.App;
using RMPCS.Core;

// Drives the production composition source with synthetic signals, leases and
// operations only. No audio, process, file or UI is touched. A unique Local fixture mutex
// is used only to verify handoff and ownership, never the live global name.
internal static class ScheduledCareCompositionChecks
{
    private static readonly ScheduleLaunch Repair = new(true,12,0,60,15,null,true,true);
    private static readonly DateTime Closed = new(2026,12,27,13,0,0);
    private const string PlaybackReason = "Audio playback is active or unknown.";
    private const string OutsideWindow = "Skipped: outside the authorized maintenance start window. No maintenance started.";
    private const string RestartPending = "Skipped: Restart pending. No maintenance started.";
    private const string Changed = "Skipped: workload or start conditions no longer allow maintenance. ";

    public static void Run(Action<bool,string> check)
    {
        var quiet = new Rig();
        quiet.Run(Repair);
        check(quiet.Result is {Stopped:false,Failed:0} && quiet.Calls==5 && quiet.Refusal is null,
            "composed quiet repair run executes all five operations");
        check(quiet.Executed.SequenceEqual(new[]{"UserTemp:7","WindowsTemp:7","FlushDns","RepairImage","ScanSystemFiles"}) &&
              quiet.Logs.Contains("Selected maintenance plan (not started):\n"+MaintenancePlan.Care.Describe()),
            "composed repair selects only the exact Care plan and ordered operations");
        check(quiet.Samples==4 && quiet.ServicingReads==7 && quiet.Delays.Count==0,
            "composed quiet run takes fresh samples and servicing reads at each stage");
        check(quiet.Admission.Acquired==6 && quiet.Admission.Refused==0 && quiet.Maintenance.Acquired==1 && quiet.LeasesClean,
            "admission leases never nest and every lease is released once on its own thread");
        check(quiet.Completed==1 && quiet.ReportedUnderLease, "completion reporting stays inside the maintenance lease");

        // Sample 3 belongs to the first mutation, after dispatch was admitted.
        var late = new (string Label, Action<Rig> Arrange, string Reason, int Calls, int Samples)[]
        {
            ("late playback", r=>r.OnSampled=n=>{if(n==3)r.Playback=true;}, PlaybackReason, 0, 3),
            ("late unknown playback", r=>r.OnSampled=n=>{if(n==3)r.Playback=null;}, PlaybackReason, 0, 3),
            ("late full-screen", r=>r.OnSampled=n=>{if(n==3)r.Fullscreen=true;}, "Full-screen or presentation state is active or unknown.", 0, 3),
            ("late pause", r=>r.OnSampled=n=>{if(n==3)r.Paused=true;}, CarePause.SkippedMessage, 0, 3),
            ("late admission contention", r=>r.Admission.RefuseAt=2, "Automatic-care admission is busy.", 0, 3),
            ("servicing starts before the first mutation", r=>r.OnServicing=n=>{if(n==3)r.Servicing="Restart pending.";}, RestartPending, 0, 3),
            ("servicing starts between runner and DISM mutation guard", r=>r.OnServicing=n=>{if(n==5)r.Servicing="Restart pending.";}, RestartPending, 3, 4)
        };
        foreach (var (label,arrange,reason,calls,samples) in late)
        {
            var rig = new Rig(); arrange(rig);
            rig.Run(Repair);
            check(rig.Result is {Stopped:true} && rig.Calls==calls && rig.Samples==samples &&
                  rig.MutationAdmitted==(calls>0) &&
                  ScheduledCompletion.From(rig.Result,rig.MutationAdmitted).Notice==(calls>0?CompletionNotice.Stopped:CompletionNotice.Deferred),
                $"{label} stops the composed run at the expected operation");
            check(rig.Logs.Count(x=>x=="Maintenance stopped at a safety boundary: "+reason)==1 && rig.LeasesClean,
                $"{label} reports its own signal and releases both leases");
        }

        // WindowsOperations also checks servicing outside the guard before a repair.
        // That path is a failed/skipped repair, not a boundary refusal.
        var runnerBlocked = new Rig { OnServicing = _=>{} };
        runnerBlocked.OnServicing=n=>{if(n==4)runnerBlocked.Servicing="Restart pending.";};
        runnerBlocked.Run(Repair);
        check(runnerBlocked.Result is {Stopped:false,Failed:2} && runnerBlocked.Calls==3 &&
              runnerBlocked.Executed.SequenceEqual(new[]{"UserTemp:7","WindowsTemp:7","FlushDns"}) &&
              runnerBlocked.Logs.Contains("RepairImage skipped: Restart pending.") &&
              runnerBlocked.Logs.Contains("SFC skipped because DISM failed or was blocked.") && runnerBlocked.LeasesClean,
            "runner pre-repair servicing refusal skips DISM/SFC without an extra mutation");

        var refused = new (string Label, Action<Rig> Arrange, string Reason, bool Quiet, int Samples, int Maintenance, int Admission, int Prepared)[]
        {
            ("not due", r=>r.Now=Closed, OutsideWindow, false,0,0,0,0),
            ("paused", r=>r.Paused=true, CarePause.SkippedMessage, true,0,0,0,0),
            ("unreadable pause", r=>r.Paused=null, CarePause.UnreadableMessage, true,0,0,0,0),
            ("servicing pending", r=>r.Servicing="Restart pending.", RestartPending, false,1,1,0,0),
            ("window closing during preparation", r=>r.OnPrepare=()=>r.Now=Closed, OutsideWindow, false,2,1,0,1),
            ("pause during preparation", r=>r.OnPrepare=()=>r.Paused=true, CarePause.SkippedMessage, true,2,1,0,1),
            ("playback during preparation", r=>r.OnPrepare=()=>r.Playback=true, Changed+"An audio playback session is active. No maintenance started.", false,2,1,0,1),
            ("admission busy", r=>r.Admission.RefuseAt=1, "Skipped: automatic-care admission is busy. No maintenance started.", false,2,1,0,1),
            ("pause at admission", r=>r.Admission.OnAcquire=()=>r.Paused=true, CarePause.SkippedMessage, true,2,1,1,1),
            ("input resuming at admission", r=>r.Admission.OnAcquire=()=>r.Idle=TimeSpan.Zero, Changed+"Ten minutes of input idle time has not been verified. No maintenance started.", false,2,1,1,1),
            ("servicing starting at admission", r=>r.OnServicing=n=>{if(n==2)r.Servicing="Restart pending.";}, RestartPending, false,2,1,1,1)
        };
        foreach (var (label,arrange,reason,silent,samples,maintenance,admission,prepared) in refused)
        {
            var rig = new Rig(); arrange(rig);
            rig.Run(Repair);
            check(rig.Deferred==1 && rig.Refusal!.Reason==reason && rig.Refusal.Quiet==silent,
                $"{label} defers once with the expected reason and notice policy");
            check(rig.Calls==0 && rig.Completed==0 && rig.Samples==samples && rig.Prepared==prepared,
                $"{label} is refused at the expected stage without executing");
            check(rig.Maintenance.Acquired==maintenance && rig.Admission.Acquired==admission && rig.LeasesClean &&
                rig.ReportedUnderLease==(maintenance==1), $"{label} reports before releasing exactly the leases it acquired");
        }

        var resumed = new Rig { Playback=true };
        bool idleWait = false;
        resumed.OnDelay = ()=>{idleWait=resumed.Calls==0&&resumed.Maintenance.Attempts==0;resumed.Playback=false;};
        resumed.Run(Repair);
        check(idleWait && resumed.Delays.SequenceEqual(new[]{TimeSpan.FromSeconds(60)}), "playback defers a due run without taking the maintenance lease");
        check(resumed.Result is {Stopped:false} && resumed.Calls==5 && resumed.Samples==5 && resumed.LeasesClean, "a due run resumes after playback ends");

        // Each cycle costs a 1s sample plus a 60s wait. The 15th ends at 855s of 900s.
        foreach (var (playback,reason) in new (bool?,string)[]{(true,"An audio playback session is active."),(null,"A workload signal is unavailable.")})
        {
            var rig = new Rig { Playback=playback };
            string name = playback?.ToString()??"unknown";
            rig.Run(Repair);
            check(rig.Refusal?.Reason=="Skipped: workload deferral time expired. No maintenance started." && rig.Calls==0 && rig.Maintenance.Attempts==0,
                $"persistent playback={name} expires without execution or a lease");
            check(rig.Samples==15 && rig.Delays.SequenceEqual(Enumerable.Repeat(TimeSpan.FromSeconds(60),14).Append(TimeSpan.FromSeconds(45))) &&
                rig.Logs.Count(x=>x=="Deferring start; recheck in at most 60 seconds: "+reason)==15, $"persistent playback={name} waits share one fifteen-minute budget");
        }

        var busy = new Rig(); busy.Maintenance.RefuseAt=1;
        busy.Run(Repair);
        check(busy.BusyReports==1 && busy.Deferred==0 && busy.Calls==0 && busy.Prepared==0 && busy.Samples==1 &&
            busy.Admission.Attempts==0 && busy.LeasesClean, "an active maintenance session prevents preparation and execution");

        // Workload deferral off intentionally ignores playback.
        var light = new Rig { Playback=true, Servicing="Restart pending." };
        light.Run(new ScheduleLaunch(false));
        check(light.Result is {Stopped:false} && light.Calls==3 && light.Samples==0 && light.ServicingReads==0 &&
            light.Admission.Acquired==4 && light.Admission.Refused==0 && light.LeasesClean, "deferral-off light care runs only its three operations without extra probes");
        check(light.Executed.SequenceEqual(new[]{"UserTemp:7","WindowsTemp:7","FlushDns"}) &&
              light.Logs.Contains("Selected maintenance plan (not started):\n"+MaintenancePlan.Light.Describe()),
            "composed light plan cannot acquire repair or advanced operations");

        // Dedicated worker reaches its guard before CleanAsync returns.
        // Old dispatch would still hold admission here; R6 must not.
        foreach (var launch in new[]{new ScheduleLaunch(false),Repair})
        {
            var early = new Rig { EarlyCleanupWorker=true };
            early.Run(launch);
            int expected = launch.Repair?5:3;
            check(early.Result is {Stopped:false,Failed:0} && early.Calls==expected && early.HandedOff &&
                  early.OwnedEveryMutation && early.Admission.Acquired==expected+1 &&
                  early.Admission.Refused==0 && early.MutationAdmitted && early.LeasesClean,
                $"early cleanup worker gets its own admission lease (repair={launch.Repair})");
        }

        // Change each signal after the preflight lease releases and before the first operation.
        var handoff = new (string Label, Action<Rig> Change)[]
        {
            ("pause", r=>r.Paused=true),
            ("unreadable pause", r=>r.Paused=null),
            ("playback", r=>r.Playback=true),
            ("unknown playback", r=>r.Playback=null),
            ("full-screen", r=>r.Fullscreen=true),
            ("servicing", r=>r.Servicing="Restart pending."),
            ("servicing unavailable", r=>r.OnServicing=_=>throw new IOException("fixture")),
            ("window closing", r=>r.Now=Closed),
            ("input resuming", r=>r.Idle=TimeSpan.Zero),
            ("AC power loss", r=>r.Ac=false)
        };
        foreach (var (label,change) in handoff)
        {
            var rig = new Rig { EarlyCleanupWorker=true };
            rig.OnDispatched=()=>change(rig);
            rig.Run(Repair);
            check(rig.Result is {Stopped:true} && rig.Calls==0 && !rig.MutationAdmitted &&
                  rig.HandedOff && rig.LeasesClean,
                $"{label} between dispatch and first mutation still refuses");
            check(rig.Result is not null && ScheduledCompletion.From(rig.Result,rig.MutationAdmitted) is
                  {ExitCode:0,Notice:CompletionNotice.Deferred},
                $"{label} without admitted operation reports deferred, not completed");
        }

        // Actual unique fixture mutex: a dedicated second thread tests occupancy
        // at handoff, at each guarded inert mutation, and after the run.
        string fixtureMutexName = @"Local\RMPCS.Fixture."+Guid.NewGuid().ToString("N");
        bool Free() => OnWorker(()=>{using var probe=CareAdmissionLease.TryAcquire(fixtureMutexName);return probe is not null;});
        var real = new Rig { EarlyCleanupWorker=true, AdmissionOverride=()=>CareAdmissionLease.TryAcquire(fixtureMutexName), AdmissionIsFree=Free };
        real.Run(Repair);
        check(real.HandedOff && real.Result is {Stopped:false,Failed:0} && real.Calls==5 &&
              real.OwnedEveryMutation && Free() && real.Maintenance.Clean,
            "real fixture mutex free at handoff, owned during every inert mutation, free after run");

        var partial = ScheduledCompletion.From(new(0,0,true,false),true);
        check(partial is {ExitCode:1,Notice:CompletionNotice.Stopped} && partial.Line.StartsWith("Stopped:") &&
              !partial.Line.Contains("Completed") && partial.Line.Contains("may already"),
            "a partly admitted run stop is not reported completed or successful");
        var none = ScheduledCompletion.From(new(0,0,true,false),false);
        check(none is {ExitCode:0,Notice:CompletionNotice.Deferred} && none.Line.StartsWith("Deferred:") &&
              none.Line.Contains("guarded maintenance operation was admitted") && !none.Line.Contains("Completed") &&
              !none.Line.Contains("no changes"),
            "a stop before any admitted operation reports a conservative deferral");
        check(ScheduledCompletion.From(new(1,0,true,false),false) is {ExitCode:1,Notice:CompletionNotice.NeedsReview} &&
              ScheduledCompletion.From(new(0,1,true,false),false) is {ExitCode:1,Notice:CompletionNotice.NeedsReview},
            "stopped run with failed or skipped work still needs review");
        var conflict = new MaintenanceResult(0,0,true,false) { Cleanup=[new(CleanupArea.UserTemp,1,42,0,true)] };
        var incomplete = conflict with { Cleanup=[new(CleanupArea.UserTemp,0,0,0,false)] };
        check(ScheduledCompletion.From(conflict,false) is {ExitCode:1,Notice:CompletionNotice.NeedsReview} &&
              ScheduledCompletion.From(incomplete,false) is {ExitCode:1,Notice:CompletionNotice.NeedsReview},
            "contradictory or incomplete cleanup counters override guard-only deferral");
        check(ScheduledCompletion.From(new(0,0,true,true),false) is {ExitCode:1,Notice:CompletionNotice.RestartPending},
            "unexpected stopped restart preserves the restart warning and failure exit");
        check(ScheduledCompletion.From(new(0,0,false,false),true) is
              {ExitCode:0,Notice:CompletionNotice.Finished,Line:"Completed: 0 failed tasks; 0 file entries skipped. Review repair command output."} &&
              ScheduledCompletion.From(new(1,0,false,false),true) is {ExitCode:1,Notice:CompletionNotice.NeedsReview},
            "unstopped runs keep their existing completion report");
        check(RunSummary.Format(new(0,0,true,false),TimeSpan.Zero,[],[]).Contains("before all planned operations finished") &&
              CompletionNotices.Text(CompletionNotice.Stopped).Contains("before all planned operations finished") &&
              !CompletionNotices.Text(CompletionNotice.Deferred).Contains("did not start") &&
              CompletionNotices.Text(CompletionNotice.NeedsReview).Contains("incomplete"),
            "stopped and deferred summary/notice wording remains conservative");
        string schedule = TaskDefinition.Build("S-1-5-21-42",Path.GetFullPath("RMPCS.exe"),false,
            new(ScheduleFrequency.Daily,DayOfWeek.Sunday,12,0,true,false,false));
        check(!schedule.Contains("RestartOnFailure") && schedule.Contains("<MultipleInstancesPolicy>IgnoreNew"),
            "owned task definition does not configure restart-on-failure, and ignores duplicate launches");

        var faulted = new Rig { OnPrepare=()=>throw new IOException("fixture") };
        bool propagated = false;
        try { faulted.Run(Repair); } catch (IOException) { propagated=true; }
        check(propagated && faulted.Calls==0 && faulted.Completed==0 && faulted.Maintenance.Acquired==1 && faulted.LeasesClean,
            "a preparation fault propagates and releases the maintenance lease once");
        var completionFault = new Rig { OnComplete=()=>throw new IOException("fixture completion") };
        propagated=false;
        try { completionFault.Run(Repair); } catch (IOException) { propagated=true; }
        check(propagated && completionFault.Calls==5 && completionFault.Maintenance.Acquired==1 &&
              completionFault.LeasesClean, "completion callback fault propagates after disposing both leases");
    }

    // Never allow Task.Run inlining on the waiting thread to hide mutex contention.
    private static T OnWorker<T>(Func<T> work)
    {
        T value=default!; Exception? fault=null;
        var thread=new Thread(()=>{try{value=work();}catch(Exception ex){fault=ex;}}){IsBackground=true};
        thread.Start();
        if(!thread.Join(TimeSpan.FromSeconds(15))) throw new TimeoutException("Fixture worker timed out.");
        if(fault is not null) throw new InvalidOperationException("Fixture worker failed.",fault);
        return value;
    }

    private sealed class Rig : IMaintenanceOperations
    {
        public bool? Paused=false, Playback=false, Fullscreen=false, Ac=true;
        public DateTime Now=new(2026,12,27,12,30,0);
        public TimeSpan Clock=TimeSpan.Zero, Idle=TimeSpan.FromMinutes(11);
        public string? Servicing;
        public int Calls, Samples, ServicingReads, Prepared, Completed, Deferred, BusyReports;
        public bool ReportedUnderLease, EarlyCleanupWorker, MutationAdmitted, HandedOff, OwnedEveryMutation=true;
        public Func<IDisposable?>? AdmissionOverride;
        public Func<bool>? AdmissionIsFree;
        public ScheduledAdmissionDecision? Refusal;
        public MaintenanceResult? Result;
        public Action? OnPrepare, OnDelay, OnComplete, OnDispatched;
        public Action<int>? OnSampled, OnServicing;
        public readonly List<TimeSpan> Delays=new();
        public readonly List<string> Logs=new(), Executed=new();
        public readonly Gate Maintenance=new(), Admission=new();
        private ScheduledMutationGuard guard=null!;
        public bool LeasesClean => Maintenance.Clean && Admission.Clean;

        public void Run(ScheduleLaunch launch)
        {
            var env = new ScheduledCareEnvironment
            {
                ReadPause=()=>Paused, Now=()=>Now, Elapsed=()=>Clock,
                Delay=async wait=>{await Task.Yield();Delays.Add(wait);Clock+=wait;OnDelay?.Invoke();},
                Sample=()=>Task.Run(async ()=>
                {
                    await Task.Yield(); // actual off-dispatcher, asynchronous observation
                    Samples++; Clock+=TimeSpan.FromSeconds(1);
                    var value=new WorkloadSample(10,20,0.1,Fullscreen,false,Ac,Idle,Playback);
                    OnSampled?.Invoke(Samples); // Changes made here are later than this sample.
                    return value;
                }),
                ReadStartConditions=()=>new WorkloadStartConditions(Ac,Idle),
                ReadFullscreen=()=>Fullscreen, ReadPlayback=()=>Playback,
                RepairBlocked=ReadServicing,
                AcquireMaintenance=Maintenance.Acquire, AcquireAdmission=AdmissionOverride??Admission.Acquire,
                CreateOperations=g=>{guard=g;HandedOff=(AdmissionIsFree?.Invoke() ?? !Admission.Held)&&Maintenance.Held;OnDispatched?.Invoke();return this;},
                Log=Logs.Add,
                Defer=d=>{Deferred++;Refusal=d;ReportedUnderLease=Maintenance.Held;},
                Busy=()=>BusyReports++,
                Prepare=async ()=>{await Task.Yield();Prepared++;Clock+=TimeSpan.FromSeconds(20);OnPrepare?.Invoke();},
                Complete=async (result,_,admitted)=>{await Task.Yield();Completed++;Result=result;MutationAdmitted=admitted;ReportedUnderLease=Maintenance.Held;OnComplete?.Invoke();}
            };
            Pump.Run(()=>ScheduledCareRun.RunAsync(launch,env));
        }

        public Task<CleanupResult> CleanAsync(CleanupArea area,int minimumAgeDays)
        {
            CleanupResult Execute()
            {
                try { using (guard.Enter()) { VerifyMutationOwnership(); Calls++; Executed.Add($"{area}:{minimumAgeDays}"); } return new CleanupResult(0,0,0); }
                catch (MaintenanceBoundaryRefusedException ex) { return new CleanupResult(0,0,0){StopReason=ex.Message}; }
            }
            async Task<CleanupResult> NormalWorker()
            {
                await Task.Yield(); // normal asynchronous worker timing, inert execution
                return await Task.Run(Execute);
            }
            // Force a different thread through the guard before the call returns.
            return EarlyCleanupWorker ? Task.FromResult(OnWorker(Execute)) : NormalWorker();
        }
        public Task<int> RunAsync(SystemCommand command)
        {
            using (guard.Enter(command is SystemCommand.RepairImage or SystemCommand.ScanSystemFiles))
            { VerifyMutationOwnership(); Calls++; Executed.Add(command.ToString()); }
            return Task.FromResult(0);
        }
        private void VerifyMutationOwnership()
        {
            OwnedEveryMutation &= Maintenance.Held &&
                (AdmissionIsFree is null ? Admission.OwnedByCurrentThread : !AdmissionIsFree());
        }
        private string? ReadServicing(){ServicingReads++;OnServicing?.Invoke(ServicingReads);return Servicing;}
        public string? RepairBlockReason()=>ReadServicing();
        public Task ResetSearchAsync()=>throw new NotSupportedException();
    }

    // Deliberately non-reentrant, and records a mutex's thread affinity.
    private sealed class Gate
    {
        public int Attempts, Acquired, Released, Refused, RefuseAt;
        public bool Held, WrongThread;
        private int ownerThread;
        public bool OwnedByCurrentThread => Held && ownerThread==Environment.CurrentManagedThreadId;
        public Action? OnAcquire;
        public bool Clean => !Held && Acquired==Released && !WrongThread;
        public IDisposable? Acquire()
        {
            if (++Attempts==RefuseAt || Held) { Refused++; return null; }
            Held=true; Acquired++; ownerThread=Environment.CurrentManagedThreadId;
            OnAcquire?.Invoke();
            return new Token(this,Environment.CurrentManagedThreadId);
        }
        private sealed class Token(Gate gate,int thread) : IDisposable
        {
            public void Dispose(){gate.Released++;gate.Held=false;gate.ownerThread=0;gate.WrongThread|=thread!=Environment.CurrentManagedThreadId;}
        }
    }

    // Single-thread context standing in for the WPF dispatcher.
    private sealed class Pump : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Work,object? State)> queue=new();
        public override void Post(SendOrPostCallback work,object? state)=>queue.Add((work,state));
        public static void Run(Func<Task> body)
        {
            var previous=Current; var pump=new Pump();
            SetSynchronizationContext(pump);
            try
            {
                var task=body();
                _=task.ContinueWith(_=>pump.queue.CompleteAdding(),TaskScheduler.Default);
                while (!pump.queue.IsCompleted)
                {
                    if (pump.queue.TryTake(out var item,TimeSpan.FromSeconds(20))) item.Work(item.State);
                    else if (!pump.queue.IsCompleted) throw new TimeoutException("Headless dispatcher fixture timed out.");
                }
                task.GetAwaiter().GetResult();
            }
            finally { SetSynchronizationContext(previous); }
        }
    }
}
