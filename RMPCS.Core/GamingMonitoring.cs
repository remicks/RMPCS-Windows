using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace RMPCS.Core;

public sealed record GamingPreferences
{
    public bool Enabled { get; init; }
    public bool Fps { get; init; } = true;
    public bool FrameTime { get; init; } = true;
    public bool LowFps { get; init; } = true;
    public bool P95 { get; init; }
    public bool GpuBusy { get; init; }
    public bool DisplayLatency { get; init; }
    public bool Ping { get; init; } = true;
    public bool Jitter { get; init; }
    public bool Loss { get; init; }
    public int FpsReference { get; init; } = 240;
    public MetricViewPreferences Views { get; init; } = new() { Graph = true };
    public GamingPreferences Normalize() => this with { Views = Views ?? new(), FpsReference = FpsReference is 60 or 120 or 144 or 165 or 240 or 360 ? FpsReference : 240 };
    public bool Frames => Enabled && Views.Any() && (Fps || FrameTime || LowFps || P95 || GpuBusy || DisplayLatency);
    public bool Network => Enabled && Views.Any() && (Ping || Jitter || Loss);
    public IEnumerable<string> Keys()
    {
        if (!Enabled || !Views.Any()) yield break;
        if (Fps) yield return "GameFPS"; if (FrameTime) yield return "GameFrameTime"; if (LowFps) yield return "GameLow";
        if (P95) yield return "GameP95"; if (GpuBusy) yield return "GameGPU"; if (DisplayLatency) yield return "GameDisplayLatency";
        if (Ping) yield return "GamePing"; if (Jitter) yield return "GameJitter"; if (Loss) yield return "GameLoss";
    }
    public GamingPreferences Only(IReadOnlySet<string> keys) => this with
    {
        Fps = Fps && keys.Contains("GameFPS"), FrameTime = FrameTime && keys.Contains("GameFrameTime"), LowFps = LowFps && keys.Contains("GameLow"),
        P95 = P95 && keys.Contains("GameP95"), GpuBusy = GpuBusy && keys.Contains("GameGPU"), DisplayLatency = DisplayLatency && keys.Contains("GameDisplayLatency"),
        Ping = Ping && keys.Contains("GamePing"), Jitter = Jitter && keys.Contains("GameJitter"), Loss = Loss && keys.Contains("GameLoss")
    };
}

public sealed record GameFrame(string Chain, double FrameTime, double? GpuBusy, double? DisplayLatency);
public sealed record FrameReading(double? Fps = null, double? FrameTime = null, double? LowFps = null, double? P95 = null,
    double? GpuBusy = null, double? DisplayLatency = null, int Frames = 0, string? Chain = null);

