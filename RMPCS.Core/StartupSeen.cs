using System.Globalization;

namespace RMPCS.Core;

// v0.15.4 "New" badge for startup entries. RMPCS remembers which entry identities it has listed on each startup
// tab and when it first saw them. The first visit to a tab only records a baseline (nothing is marked new);
// later entries are marked new for NewDays after RMPCS first saw them. Stored as plain text in the user's
// RMPCS app-data folder; it holds only hashed identities and dates.
public static class StartupSeen
{
    public const int NewDays = 14, MaximumEntries = 5000;
    private const string Header = "RMPCS startup-seen 1";

    public sealed record State(IReadOnlyDictionary<string, DateOnly> Baselines, IReadOnlyDictionary<string, DateOnly> FirstSeen);

    public static State Empty { get; } = new(new Dictionary<string, DateOnly>(), new Dictionary<string, DateOnly>());

    public static State Parse(string? text)
    {
        var baselines = new Dictionary<string, DateOnly>(StringComparer.Ordinal); var seen = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        var lines = (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || lines[0] != Header) return Empty;
        foreach (var line in lines.Skip(1).Take(MaximumEntries + 20))
        {
            var parts = line.Split('\t');
            if (parts.Length != 3 || !DateOnly.TryParseExact(parts[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) continue;
            if (parts[0] == "baseline" && parts[1] is "User64" or "Machine64" or "Machine32") baselines[parts[1]] = date;
            else if (parts[0] == "seen" && parts[1].Length == 64 && parts[1].All(char.IsAsciiHexDigit)) seen.TryAdd(parts[1].ToUpperInvariant(), date);
        }
        return new(baselines, seen);
    }

    public static string Format(State state) =>
        string.Join('\n', new[] { Header }
            .Concat(state.Baselines.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b => $"baseline\t{b.Key}\t{b.Value:yyyy-MM-dd}"))
            .Concat(state.FirstSeen.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Take(MaximumEntries).Select(s => $"seen\t{s.Key}\t{s.Value:yyyy-MM-dd}"))) + "\n";

    // Records the entries listed on one tab and returns the ids to badge as new.
    public static (State State, IReadOnlySet<string> New) Update(State state, string scope, IEnumerable<string> ids, DateOnly today)
    {
        var baselines = new Dictionary<string, DateOnly>(state.Baselines, StringComparer.Ordinal);
        var seen = new Dictionary<string, DateOnly>(state.FirstSeen, StringComparer.Ordinal);
        bool firstVisit = !baselines.ContainsKey(scope);
        if (firstVisit) baselines[scope] = today;
        var fresh = new HashSet<string>(StringComparer.Ordinal);
        foreach (string raw in ids)
        {
            if (raw.Length != 64 || !raw.All(char.IsAsciiHexDigit)) continue;
            string id = raw.ToUpperInvariant();
            if (!seen.TryGetValue(id, out var first)) seen[id] = first = today;
            if (!firstVisit && first > baselines[scope] && today.DayNumber - first.DayNumber < NewDays) fresh.Add(raw);
        }
        return (new State(baselines, seen), fresh);
    }

    public static string Summary(int newCount) => newCount == 0 ? "" :
        $" {newCount} {(newCount == 1 ? "entry was" : "entries were")} added in the last {NewDays} days (marked New). New startup entries are often added by app installers; check you recognize {(newCount == 1 ? "it" : "them")}.";
}
