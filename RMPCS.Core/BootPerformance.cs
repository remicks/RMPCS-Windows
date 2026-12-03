using System.Xml;
using System.Xml.Linq;

namespace RMPCS.Core;

// v0.15.5 sign-in impact, read-only, from Windows' own Diagnostics-Performance log. Event 100 records how long
// each start took (main boot path and the post-boot period while startup apps load); events 101-103 and 109
// name apps, drivers, services and devices Windows measured as slowing a start. RMPCS only reads these.
public sealed record BootRecord(DateTime AtUtc, long TotalMs, long MainPathMs, long PostBootMs, int StartupApps);
public sealed record SlowItem(DateTime AtUtc, string Kind, string Name, string FriendlyName, long TotalMs, long DegradationMs);
public sealed record SlowSummary(string Kind, string Name, string FriendlyName, int Times, long AverageDegradationMs, DateTime LastUtc, bool InStartupList)
{
    public string Display => FriendlyName.Length > 0 && !FriendlyName.Equals(Name, StringComparison.OrdinalIgnoreCase) ? $"{FriendlyName} ({Name})" : Name;
    public string Delay => BootPerformance.Seconds(AverageDegradationMs);
    public string Last => LastUtc.ToLocalTime().ToString("d");
    public string Note => InStartupList ? "In your startup list" : "";
}

public static class BootPerformance
{
    public const string Channel = "Microsoft-Windows-Diagnostics-Performance/Operational";
    public const string Filter = "EventID=100 or EventID=101 or EventID=102 or EventID=103 or EventID=109";
    public const int StaleDays = 30, MaximumEvents = 400; // newest records, whatever their age
    private const long Plausible = 60L * 60 * 1000; // ignore values over an hour (sleep/hibernate artefacts)

    public static IReadOnlyDictionary<string, string> Data(string xml)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var document = XDocument.Load(XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }));
            foreach (var data in document.Descendants().Where(e => e.Name.LocalName == "Data"))
                if (data.Attribute("Name")?.Value is { Length: > 0 } name) values.TryAdd(name, data.Value);
        }
        catch (XmlException) { }
        return values;
    }

    // Returns a BootRecord, a SlowItem, or null for events RMPCS doesn't use or can't read.
    public static object? Parse(int id, DateTime atUtc, IReadOnlyDictionary<string, string> data)
    {
        long Number(string name) => data.TryGetValue(name, out var v) && long.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long n) && n is >= 0 and <= Plausible ? n : -1;
        string Text(string name) => data.TryGetValue(name, out var v) ? StartupInventory.Clean(v, 120) : "";
        if (id == 100)
        {
            long total = Number("BootTime"); if (total <= 0) return null;
            long startupApps = Number("BootNumStartupApps");
            return new BootRecord(atUtc, total, Math.Max(0, Number("MainPathBootTime")), Math.Max(0, Number("BootPostBootTime")), startupApps is >= 0 and <= 10000 ? (int)startupApps : 0);
        }
        string kind = id switch { 101 => "App", 102 => "Driver", 103 => "Service", 109 => "Device", _ => "" };
        if (kind.Length == 0) return null;
        string name = Text("Name"); long degradation = Number("DegradationTime");
        if (name.Length == 0 || degradation < 0) return null;
        return new SlowItem(atUtc, kind, name, Text("FriendlyName"), Math.Max(0, Number("TotalTime")), degradation);
    }

    // startupPrograms: executable file names of current startup entries, to point out which flagged apps start with Windows.
    public static IReadOnlyList<SlowSummary> Group(IEnumerable<SlowItem> items, IEnumerable<string> startupPrograms)
    {
        var startup = new HashSet<string>(startupPrograms.Where(p => p.Length > 0), StringComparer.OrdinalIgnoreCase);
        return items.GroupBy(i => (i.Kind, Name: i.Name.ToLowerInvariant()))
            .Select(g => { var last = g.MaxBy(i => i.AtUtc)!; return new SlowSummary(g.Key.Kind, last.Name, last.FriendlyName, g.Count(), (long)g.Average(i => i.DegradationMs), last.AtUtc, g.Key.Kind == "App" && startup.Contains(Path.GetFileName(last.Name))); })
            .OrderByDescending(s => s.Times * s.AverageDegradationMs).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static string Summary(IReadOnlyList<BootRecord> boots, IReadOnlyList<SlowSummary> slow, DateTime nowUtc)
    {
        if (boots.Count == 0) return "Windows hasn't recorded any start timings on this PC. The log fills in after full restarts; Fast Startup and sleep don't always add entries.";
        var recent = boots.OrderByDescending(b => b.AtUtc).Take(10).ToArray();
        long Median(IEnumerable<long> values) { var v = values.Order().ToArray(); return v.Length == 0 ? 0 : v[v.Length / 2]; }
        var latest = recent[0];
        var oldest = boots.Min(b => b.AtUtc);
        string text = $"Windows recorded {boots.Count} start{(boots.Count == 1 ? "" : "s")} between {oldest.ToLocalTime():d} and {latest.AtUtc.ToLocalTime():d}."
            + (nowUtc - latest.AtUtc > TimeSpan.FromDays(StaleDays) ? $" Windows hasn't recorded a start since {latest.AtUtc.ToLocalTime():d}, so these timings may be out of date." : "")
            + $" Typical start (last 10): {Seconds(Median(recent.Select(b => b.TotalMs)))} "
            + $"({Seconds(Median(recent.Select(b => b.MainPathMs)))} to the desktop, then {Seconds(Median(recent.Select(b => b.PostBootMs)))} while sign-in and startup apps settle). "
            + $"Latest ({latest.AtUtc.ToLocalTime():g}): {Seconds(latest.TotalMs)}" + (latest.StartupApps > 0 ? $" with {latest.StartupApps} startup apps." : ".");
        int flagged = slow.Count(s => s.InStartupList);
        text += slow.Count == 0 ? " Windows didn't flag any app, driver or service as slowing a start." :
            $" Windows flagged {slow.Count} item{(slow.Count == 1 ? "" : "s")} as slowing a start" + (flagged > 0 ? $"; {flagged} {(flagged == 1 ? "is" : "are")} in your startup list and could be delayed or turned off." : ".");
        return text + " Timings vary with updates and restarts; compare several starts before changing anything.";
    }

    public static string Seconds(long ms) => ms >= 10_000 ? $"{ms / 1000d:N0} s" : $"{ms / 1000d:N1} s";
}
