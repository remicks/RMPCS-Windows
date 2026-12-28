using RMPCS.Core;

internal static class ScheduledAdmissionChecks
{
    public static void Run(Action<bool,string> check)
    {
        var launch = new ScheduleLaunch(true,12,0,60,15);
        var inside = new DateTime(2026,12,27,12,30,0);
        var closed = new DateTime(2026,12,27,13,0,0);
        foreach(bool? pause in new bool?[]{false,true,null})
        foreach(var now in new[]{inside,closed})
        foreach(string? blocked in new string?[]{null,ServicingAdmission.Unavailable,"Windows servicing busy","Restart required"})
        {
            int repairs=0;
            var decision=ScheduledAdmission.Check(launch,()=>pause,()=>now,()=>{repairs++;return blocked;});
            check(decision.Allowed==(pause==false && now==inside && blocked is null),
                "final scheduled admission requires known unpaused, open window and clear servicing");
            check(decision.Quiet==(pause!=false) && repairs==(pause==false&&now==inside?1:0),
                "paused or unreadable preferences skip quietly before any servicing probe");
        }
        bool? paused=false; var clock=inside;
        var afterWait = ScheduledAdmission.Check(launch,()=>paused,()=>clock,()=>{clock=closed;return null;});
        check(!afterWait.Allowed && !afterWait.Quiet && afterWait.Reason!.Contains("window"),
            "window closing during the final repair probe prevents dispatch");
        clock=inside;
        var duringProbe = ScheduledAdmission.Check(launch,()=>paused,()=>clock,()=>{paused=true;return null;});
        check(!duringProbe.Allowed && duringProbe.Quiet,
            "a late pause signal after the probe prevents dispatch quietly");
        var readFault=ScheduledAdmission.Check(launch,()=>throw new IOException(),()=>inside,()=>throw new Exception("must not run"));
        check(!readFault.Allowed&&readFault.Quiet&&readFault.Reason==CarePause.UnreadableMessage,
            "fault while reading the pause setting is a quiet refusal");
        var repairFault=ScheduledAdmission.Check(launch,()=>false,()=>inside,()=>throw new UnauthorizedAccessException());
        check(!repairFault.Allowed&&repairFault.Reason!.Contains("could not be verified"),
            "fault in final scheduled repair preflight is not interpreted as clear");
        check(ScheduledAdmission.Check(launch with{Repair=false},()=>false,()=>inside,()=>throw new Exception("must not run")).Allowed,
            "unrelated scheduled light care does not query the repair gate");
        check(!ScheduledAdmission.CheckTiming(launch,()=>false,()=>throw new InvalidOperationException()).Allowed,
            "clock probe fault fails closed");

        // A unique named mutex is shared by separate fixture threads; never the real app's lock or registry.
        string name=(OperatingSystem.IsWindows()?@"Local\":"")+"RMPCS.Tests.CareAdmission."+Guid.NewGuid().ToString("N");
        using var held=new ManualResetEventSlim();
        using var release=new ManualResetEventSlim();
        bool? storedPause=false;
        Exception? fault=null;
        var writer = new Thread(()=>{
            try
            {
                using var lease=CareAdmissionLease.TryAcquire(name)??throw new Exception("fixture writer could not acquire");
                storedPause=true;
                held.Set();
                if(!release.Wait(TimeSpan.FromSeconds(10)))throw new TimeoutException();
            }
            catch(Exception ex){fault=ex;held.Set();}
        });
        writer.Start();
        try
        {
            check(held.Wait(TimeSpan.FromSeconds(10)) && fault is null,"pause writer has entered synthetic shared admission");
            using(var contender=CareAdmissionLease.TryAcquire(name))
                check(contender is null,"scheduler cannot enter while pause writer owns short lease");
        }
        finally{release.Set();writer.Join();}
        check(fault is null,"pause writer released its named fixture lease");
        using(var admission=CareAdmissionLease.TryAcquire(name))
        {
            check(admission is not null,"final admission can retry after writer releases");
            check(!ScheduledAdmission.Check(launch,()=>storedPause,()=>inside,()=>null).Allowed,
                "scheduler sees completed pause under the same lock and does not dispatch");
            storedPause=false;
        }
        using(var admission=CareAdmissionLease.TryAcquire(name))
        {
            check(admission is not null && ScheduledAdmission.Check(launch,()=>storedPause,()=>inside,()=>null).Allowed,
                "explicit resume permits a future authorized start");
            bool writerBlocked=false;
            var concurrent=new Thread(()=>{
                using var attempted=CareAdmissionLease.TryAcquire(name);
                writerBlocked=attempted is null;
            });
            concurrent.Start(); concurrent.Join();
            check(writerBlocked,"pause changes cannot be acknowledged concurrently with final admission");
        }
        using(var after=CareAdmissionLease.TryAcquire(name))
        {
            check(after is not null,"short admission lease released independently of a logically admitted run");
            storedPause=true;
        }
        check(!ScheduledAdmission.Check(launch,()=>storedPause,()=>inside,()=>null).Allowed,
            "pause after admission blocks subsequent runs, never claims it stopped a running one");
    }
}
