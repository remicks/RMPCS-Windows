using System.Text.Json;
using System.Text.Json.Serialization;

namespace RMPCS.Core;

// Local-only, two-metric wire format. No source identifiers, custom labels, device names,
// paths, or raw provider data cross the boundary.
public sealed record TemperatureFeedReading(
    [property:JsonPropertyName("label")] string Label,
    [property:JsonPropertyName("celsius")] double Celsius,
    [property:JsonPropertyName("sampleUnixMs")] long SampleUnixMs);
public sealed record TemperatureFeedSnapshot(
    [property:JsonPropertyName("schema")] int Schema,
    [property:JsonPropertyName("instance")] string Instance,
    [property:JsonPropertyName("sequence")] long Sequence,
    [property:JsonPropertyName("publishedUnixMs")] long PublishedUnixMs,
    [property:JsonPropertyName("cpu")] TemperatureFeedReading? Cpu,
    [property:JsonPropertyName("gpu")] TemperatureFeedReading? Gpu);
public sealed record CachedTemperature(double? Celsius,long MeasuredUnixMs,TemperatureSource ObservedSource);

public static class TemperatureFeedPolicy
{
    public const int MaximumBytes=4096;
    public const long FreshnessMs=15000;
    public static string Label(TemperatureSource source)
    {
        // In-app names have "hardware / sensor"; WMI names are sensor names.
        // Only known exact sensor labels can assert semantics. Unknown or custom
        // names do not get interpolated into the wire format.
        string name=source.Name;
        int separator=name.LastIndexOf(" / ",StringComparison.Ordinal);
        if(separator>=0)name=name[(separator+3)..];
        name=name.Trim().ToLowerInvariant();
        return source.Category switch
        {
            "CPU" when name is "cpu package" or "package" => "CPU Package",
            "CPU" when name is "core (tctl/tdie)" or "cpu (tctl/tdie)" or "tctl/tdie" or "cpu tctl/tdie" => "CPU Tctl/Tdie",
            "CPU" => "CPU Selected Sensor",
            "GPU" when name is "gpu edge" or "edge" => "GPU Edge",
            "GPU" when name is "gpu core" or "core" => "GPU Core",
            "GPU" when name is "gpu hotspot" or "gpu hot spot" or "hot spot" or "hotspot" or "gpu junction" or "junction" => "GPU Hotspot",
            _ => "GPU Selected Sensor"
        };
    }
    public static (TemperatureFeedReading? Cpu,TemperatureFeedReading? Gpu) Select(
        TemperaturePreferences options,IReadOnlyDictionary<string,CachedTemperature> existingCache,long now)
    {
        if(!options.ShareTemperatures || !options.Enabled || !options.Views.Any() || now<=0)return (null,null);
        var selected=options.Selected();
        TemperatureFeedReading? One(string category)
        {
            // Never pick between two sources, and never fall back to a different
            // category or query a missing source.
            var matches=selected.Where(s=>s.Category==category).ToArray();
            if(matches.Length!=1 || !existingCache.TryGetValue(matches[0].Key,out var sample) ||
               sample.ObservedSource.Provider!=matches[0].Provider || sample.ObservedSource.Category!=category || sample.ObservedSource.Key!=matches[0].Key ||
               sample.Celsius is not double degrees || !double.IsFinite(degrees) ||
               degrees is < -50 or > 200 || Math.Abs(degrees)<.01 ||
               sample.MeasuredUnixMs<=0 || sample.MeasuredUnixMs>now ||
               now-sample.MeasuredUnixMs>FreshnessMs)return null;
            return new(Label(sample.ObservedSource),degrees,sample.MeasuredUnixMs);
        }
        return (One("CPU"),One("GPU"));
    }
    // Startup may remove only a recognized, expired prior snapshot. Fresh
    // data can belong to another still-running session of the same account.
    public static bool ExpiredPreviousSnapshot(ReadOnlyMemory<byte> bytes,long now)
    {
        if(bytes.Length is <=0 or >MaximumBytes || now<=0)return false;
        try
        {
            using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=4});
            var root=doc.RootElement;
            static bool Fields(JsonElement value,params string[] names) =>
                value.ValueKind==JsonValueKind.Object && value.EnumerateObject().Select(p=>p.Name).Order(StringComparer.Ordinal)
                    .SequenceEqual(names.Order(StringComparer.Ordinal),StringComparer.Ordinal);
            if(!Fields(root,"schema","instance","sequence","publishedUnixMs","cpu","gpu") ||
               !root.GetProperty("schema").TryGetInt32(out int schema)||schema!=1 ||
               root.GetProperty("instance").GetString() is not string id || id.Length!=32 ||
               !id.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f') ||
               !root.GetProperty("sequence").TryGetInt64(out long sequence)||sequence<=0 ||
               !root.GetProperty("publishedUnixMs").TryGetInt64(out long published)||published<=0||published>now||now-published<=FreshnessMs)
                return false;
            bool Expired(string key,string[] labels)
            {
                var metric=root.GetProperty(key);
                if(metric.ValueKind==JsonValueKind.Null)return true;
                return Fields(metric,"label","celsius","sampleUnixMs") &&
                    metric.GetProperty("label").GetString() is string label && labels.Contains(label,StringComparer.Ordinal) &&
                    metric.GetProperty("celsius").TryGetDouble(out double c) && double.IsFinite(c) && c is >= -50 and <= 200 && Math.Abs(c)>=.01 &&
                    metric.GetProperty("sampleUnixMs").TryGetInt64(out long sample) && sample>0 && sample<=published && now-sample>FreshnessMs;
            }
            return Expired("cpu",["CPU Package","CPU Tctl/Tdie","CPU Selected Sensor"]) &&
                   Expired("gpu",["GPU Edge","GPU Core","GPU Hotspot","GPU Selected Sensor"]);
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or FormatException or ArgumentException){return false;}
    }
    public static byte[] Serialize(TemperatureFeedSnapshot snapshot)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(snapshot);
        if(bytes.Length>MaximumBytes)throw new InvalidOperationException("Temperature feed exceeds fixed size.");
        return bytes;
    }
}

