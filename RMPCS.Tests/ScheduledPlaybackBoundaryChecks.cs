using RMPCS.Core;

// Synthetic signals and one unique temporary file only. No real maintenance,
// audio session, named lease or live application state is touched.
internal static class ScheduledPlaybackBoundaryChecks
{
    private const string PlaybackReason = "Audio playback is active or unknown.";

    public static async Task RunAsync(Action<bool,string> check)
    {
        var single = new MaintenancePlan { RepairImage = true };

        using (var fresh = new Fixture())
        {
            var before = fresh.ReadBytes();
            var result = await fresh.RunAsync(single);
            check(!result.Stopped && result.Failed==0 && fresh.Calls==1 && fresh.Samples==1,
                "fresh idle with known-silent playback permits exactly one operation");
            check(!fresh.ReadBytes().SequenceEqual(before) && fresh.AlwaysLeased && !fresh.LeaseHeld,
                "permitted fixture mutation occurs under the admission lease, which is then released");
        }

        var denied = new (string Label, Action<Fixture> Arrange, string Reason, int Samples)[]
        {
            ("playback starting immediately after the idle sample", f=>f.OnSampled=()=>f.Playback=true, PlaybackReason, 1),
            ("playback starting while the lease is acquired", f=>f.OnAcquire=()=>f.Playback=true, PlaybackReason, 1),
            ("playback starting during the final servicing probe", f=>f.OnServicing=()=>f.Playback=true, PlaybackReason, 1),
            ("playback unknown at the first read", f=>f.Playback=null, PlaybackReason, 1),
            ("playback becoming unknown at the final read", f=>f.OnPlaybackRead=read=>{if(read==2)f.Playback=null;}, PlaybackReason, 1),
            ("a fault in the final playback read", f=>f.OnPlaybackRead=read=>{if(read==2)throw new IOException();}, PlaybackReason, 1),
            ("evidence expiring during the final playback read", f=>f.OnPlaybackRead=read=>{if(read==2)f.Clock+=TimeSpan.FromSeconds(5);}, "stale", 1),
            ("AC lost during final playback read", f=>f.OnPlaybackRead=read=>{if(read==2)f.Ac=false;}, "AC", 1),
            ("fullscreen begins during final playback read", f=>f.OnPlaybackRead=read=>{if(read==2)f.Fullscreen=true;}, "Full-screen", 1),
            ("slow final playback read", f=>f.OnPlaybackRead=read=>{if(read==2)Thread.Sleep(450);}, PlaybackReason, 1),
            ("care paused before admission", f=>f.Paused=true, CarePause.SkippedMessage, 0),
            ("care pause state unreadable", f=>f.Paused=null, CarePause.UnreadableMessage, 0),
            ("care paused while the lease is acquired", f=>f.OnAcquire=()=>f.Paused=true, CarePause.SkippedMessage, 1)
        };
        foreach (var (label,arrange,reason,samples) in denied)
        {
            using var fixture = new Fixture();
            var before = fixture.ReadBytes();
            arrange(fixture);
            var result = await fixture.RunAsync(single);
            check(result.Stopped && fixture.Calls==0, $"{label} denies every executor call");
            check(fixture.ReadBytes().SequenceEqual(before), $"{label} leaves fixture bytes unchanged");
            check(fixture.Samples==samples && fixture.Logs.Any(x=>x.Contains(reason)),
                $"{label} is refused at the expected point for the expected reason");
            check(!fixture.LeaseHeld, $"{label} does not leak the admission lease");

            // Signals becoming quiet again must not revive a refused run.
            fixture.ClearSignals();
            result = await fixture.RunAsync(single);
            check(result.Stopped && fixture.Calls==0 && fixture.ReadBytes().SequenceEqual(before),
                $"{label} remains refused for the rest of the run");
        }

        // Entry 1 clears its evidence, entry 2 samples again, and entry 3 reuses
        // that sample because it is less than three seconds old.
        var several = new MaintenancePlan { FlushDns = true, RepairImage = true, ScanFiles = true };
        using (var control = new Fixture())
        {
            var result = await control.RunAsync(several);
            check(!result.Stopped && control.Calls==3 && control.Samples==2,
                "third quiet operation proceeds on the subsequent eligible sample");
        }
        using (var resumed = new Fixture())
        {
            byte[]? atResume = null;
            resumed.OnExecuted = calls=>
            {
                if (calls!=2) return;
                atResume = resumed.ReadBytes();
                resumed.Playback = true;
            };
            var result = await resumed.RunAsync(several);
            check(result.Stopped && resumed.Calls==2 && resumed.Samples==2,
                "playback resuming after a reusable sample permits zero further executor calls");
            check(atResume is not null && resumed.ReadBytes().SequenceEqual(atResume),
                "fixture bytes are unchanged from the moment playback resumes");
            check(resumed.Logs.Any(x=>x.Contains(PlaybackReason)) && !resumed.LeaseHeld,
                "reused-sample refusal reports playback and releases the lease");
        }
    }

