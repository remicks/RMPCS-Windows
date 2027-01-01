using System.Text.Json;

namespace RMPCS.Core;

// v0.15.5: remembers the desktop apps listed on Installed apps so RMPCS can notice apps removed outside it
// (Settings, another uninstaller) and offer the same exact-name leftover review. Only complete reads update the
// list; Store (packaged) apps are not tracked because they don't leave folders RMPCS reviews. Removed apps stay
// offered for RemovedDays.
public static class InstalledAppMemory
{
    public const int RemovedDays = 30, MaximumApps = 5000;
    public sealed record Remembered(string Identity, string Name, string Publisher, string Scope, string Source, string Location);
    public sealed record Removed(Remembered App, DateTime RemovedUtc);
    public sealed record State(int Version, IReadOnlyList<Remembered> Apps, IReadOnlyList<Removed> RemovedApps);
    public static State Empty { get; } = new(1, [], []);

    public static State Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Empty;
        try
        {
            var state = JsonSerializer.Deserialize<State>(json);
            if (state is not { Version: 1, Apps: not null, RemovedApps: not null }) return Empty;
            return new(1, state.Apps.Where(Valid).Take(MaximumApps).ToArray(), state.RemovedApps.Where(r => r?.App is not null && Valid(r.App)).Take(MaximumApps).ToArray());
        }
        catch (JsonException) { return Empty; }
    }

    public static string Format(State state) => JsonSerializer.Serialize(state);

    private static bool Valid(Remembered? app) => app is { Identity.Length: > 0 and <= 600, Name.Length: > 0 and <= 300 } && app.Publisher is not null && app.Scope is not null && app.Source is not null && app.Location is not null;

    public static bool Tracked(InstalledApp app) => !app.Source.StartsWith("Packaged", StringComparison.Ordinal) && !UninstallCommand.IsRmpcs(app);

    public static string BaseName(string name) => LeftoverScan.NameVariants(name).LastOrDefault() ?? name.Trim();

    public static InstalledApp ToApp(Remembered app) => new(app.Name, "", app.Publisher, app.Scope, app.Source, app.Location, null, app.Identity);

    // complete: the read covered every location without limits. Returns the new state and apps newly found removed.
    public static bool Complete(int skipped, int unreadableLocations, bool limited) =>
        skipped == 0 && unreadableLocations == 0 && !limited;
    public static bool CanReviewLeftovers(InstalledApp removed, IReadOnlyList<InstalledApp> inventory, bool complete) =>
        complete && !inventory.Any(a => a.Identity.Equals(removed.Identity, StringComparison.OrdinalIgnoreCase) ||
            (BaseName(a.Name).Equals(BaseName(removed.Name),StringComparison.OrdinalIgnoreCase) &&
             a.Publisher.Trim().Equals(removed.Publisher.Trim(),StringComparison.OrdinalIgnoreCase)));
    public static (State State, IReadOnlyList<Removed> NewlyRemoved) Update(State previous, IReadOnlyList<InstalledApp> current, bool complete, DateTime nowUtc)
    {
        var present = current.Where(Tracked).Select(a => new Remembered(a.Identity, StartupInventory.Clean(a.Name, 300), StartupInventory.Clean(a.Publisher, 300), a.Scope, a.Source, a.Location)).Take(MaximumApps).ToArray();
        var ids = new HashSet<string>(current.Select(a => a.Identity), StringComparer.Ordinal);
        var keep = previous.RemovedApps.Where(r => nowUtc - r.RemovedUtc <= TimeSpan.FromDays(RemovedDays) && !ids.Contains(r.App.Identity)).ToList();
        if (!complete) return (new(1, previous.Apps, keep), []);
        // An upgrade can re-register an app under a new key; the same base name and publisher means it is still installed.
        var installed = new HashSet<string>(current.Select(a => BaseName(a.Name) + "|" + a.Publisher.Trim()), StringComparer.OrdinalIgnoreCase);
        var fresh = previous.Apps.Where(a => !ids.Contains(a.Identity) && !installed.Contains(BaseName(a.Name) + "|" + a.Publisher.Trim()) && !keep.Any(k => k.App.Identity == a.Identity)).Select(a => new Removed(a, nowUtc)).ToArray();
        keep.AddRange(fresh);
        return (new(1, present, keep.OrderByDescending(r => r.RemovedUtc).Take(MaximumApps).ToArray()), fresh);
    }
}
