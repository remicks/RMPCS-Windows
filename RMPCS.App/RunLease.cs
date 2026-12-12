namespace RMPCS.App;

internal sealed class RunLease : IDisposable
{
    private readonly Mutex mutex;
    private readonly bool owned;
    private static int heldHere;
    // True while this process holds a maintenance or startup lease, so a running destructive step can be told apart from a stuck busy flag.
    internal static bool HeldByThisProcess => Volatile.Read(ref heldHere) > 0;
    private RunLease(Mutex mutex, bool owned) { this.mutex = mutex; this.owned = owned; }
    public static RunLease? Acquire()=>Acquire(@"Global\DegeneratesInc.RMPCS.Maintenance");
    public static RunLease? AcquireStartup()=>Acquire(@"Global\DegeneratesInc.RMPCS.Startup");
    private static RunLease? Acquire(string name)
    {
        Mutex mutex;
        // Another Windows account (or a standard session, when this one is elevated) may already own the
        // global name with an ACL this token cannot open. That means another session holds it: report
        // "busy" through the existing null path instead of failing the run with a generic error.
        try { mutex = new Mutex(false, name); }
        catch (UnauthorizedAccessException) { return null; }
        bool obtained;
        try { obtained = mutex.WaitOne(0); } catch (AbandonedMutexException) { obtained = true; }
        if (!obtained) { mutex.Dispose(); return null; }
        Interlocked.Increment(ref heldHere);
        return new RunLease(mutex, true);
    }
    // Acquire and dispose on the same thread; startup writes run synchronously on their worker.
    public void Dispose() { if (owned) { Interlocked.Decrement(ref heldHere); mutex.ReleaseMutex(); } mutex.Dispose(); }
}
