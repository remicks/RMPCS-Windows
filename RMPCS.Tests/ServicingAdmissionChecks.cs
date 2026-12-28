using RMPCS.Core;

internal static class ServicingAdmissionChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        // No HKLM, system processes, real temp folders or settings are accessed.
        bool?[] tri = [false,true,null];
        foreach (var a in tri) foreach(var b in tri) foreach(var c in tri) foreach(var d in tri)
        foreach(var rename in tri)
        {
            var status = new ServicingSignals(a,b,c,d).Status(rename,TimeSpan.FromHours(2));
            bool allowed = a==false && b==false && c==false && d==false;
            check((ServicingAdmission.Blocked(status) is null)==allowed &&
                (ComponentCleanup.Blocked(status) is null)==allowed,
                "repair/component admission: only all four known-clear servicing signals permit mutation");
            check(status.FileRenameStateKnown==rename.HasValue && status.FileRenames==(rename==true) &&
                status.ServicingStateKnown==(a.HasValue&&b.HasValue&&c.HasValue&&d.HasValue),
                "unknown and informational file replacement signals are retained independently");
        }
        check(ServicingAdmission.Observe(()=>false)==false && ServicingAdmission.Observe(()=>true)==true,
            "negative registry observation differs from a positive one");
        check(ServicingAdmission.Observe(()=>throw new UnauthorizedAccessException()) is null &&
            ServicingAdmission.Observe(()=>throw new System.Security.SecurityException()) is null &&
            ServicingAdmission.Observe(()=>throw new IOException()) is null,
            "access, security and I/O failures become unknown rather than false");
        check(ServicingAdmission.Check(()=>throw new IOException())==ServicingAdmission.Unavailable &&
            ServicingAdmission.Check(()=>throw new ArgumentException())==ServicingAdmission.Unavailable,
            "unavailable or unexpectedly failing restart reader blocks repair");
        var unknown = new ServicingSignals(null,false,false,false).Status(false,TimeSpan.Zero);
        check(!RestartReport.Format(unknown,DateTime.UtcNow).StartsWith("No restart is pending") &&
            HealthSummary.Restart(unknown,null,DateTime.UtcNow).First().Level != HealthLevel.Good,
            "restart UI and summary never describe unknown as clear");
        var busy = new ServicingSignals(false,false,false,true).Status(false,TimeSpan.Zero);
        check(HealthSummary.Restart(busy,null,DateTime.UtcNow).First().Level == HealthLevel.Watch,
            "busy servicing is surfaced instead of a healthy restart rating");

        var plan = new MaintenancePlan { RepairImage=true, ScanFiles=true };
        var fake = new Operations([ServicingAdmission.Unavailable]);
        var result = await MaintenanceRunner.RunAsync(plan,fake,_=>{});
        check(fake.Commands.Count==0 && result.Failed==2 && result.RepairNotes.Any(n=>n.Contains("could not be verified")),
            "unknown gate blocks both DISM and SFC without invoking a repair");
        fake = new Operations([null,"Windows servicing work is queued"]);
        result = await MaintenanceRunner.RunAsync(plan,fake,_=>{});
        check(fake.Commands.SequenceEqual([SystemCommand.RepairImage]) && result.Failed==1 &&
            result.RepairNotes.Any(n=>n.Contains("queued")),
            "changed servicing state after DISM blocks SFC");
        fake = new Operations([null,null]){DismExit=3010};
        result = await MaintenanceRunner.RunAsync(plan,fake,_=>{});
        check(fake.Commands.SequenceEqual([SystemCommand.RepairImage]) && result.Failed==1 &&
            result.RepairNotes.Any(n=>n.Contains("DISM requires a restart")),
            "explicit DISM restart-required code blocks SFC even before registry reflects it");
        fake = new Operations([]){ThrowProbe=true};
        result = await MaintenanceRunner.RunAsync(plan,fake,_=>{});
        check(fake.Commands.Count==0 && result.Failed==2,
            "throwing fault during repair admission cannot launch any command");
        fake = new Operations([null,null]);
        result = await MaintenanceRunner.RunAsync(plan,fake,_=>{});
        check(fake.Commands.SequenceEqual([SystemCommand.RepairImage,SystemCommand.ScanSystemFiles]) && result.Failed==0,
            "clear state is rechecked before both repairs, preserving normal ordering");
        fake = new Operations([]){ThrowProbe=true};
        result = await MaintenanceRunner.RunAsync(MaintenancePlan.Light,fake,_=>{});
        check(result.Failed==0 && fake.Cleanups==2 && fake.Commands.SequenceEqual([SystemCommand.FlushDns]) && fake.Probes==0,
            "unrelated light care retains its existing inert operations without a servicing probe");
    }

    private sealed class Operations(IEnumerable<string?> reasons):IMaintenanceOperations
    {
        private readonly Queue<string?> blocked = new(reasons);
        public List<SystemCommand> Commands {get;} = [];
        public int DismExit {get;init;}
        public bool ThrowProbe {get;init;}
        public int Cleanups, Probes;
        public string? RepairBlockReason()
        {
            Probes++;
            if(ThrowProbe)throw new UnauthorizedAccessException("synthetic");
            return blocked.Count>0?blocked.Dequeue():null;
        }
        public Task<CleanupResult> CleanAsync(CleanupArea area,int days)
        { Cleanups++; return Task.FromResult(new CleanupResult(0,0,0)); }
        public Task<int> RunAsync(SystemCommand command)
        {Commands.Add(command);return Task.FromResult(command==SystemCommand.RepairImage?DismExit:0);}
        public Task ResetSearchAsync()=>Task.CompletedTask;
    }
}
