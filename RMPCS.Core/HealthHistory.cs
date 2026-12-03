using System.Text.Json;

namespace RMPCS.Core;

// v0.15.6 Check my PC history. Each health check stores one small snapshot (free space per volume, crash counts for the
// previous 7 days and Windows-reported drive counters) in a capped local file; the next check compares against the
// snapshot closest to a week earlier. Only numbers and drive/volume names are kept; nothing leaves the PC.
public sealed record VolumeSnapshot(string Name, long Free, long Total);
public sealed record DriveSnapshot(string Id, string Name, int Health, int? Wear, long? ReadErrors, long? Uncorrected);
public sealed record HealthSnapshot(DateTime AtUtc, IReadOnlyList<VolumeSnapshot> Volumes, IReadOnlyList<DriveSnapshot> Drives, int? SystemCrashes, int? AppCrashes);
public sealed record HealthHistoryState(int Version, IReadOnlyList<HealthSnapshot> Snapshots);

public static class HealthHistory
{
    public const int MaximumSnapshots = 90, KeepDays = 180, WearStep = 5;
    public const long SpaceStep = 5L * 1024 * 1024 * 1024; // free space changes under 5 GB are noise
    public const string TrendsArea = "Since last check";
    public static readonly HealthHistoryState Empty = new(1, []);

    public static HealthSnapshot Snapshot(DateTime nowUtc, IEnumerable<VolumeSpace> volumes, IEnumerable<DriveHealthInfo>? drives, IReadOnlyList<CrashEvent>? crashes) =>
        new(nowUtc, volumes.Where(v => v.Total > 0).Take(26).Select(v => new VolumeSnapshot(StartupInventory.Clean(v.Name, 40), Math.Max(0, v.Free), v.Total)).ToArray(),
            (drives ?? []).Where(d => d.DeviceId.Length > 0).Take(32).Select(d => new DriveSnapshot(StartupInventory.Clean(d.DeviceId, 80), StartupInventory.Clean(d.Name, 80), d.HealthStatus, d.WearPercent, d.ReadErrorsTotal,
                d.ReadErrorsUncorrected is null && d.WriteErrorsUncorrected is null ? null : (d.ReadErrorsUncorrected ?? 0) + (d.WriteErrorsUncorrected ?? 0))).ToArray(),
            crashes?.Count(c => c.Kind is "bluescreen" or "shutdown"), crashes?.Count(c => c.Kind is "crash" or "hang"));

    // One snapshot per local day (the newest wins), at most MaximumSnapshots, none older than KeepDays.
    public static HealthHistoryState Add(HealthHistoryState state, HealthSnapshot snapshot) =>
        new(1, state.Snapshots.Where(s => s.AtUtc.ToLocalTime().Date != snapshot.AtUtc.ToLocalTime().Date && s.AtUtc < snapshot.AtUtc && snapshot.AtUtc - s.AtUtc <= TimeSpan.FromDays(KeepDays))
            .Append(snapshot).OrderBy(s => s.AtUtc).TakeLast(MaximumSnapshots).ToArray());

    // The snapshot to compare with: the newest one at least 6 days older (about a week), else the oldest one at least
    // 20 hours older. Null when there is nothing to compare yet.
    public static HealthSnapshot? Baseline(HealthHistoryState state, DateTime nowUtc)
    {
        var older = state.Snapshots.Where(s => nowUtc - s.AtUtc >= TimeSpan.FromHours(20)).OrderBy(s => s.AtUtc).ToArray();
        return older.LastOrDefault(s => nowUtc - s.AtUtc >= TimeSpan.FromDays(6)) ?? older.FirstOrDefault();
    }