    private sealed class Fixture : IMaintenanceOperations, IDisposable
    {
        private readonly string path = Path.Combine(Path.GetTempPath(),"RMPCS.Tests.Playback."+Guid.NewGuid().ToString("N")+".bin");
        private readonly ScheduledMutationGuard guard;

        public bool? Paused = false;
        public bool? Playback = false;
        public bool? Ac = true;
        public bool? Fullscreen = false;
        public TimeSpan Clock = TimeSpan.Zero;
        public int Calls, Samples, PlaybackReads;
        public bool LeaseHeld, AlwaysLeased = true;
        public readonly List<string> Logs = new();
        public Action? OnSampled, OnAcquire, OnServicing;
        public Action<int>? OnPlaybackRead, OnExecuted;

        public Fixture()
        {
            File.WriteAllBytes(path,new byte[]{0x52,0x4D,0x50,0x43,0x53});
            var options = new ScheduleLaunch(true,12,0,60,15,null,true,true);
            var idle = TimeSpan.FromMinutes(11);
            guard = new ScheduledMutationGuard(options,
                ()=>Paused,
                ()=>new DateTime(2026,12,27,12,30,0),
                ()=>Clock,
                ()=>
                {
                    Samples++;
                    Clock += TimeSpan.FromSeconds(1);
                    var quiet = new WorkloadSample(10,20,0.1,false,false,true,idle,false);
                    OnSampled?.Invoke();
                    return Task.FromResult(quiet);
                },
                ()=>new WorkloadStartConditions(Ac,idle),
                ()=>Fullscreen,
                ()=>
                {
                    PlaybackReads++;
                    OnPlaybackRead?.Invoke(PlaybackReads);
                    return Playback;
                },
                ()=>{OnServicing?.Invoke();return null;},
                ()=>{OnAcquire?.Invoke();return new Lease(this);});
        }

        public Task<MaintenanceResult> RunAsync(MaintenancePlan plan) => MaintenanceRunner.RunAsync(plan,this,Logs.Add);
        public byte[] ReadBytes() => File.ReadAllBytes(path);
        public void ClearSignals()
        {
            Paused = false; Playback = false; Ac = true; Fullscreen = false;
            OnSampled = OnAcquire = OnServicing = null;
            OnPlaybackRead = OnExecuted = null;
        }

        public Task<int> RunAsync(SystemCommand command)
        {
            using (guard.Enter(command is SystemCommand.RepairImage or SystemCommand.ScanSystemFiles))
            {
                Calls++;
                AlwaysLeased &= LeaseHeld;
                // Stand-in for the irreversible mutation.
                File.WriteAllBytes(path,ReadBytes().Append((byte)Calls).ToArray());
            }
            OnExecuted?.Invoke(Calls);
            return Task.FromResult(0);
        }
        public Task<CleanupResult> CleanAsync(CleanupArea area,int minimumAgeDays) => throw new NotSupportedException();
        public string? RepairBlockReason() => null;
        public Task ResetSearchAsync() => throw new NotSupportedException();
        public void Dispose() => File.Delete(path);

        private sealed class Lease : IDisposable
        {
            private readonly Fixture owner;
            public Lease(Fixture owner){this.owner=owner;owner.LeaseHeld=true;}
            public void Dispose() => owner.LeaseHeld=false;
        }
    }
}
