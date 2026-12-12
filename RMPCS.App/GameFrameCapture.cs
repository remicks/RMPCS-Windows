using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using RMPCS.Core;

namespace RMPCS.App;
internal sealed record GameTarget(int Id,long Started,string Name)
{
    public override string ToString()=>Name+" (PID "+Id+")";
}
internal sealed class GameFrameCapture : IDisposable
{
    private readonly object gate=new();
    private FrameWindow frames=new();
    private Process? child;
    private CancellationTokenSource? cancel;
    private Task? reader;
    private string? session;
    private int generation;
    private string status="Frame capture off; choose a game and Start frame capture.";
    internal string Status {get{lock(gate)return status;}}
    internal bool Active {get{lock(gate)return child is not null;}}
    internal static string[] Arguments(int pid,string session)=>["--process_id",pid.ToString(System.Globalization.CultureInfo.InvariantCulture),"--session_name",session,"--output_stdout","--no_console_stats","--v2_metrics","--no_track_input","--terminate_on_proc_exit"];
    internal void Start(GameTarget target)
    {
        lock(gate)
        {
            if(reader is {IsCompleted:false})throw new IOException("Frame capture is active or still stopping. Stop it and wait before starting another.");
            using var game=Process.GetProcessById(target.Id);
            if(game.HasExited || game.StartTime.ToUniversalTime().Ticks!=target.Started)throw new IOException("That game process exited or changed. Refresh the process list.");
            var binary=PresentMonComponent.OpenVerified();
            try
            {
                cancel?.Dispose();
                frames=new();session="RMPCS-"+Environment.ProcessId+"-"+Guid.NewGuid().ToString("N");cancel=new();int ticket=++generation;
                var start=new ProcessStartInfo(PresentMonComponent.FilePath){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=PresentMonComponent.Root};
                start.Environment["PATH"]=Environment.GetFolderPath(Environment.SpecialFolder.System);
                foreach(string argument in Arguments(target.Id,session))start.ArgumentList.Add(argument);
                child=Process.Start(start)??throw new IOException("Frame capture did not start.");
                var process=child;var ownSession=session;var token=cancel.Token;
                status="Capturing "+target.Name+"; waiting for application frames.";
                reader=Task.Run(()=>Consume(process,binary,ownSession,target.Id,ticket,token));
            }
            catch { binary.Dispose();if(session is not null)StopEtw(session);child?.Dispose();child=null;cancel?.Dispose();cancel=null;session=null;throw; }
        }
    }
    private async Task Consume(Process process,FileStream binary,string ownSession,int pid,int ticket,CancellationToken token)
    {
        var parser=new PresentMonCsv(pid);string error="";
        async Task Errors(){while(await process.StandardError.ReadLineAsync(token).ConfigureAwait(false) is string line)if(error.Length<600)error=StartupInventory.Clean(error+" "+line,600);}
        var errors=Errors();
        try
        {
            while(await process.StandardOutput.ReadLineAsync(token).ConfigureAwait(false) is string line)
            {
                if(line.Length>4096)throw new IOException("Frame capture returned an oversized row.");
                if(parser.Read(line,out var frame))lock(gate){if(ticket==generation){frames.Add(frame!,Now);status="Capturing PID "+pid+"; rolling app-frame statistics.";}}
            }
            await process.WaitForExitAsync(token).ConfigureAwait(false);await errors.ConfigureAwait(false);
            lock(gate)if(ticket==generation)status="Frame capture ended. "+(error.Length>0?error:"The game exited or capture support is unavailable.");
        }
        catch(Exception ex)when(ex is IOException or OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {lock(gate)if(ticket==generation)status=ex is OperationCanceledException?"Frame capture stopped.":"Frame capture unavailable: "+ex.Message;}
        finally
        {
            try{if(!process.HasExited)process.Kill(true);using var wait=new CancellationTokenSource(1500);await process.WaitForExitAsync(wait.Token).ConfigureAwait(false);}catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or OperationCanceledException){}
            StopEtw(ownSession);try{await errors.ConfigureAwait(false);}catch(Exception ex)when(ex is OperationCanceledException or IOException or InvalidOperationException){}
            lock(gate){if(ticket==generation){child=null;frames=new();session=null;} }
            binary.Dispose();process.Dispose();
        }
    }
    internal static double Now=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
    internal FrameReading Read(){lock(gate)return frames.Read(Now);}
    // Called from the UI. The lock only swaps state; stopping the trace and killing PresentMon happen outside it, and
    // nothing here waits for the process to exit: the reader task does that in the background and disposes it.
    internal void Stop()
    {
        Process? running;string? name;CancellationTokenSource? stopping;
        lock(gate)
        {
            generation++;running=child;name=session;stopping=cancel;
            child=null;session=null;cancel=null;frames=new();status="Frame capture stopped; restart explicitly when ready.";
        }
        try{stopping?.Cancel();}catch(ObjectDisposedException){}
        if(name is not null)StopEtw(name);
        try{if(running is not null && !running.HasExited)running.Kill(true);}catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or ObjectDisposedException){}
        if(name is not null)StopEtw(name);
        stopping?.Dispose();
    }
    // Only the unique session created by this instance is stopped; never PresentMon/other tools' sessions.
    private static void StopEtw(string name)
    {
        int size=Marshal.SizeOf<TraceProperties>(),bytes=size+(name.Length+1)*2;IntPtr buffer=Marshal.AllocHGlobal(bytes);
        try
        {
            for(int i=0;i<bytes;i++)Marshal.WriteByte(buffer,i,0);
            var data=new TraceProperties{Wnode=new(){BufferSize=(uint)bytes},LoggerNameOffset=(uint)size};Marshal.StructureToPtr(data,buffer,false);
            Marshal.Copy((name+'\0').ToCharArray(),0,IntPtr.Add(buffer,size),name.Length+1);ControlTraceW(0,name,buffer,1);
        }
        finally{Marshal.FreeHGlobal(buffer);}
    }
    [StructLayout(LayoutKind.Sequential)] private struct WnodeHeader{public uint BufferSize,ProviderId;public ulong HistoricalContext;public long Timestamp;public Guid Guid;public uint ClientContext,Flags;}
    [StructLayout(LayoutKind.Sequential)] private struct TraceProperties{public WnodeHeader Wnode;public uint BufferSize,MinimumBuffers,MaximumBuffers,MaximumFileSize,LogFileMode,FlushTimer,EnableFlags,AgeLimit,NumberOfBuffers,FreeBuffers,EventsLost,BuffersWritten,LogBuffersLost,RealTimeBuffersLost;public IntPtr LoggerThreadId;public uint LogFileNameOffset,LoggerNameOffset;}
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern uint ControlTraceW(ulong handle,string name,IntPtr properties,uint control);
    public void Dispose()=>Stop();
}
