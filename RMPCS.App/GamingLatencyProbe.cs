using System.Net.NetworkInformation;
using RMPCS.Core;

namespace RMPCS.App;
internal sealed class GamingLatencyProbe : IDisposable
{
    private readonly object gate=new();private Task? worker;private CancellationTokenSource? cancel;
    private LatencyWindow window=new();private double lastReply=double.NegativeInfinity;private int generation;
    internal string Target {get;private set;}="";
    internal bool Active{get{lock(gate)return cancel is not null;}}
    internal void Start(string target)
    {
        var address=LatencyWindow.Target(target);
        lock(gate)
        {
            if(worker is {IsCompleted:false})throw new InvalidOperationException("The previous latency probe is active or stopping. Stop it, then retry.");
            var source=new CancellationTokenSource();cancel=source;window=new();lastReply=double.NegativeInfinity;Target=address.ToString();int ticket=++generation;var token=source.Token;
            worker=Task.Run(async()=>
            {
                using var ping=new Ping();
                try
                {
                    while(!token.IsCancellationRequested)
                    {
                        double? value=null;try{var reply=await ping.SendPingAsync(address,TimeSpan.FromSeconds(1),new byte[32],new PingOptions(64,false),token).ConfigureAwait(false);if(reply.Status==IPStatus.Success)value=reply.RoundtripTime;}
                        catch(Exception ex)when(ex is PingException or System.Net.Sockets.SocketException or System.Security.SecurityException){}
                        lock(gate)if(ticket==generation){window.Add(value);lastReply=GameFrameCapture.Now;}
                        await Task.Delay(1000,token).ConfigureAwait(false);
                    }
                }
                catch(OperationCanceledException){}
                // The worker owns its token source: Stop only cancels it, so the loop never touches a disposed source.
                finally{source.Dispose();}
            });
        }
    }
    internal LatencyReading Read(){lock(gate)return GameFrameCapture.Now-lastReply<=4?window.Read():new();}
    internal void Stop(){lock(gate){generation++;try{cancel?.Cancel();}catch(ObjectDisposedException){}cancel=null;window=new();lastReply=double.NegativeInfinity;Target="";}}
    public void Dispose()=>Stop();
}