// Pure publishing state; caller supplies fixed-path protected writer. Refreshing
// a display tick cannot trigger another hardware query through this object.
public sealed class TemperatureFeedPublisher(Action<TemperatureFeedSnapshot> writer)
{
    private readonly string instance=Guid.NewGuid().ToString("N");
    private long sequence, lastAttempt;
    private bool enabled, published, possiblyStoredValues, hasAttempt;
    private TemperatureFeedReading? cpu,gpu;
    public void Observe(TemperaturePreferences options,IReadOnlyDictionary<string,CachedTemperature> cache,long unixMs,long monotonicMs)
    {
        if(!options.ShareTemperatures || !options.Enabled || !options.Views.Any()) { Invalidate(unixMs,monotonicMs); return; }
        enabled=true;
        var pair=TemperatureFeedPolicy.Select(options,cache,unixMs);
        if(published && cpu==pair.Cpu && gpu==pair.Gpu)return;
        TryPublish(pair.Cpu,pair.Gpu,unixMs,monotonicMs,false);
    }
    public void Invalidate(long unixMs,long monotonicMs)
    {
        bool transition=enabled;
        enabled=false;published=false;cpu=null;gpu=null;
        if(!possiblyStoredValues)return;
        // Immediately attempt the first clear. If an ordinary reader has
        // temporarily blocked replacement, retry on existing display/lifecycle
        // calls at most once per second, with no new timer or background writer.
        TryPublish(null,null,unixMs,monotonicMs,transition);
        cpu=null;gpu=null;published=false;
    }
    private void TryPublish(TemperatureFeedReading? nextCpu,TemperatureFeedReading? nextGpu,long unixMs,long monotonicMs,bool force)
    {
        if(unixMs<=0 || sequence==long.MaxValue)return;
        if(!force && hasAttempt && monotonicMs-lastAttempt<1000)return;
        lastAttempt=monotonicMs;hasAttempt=true;
        // A writer may throw after replacing the file. Retain the uncertainty
        // until a successful null replacement, even after a failed first write.
        bool containsValues=nextCpu is not null||nextGpu is not null;
        if(containsValues)possiblyStoredValues=true;
        try
        {
            // Consume sequence on every attempt: after an uncertain replacement,
            // a reader might already have seen that sequence on disk.
            sequence++;
            writer(new(1,instance,sequence,unixMs,nextCpu,nextGpu));
            cpu=nextCpu;gpu=nextGpu;published=true;possiblyStoredValues=containsValues;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException or NotSupportedException)
        {
            // The writer may have failed after replacement: do not treat the
            // last successful pair as proof of the current on-disk snapshot.
            published=false;
            // Keep the pending clear flag but never stale readings in memory
            // during invalidation. If sampling stops, consumers expire the
            // last snapshot; the next eligible startup can remove it.
        }
    }
}