// v2 CSV only, by header name. Never runs a command or trusts process-name matching.
public sealed class PresentMonCsv(int processId)
{
    private Dictionary<string, int>? columns;
    public bool HeaderReady => columns is not null;
    public bool Read(string line, out GameFrame? frame)
    {
        frame = null; var row = Split(line); if (row is null) return false;
        if (columns is null)
        {
            if (!row.Contains("ProcessID") || !row.Contains("SwapChainAddress") || !row.Contains("FrameTime")) return false;
            if (row.Distinct(StringComparer.Ordinal).Count() != row.Length) return false;
            columns = row.Select((name, index) => (name,index)).ToDictionary(x=>x.name,x=>x.index,StringComparer.Ordinal); return false;
        }
        if(row.Length!=columns.Count)return false;
        string Field(string key) => columns.TryGetValue(key, out int index) && index < row.Length ? row[index] : "";
        double? Number(string key, bool positive = false) => double.TryParse(Field(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) && value >= (positive ? .001 : 0) && value <= 10000 ? value : null;
        if (!int.TryParse(Field("ProcessID"), NumberStyles.None, CultureInfo.InvariantCulture, out int pid) || pid != processId || Number("FrameTime",true) is not double time) return false;
        string chain = Field("SwapChainAddress");
        if (chain.Length is < 3 or > 18 || !chain.StartsWith("0x",StringComparison.OrdinalIgnoreCase) || !chain[2..].All(Uri.IsHexDigit)) return false;
        frame = new(chain.ToLowerInvariant(),time,Number("GPUBusy"),Number("DisplayLatency")); return true;
    }
    private static string[]? Split(string line)
    {
        if (line.Length is 0 or > 4096) return null;
        var result = new List<string>(); var field = new System.Text.StringBuilder(); bool quoted = false;
        for (int i=0;i<line.Length;i++)
        {
            char c=line[i];
            if(c=='"'){if(quoted && i+1<line.Length && line[i+1]=='"'){field.Append('"');i++;}else quoted=!quoted;}
            else if(c==',' && !quoted){result.Add(field.ToString().Trim());field.Clear();if(result.Count>64)return null;}
            else field.Append(c);
        }
        if(quoted)return null;result.Add(field.ToString().Trim().TrimStart('\uFEFF'));return result.ToArray();
    }
}

// Rolling 10-second window, at most 10,000 frames; choose the busiest fresh swap chain rather than
// summing several render surfaces. 1% low = 1000 / mean of the slowest ceil(N*.01) frame times.
public sealed class FrameWindow
{
    private readonly Queue<(double Time, GameFrame Frame)> frames = new();
    private double lastTime = double.NegativeInfinity;
    public int Count => frames.Count;
    public void Add(GameFrame frame, double now)
    {
        if (!double.IsFinite(now) || now<0 || !double.IsFinite(frame.FrameTime) || frame.FrameTime<=0 || frame.FrameTime>10000) return;
        if(now<lastTime)frames.Clear();lastTime=now;frames.Enqueue((now,frame));Trim(now);
    }
    private void Trim(double now){while(frames.Count>10000 || frames.TryPeek(out var first) && now-first.Time>10)frames.Dequeue();}
    public FrameReading Read(double now)
    {
        if(!double.IsFinite(now) || now<lastTime)return new();Trim(now);
        var chosen=frames.GroupBy(f=>f.Frame.Chain).Where(g=>now-g.Max(f=>f.Time)<=3).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).FirstOrDefault();
        if(chosen is null)return new();var data=chosen.Select(f=>f.Frame).ToArray();if(data.Length<2)return new();
        var times=data.Select(f=>f.FrameTime).Order().ToArray();
        double? Average(Func<GameFrame,double?> select){var values=data.Select(select).Where(v=>v is double n && double.IsFinite(n) && n>=0).Select(v=>v!.Value).ToArray();return values.Length==0?null:values.Average();}
        return new(1000/times.Average(),times.Average(),data.Length>=100?1000/times.TakeLast((int)Math.Ceiling(times.Length*.01)).Average():null,
            data.Length>=20?times[(int)Math.Ceiling(times.Length*.95)-1]:null,Average(f=>f.GpuBusy),Average(f=>f.DisplayLatency),data.Length,chosen.Key);
    }
}

public sealed record LatencyReading(double? Ping = null, double? Jitter = null, double? Loss = null, int Attempts = 0);
public sealed class LatencyWindow
{
    private readonly Queue<double?> replies = new();
    public void Add(double? milliseconds){replies.Enqueue(milliseconds is double n && double.IsFinite(n) && n>=0 && n<=1000?n:null);while(replies.Count>30)replies.Dequeue();}
    public LatencyReading Read()
    {
        var values=replies.ToArray();var deltas=values.Zip(values.Skip(1)).Where(p=>p.First is not null && p.Second is not null).Select(p=>Math.Abs(p.First!.Value-p.Second!.Value)).ToArray();
        return new(values.LastOrDefault(),deltas.Length>0?deltas.Average():null,values.Length>0?values.Count(v=>v is null)*100d/values.Length:null,values.Length);
    }
    public static IPAddress Target(string value)
    {
        if(value.Length>64 || !IPAddress.TryParse(value.Trim(),out var ip))
            throw new ArgumentException("Enter one unicast IPv4 or IPv6 address; hostnames and URLs are not accepted.");
        if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
        if(ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.Broadcast) || ip.IsIPv6Multicast || ip.AddressFamily==AddressFamily.InterNetwork && ip.GetAddressBytes()[0]>=224)
            throw new ArgumentException("Enter one unicast IPv4 or IPv6 address; hostnames and URLs are not accepted.");
        return ip;
    }
}
