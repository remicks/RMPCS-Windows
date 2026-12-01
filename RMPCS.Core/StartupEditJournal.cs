namespace RMPCS.Core;

public sealed record StartupEditBackup(string Sid,StartupEditSnapshot Original,StartupEditSnapshot Applied,StartupEditSnapshot? Pending=null,int Version=1);

// A journal is persisted before the native write and finalized only after an exact read-back.
public static class StartupEditJournal
{
    private static void ValidateState(StartupEditSnapshot item)
    {
        StartupEditorPolicy.Validate(item);
        if(item.Kind=="Task")
        {if(item.Approval is not null)throw new InvalidOperationException("Task backup contains an approval value.");return;}
        if(item.Approval?.Length>16)throw new InvalidOperationException("Invalid approval backup size.");
        byte[]? bytes;
        try{bytes=item.Approval is null?null:Convert.FromBase64String(item.Approval);}catch(FormatException){throw new InvalidOperationException("Invalid approval backup.");}
        if(StartupEditorPolicy.ApprovalEnabled(bytes)!=item.Enabled)throw new InvalidOperationException("Approval backup state does not match its value.");
    }
    private static bool SameSource(StartupEditSnapshot a,StartupEditSnapshot b)=>a.Kind==b.Kind&&a.Scope==b.Scope&&a.Name==b.Name&&a.Fingerprint==b.Fingerprint;
    public static StartupEditBackup Begin(string sid,StartupEditSnapshot current,StartupEditSnapshot planned,StartupEditBackup? previous)
    {
        ValidateState(current);ValidateState(planned);
        if(!SameSource(current,planned)||current.Enabled==planned.Enabled)throw new InvalidOperationException("Startup change does not match the selected source.");
        if(previous is not null)
        {
            ValidateState(previous.Original);ValidateState(previous.Applied);if(previous.Pending is not null)ValidateState(previous.Pending);
            if(previous.Version!=1 || previous.Sid!=sid || !SameSource(previous.Original,current) || !SameSource(previous.Applied,current) || previous.Pending is not null && !SameSource(previous.Pending,current) || previous.Applied!=current && previous.Pending!=current)
                throw new InvalidOperationException("This entry changed outside RMPCS or conflicts with its protected backup. The earlier backup was retained; no change was made.");
        }
        return new(sid,previous?.Original??current,current,planned);
    }
    public static StartupEditBackup Complete(StartupEditBackup journal,StartupEditSnapshot actual)
    {
        ValidateState(actual);
        if(journal.Pending is null || journal.Pending!=actual)throw new InvalidOperationException("The changed startup state could not be verified. Refresh before retrying.");
        return journal with{Applied=actual,Pending=null};
    }
}