    public static IEnumerable<HealthFinding> Compare(HealthSnapshot? baseline, HealthSnapshot current)
    {
        if (baseline is null) { yield return new(TrendsArea, HealthLevel.Info, "RMPCS saved this check; the next check (a day or more from now) shows what changed."); yield break; }
        string since = $"since {baseline.AtUtc.ToLocalTime():d}";
        bool any = false;
        foreach (var drive in current.Drives)
        {
            var before = baseline.Drives.FirstOrDefault(d => d.Id == drive.Id);
            if (before is null) continue;
            if (drive.Uncorrected > (before.Uncorrected ?? 0) && before.Uncorrected is not null)
            { any = true; yield return new(TrendsArea, HealthLevel.Attention, $"{drive.Name}: uncorrected read/write errors rose from {before.Uncorrected} to {drive.Uncorrected} {since}. Back up important files now.", HealthSummary.DriveWhere); }
            if (drive.Health > before.Health && drive.Health is 1 or 2 && before.Health is 0 or 1)
            { any = true; yield return new(TrendsArea, drive.Health == 2 ? HealthLevel.Attention : HealthLevel.Watch, $"{drive.Name}: Windows health changed from {DriveHealth.StatusName(before.Health)} to {DriveHealth.StatusName(drive.Health)} {since}.", HealthSummary.DriveWhere); }
            if (drive.Wear - before.Wear >= WearStep)
            { any = true; yield return new(TrendsArea, HealthLevel.Watch, $"{drive.Name}: wear rose from {before.Wear}% to {drive.Wear}% {since}; that is faster than usual.", HealthSummary.DriveWhere); }
            if (drive.ReadErrors > before.ReadErrors && before.ReadErrors is not null && !(drive.Uncorrected > (before.Uncorrected ?? 0)))
            { any = true; yield return new(TrendsArea, HealthLevel.Info, $"{drive.Name}: corrected read errors rose from {before.ReadErrors} to {drive.ReadErrors} {since}. Windows recovered them; check again if this keeps rising.", HealthSummary.DriveWhere); }
        }
        foreach (var volume in current.Volumes)
        {
            var before = baseline.Volumes.FirstOrDefault(v => v.Name.Equals(volume.Name, StringComparison.OrdinalIgnoreCase));
            if (before is null || before.Total != volume.Total) continue;
            long change = volume.Free - before.Free;
            if (Math.Abs(change) < SpaceStep) continue;
            any = true;
            yield return change < 0
                ? new(TrendsArea, HealthSummary.LowSpace(volume.Free, volume.Total) ? HealthLevel.Watch : HealthLevel.Info, $"{volume.Name} free space fell by {DiskUsage.Size(-change)} {since} (now {DiskUsage.Size(volume.Free)} free).", HealthSummary.SpaceWhere)
                : new(TrendsArea, HealthLevel.Good, $"{volume.Name} free space grew by {DiskUsage.Size(change)} {since} (now {DiskUsage.Size(volume.Free)} free).");
        }
        if (current.SystemCrashes is int sys && baseline.SystemCrashes is int sysBefore && sys != sysBefore && (sys > 0 || sysBefore > 0))
        { any = true; yield return new(TrendsArea, sys > sysBefore ? HealthLevel.Watch : HealthLevel.Good, $"Blue screens and unexpected shutdowns in the past week: {sys}, compared with {sysBefore} in the week before {baseline.AtUtc.ToLocalTime():d}.", sys > sysBefore ? HealthSummary.CrashWhere : ""); }
        if (current.AppCrashes is int apps && baseline.AppCrashes is int appsBefore && Math.Abs(apps - appsBefore) >= 3)
        { any = true; yield return new(TrendsArea, apps > appsBefore ? HealthLevel.Info : HealthLevel.Good, $"App crashes and hangs in the past week: {apps}, compared with {appsBefore} in the week before {baseline.AtUtc.ToLocalTime():d}.", apps > appsBefore ? HealthSummary.CrashWhere : ""); }
        if (!any) yield return new(TrendsArea, HealthLevel.Good, $"No notable change {since}: drive counters, free space and crash counts are steady.");
    }

    private static readonly JsonSerializerOptions Options = new() { MaxDepth = 8 };
    public static string Format(HealthHistoryState state) => JsonSerializer.Serialize(state, Options);
    public static HealthHistoryState Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 2_000_000) return Empty;
        try
        {
            var state = JsonSerializer.Deserialize<HealthHistoryState>(json, Options);
            if (state is not { Version: 1, Snapshots: not null }) return Empty;
            return new(1, state.Snapshots.Where(s => s is { Volumes: not null, Drives: not null } && s.AtUtc.Kind != DateTimeKind.Local).OrderBy(s => s.AtUtc).TakeLast(MaximumSnapshots).ToArray());
        }
        catch (JsonException) { return Empty; }
    }
}
