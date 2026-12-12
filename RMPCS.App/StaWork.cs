namespace RMPCS.App;

// Runs slow reads (registry, Task Scheduler and WScript.Shell COM) on a background STA thread, so the window
// stays responsive while lists load. Results are applied back on the UI thread by the awaiting caller.
internal static class StaWork
{
    internal static Task<T> Run<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception ex) { done.SetException(ex); }
        }) { IsBackground = true, Name = "RMPCS list reader" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}
