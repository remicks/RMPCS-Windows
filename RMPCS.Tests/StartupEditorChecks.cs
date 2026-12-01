using RMPCS.Core;
internal static class StartupEditorChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(StartupEditorPolicy.Locations.Length==7&&StartupEditorPolicy.Locations.Distinct().Count()==7,"seven distinct startup locations have edit modes");
        check(StartupEditorPolicy.ApprovalEnabled(null)==true,"missing Windows approval means no override");
        foreach(byte state in new byte[]{2,3,6,7})
        {
            var original=new byte[12];original[0]=state;original[5]=123;
            var enabled=StartupEditorPolicy.SetApproval(original,true,123456);
            var disabled=StartupEditorPolicy.SetApproval(original,false,123456);
            check(StartupEditorPolicy.ApprovalEnabled(enabled)==true&&StartupEditorPolicy.ApprovalEnabled(disabled)==false&&BitConverter.ToInt64(disabled,4)==123456&&BitConverter.ToInt64(enabled,4)==0&&original[0]==state&&original[5]==123,"approval toggles preserve original bytes and state family: "+state);
        }
        foreach(byte[] data in new[]{Array.Empty<byte>(),new byte[11],new byte[13],new byte[12],new byte[]{2,1,0,0,0,0,0,0,0,0,0,0}})
        {bool refused=false;try{_=StartupEditorPolicy.SetApproval(data,false,1);}catch(InvalidOperationException){refused=true;}check(refused&&StartupEditorPolicy.ApprovalEnabled(data) is null,"unknown Windows approval data cannot be rewritten");}
        var task=new StartupEditSnapshot("Task","Tasks",@"\Vendor\Updater",new string('A',64),true,null);
        StartupEditorPolicy.Validate(task);check(true,"an explicit non-system startup task snapshot is accepted");
        var folder=task with{Kind="Folder",Scope="UserFolder",Name="Example.lnk"};StartupEditorPolicy.Validate(folder);
        StartupEditorPolicy.Validate(task with{Kind="RunApproval",Scope="Machine32",Name="Example"});check(true,"Windows approvals are limited to the three fixed Run scopes");
        check(StartupEditorPolicy.Id(folder,"S-1-5-21-1")!=StartupEditorPolicy.Id(folder,"S-1-5-21-2")&&StartupEditorPolicy.Id(folder,"S-1-5-21-1")!=StartupEditorPolicy.Id(folder with{Scope="CommonFolder"},"S-1-5-21-1"),"protected backups distinguish user and startup location");
        check(StartupEditorPolicy.Id(folder,"S-1-5-21-1")!=StartupEditorPolicy.Id(folder with{Fingerprint=new string('B',64)},"S-1-5-21-1"),"changed source definitions receive a separate protected backup identity");
        foreach(var item in new[]{task with{Name=@"\Microsoft\Windows\SystemTask"},task with{Name=@"\Vendor\RMPCS-Care"},task with{Name=@"\..\Task"},task with{Allowed=false},task with{Fingerprint="bad"},folder with{Name=@"..\outside.lnk"},folder with{Name="item.lnk:stream"},folder with{Name="item.lnk."},folder with{Name="item.lnk "},folder with{Name="desktop.ini"},folder with{Scope="Arbitrary"},folder with{Name="CON.lnk"},folder with{Name="COM1.txt"},task with{Name=@"\\Vendor\Task"},task with{Name="\\"}})
        {bool refused=false;try{StartupEditorPolicy.Validate(item);}catch(InvalidOperationException){refused=true;}check(refused,"protected, changed or forged startup identities are rejected: "+item.Name);}
        var off=folder with{Enabled=false,Approval=Convert.ToBase64String(StartupEditorPolicy.SetApproval(null,false,123))};
        var prepared=StartupEditJournal.Begin("user",folder,off,null);
        check(prepared.Original==folder&&prepared.Applied==folder&&prepared.Pending==off,"journal preserves the original and intended state before native writes");
        check(StartupEditJournal.Begin("user",folder,off,prepared).Original==folder,"interruption before a write permits a safe retry");
        check(StartupEditJournal.Begin("user",off,folder,prepared).Original==folder,"interruption after a write permits recovery from the recorded pending state");
        var done=StartupEditJournal.Complete(prepared,off);
        check(done.Pending is null&&done.Applied==off&&done.Original==folder,"exact read-back finalizes the journal without losing the original approval");
        var restored=StartupEditJournal.Complete(StartupEditJournal.Begin("user",off,folder,done),folder);
        check(restored.Applied.Approval is null&&restored.Original==folder,"restore can remove a newly created Windows override to recover the exact original absence");
        foreach(Action action in new Action[]{()=>StartupEditJournal.Complete(prepared,folder),()=>StartupEditJournal.Begin("other-user",off,folder,done),()=>StartupEditJournal.Begin("user",off with{Fingerprint=new string('B',64)},folder with{Fingerprint=new string('B',64)},done),()=>StartupEditJournal.Begin("user",off with{Approval=Convert.ToBase64String(StartupEditorPolicy.SetApproval(null,false,999))},folder,done),()=>StartupEditJournal.Begin("user",folder,off,prepared with{Version=2}),()=>StartupEditJournal.Begin("user",folder,off with{Approval="invalid"},null)})
        {bool refused=false;try{action();}catch(InvalidOperationException){refused=true;}check(refused,"unverified state, outside changes, foreign owners and damaged journals fail closed");}
        var taskOff=task with{Enabled=false};var taskJournal=StartupEditJournal.Begin("user",task,taskOff,null);
        check(StartupEditJournal.Complete(taskJournal,taskOff).Applied==taskOff,"task state changes use the same verified journal without approval bytes");
    }
}
