namespace RMPCS.Core;

// v0.15.7 read-only Check my PC additions: antivirus (Microsoft Defender and Windows Security Center), drive
// encryption of the Windows drive, and battery wear on laptops. RMPCS only reads these; it never changes protection.
public sealed record DefenderStatus(string Mode, bool? Antivirus, bool? RealTime, long? SignatureAgeDays, long? QuickScanAgeDays, long? FullScanAgeDays, bool? TamperProtected);
public sealed record AntivirusProduct(string Name, int State)
{
    // Windows Security Center productState: the middle byte says on (0x10/0x11) or off, the low byte up to date (0x00) or not.
    public bool Enabled => ((State >> 8) & 0xFF) is 0x10 or 0x11;
    public bool UpToDate => (State & 0xFF) == 0;
    public bool IsDefender => Name.Contains("Defender", StringComparison.OrdinalIgnoreCase);
}
public sealed record VolumeEncryption(string Drive, int Protection, int Conversion);
public sealed record BatteryHealth(long DesignMWh, long FullMWh, int? Cycles)
{
    public int? HealthPercent => DesignMWh > 0 && FullMWh > 0 ? (int)Math.Clamp(Math.Round(100d * FullMWh / DesignMWh), 0, 150) : null;
}

public static class SecurityChecks
{
    public const string SecurityWhere = "Windows Security > Virus & threat protection";
    public const string EncryptionWhere = "Settings > Privacy & security > Device encryption, or BitLocker";
    public const string BatteryWhere = "Settings > System > Power & battery";
    public const int SignatureDays = 7, ScanDays = 30;
    private const string Area = "Protection";

    // Ages Windows reports as 0xFFFFFFFF ("never") or other impossible values become null.
    public static long? Age(long? days) => days is >= 0 and < 36500 ? days : null;

    public static IEnumerable<HealthFinding> Antivirus(DefenderStatus? defender, IReadOnlyList<AntivirusProduct>? products, string? error)
    {
        var other = (products ?? []).Where(p => !p.IsDefender && p.Enabled).ToArray();
        bool defenderActive = defender is { RealTime: true, Antivirus: not false } && !defender.Mode.Contains("Passive", StringComparison.OrdinalIgnoreCase);
        if (other.Length > 0 && !defenderActive)
        {
            var stale = other.FirstOrDefault(p => !p.UpToDate);
            yield return stale is null
                ? new(Area, HealthLevel.Good, $"Protected by {Clean(other[0].Name)}" + (defender is null ? "." : "; Microsoft Defender is standing by."))
                : new(Area, HealthLevel.Watch, $"{Clean(stale.Name)} reports out-of-date protection. Open it and let it update.", SecurityWhere);
            yield break;
        }
        if (defender is null)
        {
            yield return new(Area, HealthLevel.Info, "Antivirus status could not be read" + (string.IsNullOrWhiteSpace(error) ? "." : $" ({StartupInventory.Clean(error, 120)})."), SecurityWhere);
            yield break;
        }
        if (defender.RealTime != true || defender.Antivirus == false)
        {
            yield return new(Area, HealthLevel.Attention, "Microsoft Defender real-time protection is off and no other antivirus is active. Turn it back on in Windows Security.", SecurityWhere);
            yield break;
        }
        bool flagged = false;
        if (Age(defender.SignatureAgeDays) is long signatures && signatures > SignatureDays)
        { flagged = true; yield return new(Area, HealthLevel.Watch, $"Microsoft Defender's definitions are {signatures} days old. Check for updates in Windows Security.", SecurityWhere); }
        long? lastScan = new[] { Age(defender.QuickScanAgeDays), Age(defender.FullScanAgeDays) }.Where(a => a is not null).Min();
        if (lastScan is null || lastScan > ScanDays)
        { flagged = true; yield return new(Area, HealthLevel.Info, (lastScan is null ? "Microsoft Defender has no recorded scan." : $"Microsoft Defender's last scan was {lastScan} days ago.") + " Windows usually scans while the PC is idle; you can run a quick scan in Windows Security.", SecurityWhere); }
        if (defender.TamperProtected == false)
        { flagged = true; yield return new(Area, HealthLevel.Info, "Tamper Protection is off, so other programs can change Defender's settings. Windows recommends turning it on.", SecurityWhere); }
        if (!flagged)
            yield return new(Area, HealthLevel.Good, "Microsoft Defender real-time protection is on" + (Age(defender.SignatureAgeDays) is long age ? $"; definitions updated {Days(age)}" : "") + (lastScan is long scan ? $"; last scan {Days(scan)}." : "."));
    }

    // conversion: 0 decrypted, 1 encrypted, 2 encrypting, 3 decrypting, 4 encryption paused, 5 decryption paused; protection: 0 off, 1 on.
    public static IEnumerable<HealthFinding> Encryption(IReadOnlyList<VolumeEncryption>? volumes, string systemDrive, string? error)
    {
        if (volumes is null) { yield return new(Area, HealthLevel.Info, "Drive encryption status could not be read" + (string.IsNullOrWhiteSpace(error) ? "." : $" ({StartupInventory.Clean(error, 120)})."), EncryptionWhere); yield break; }
        string drive = systemDrive.TrimEnd('\\');
        var system = volumes.FirstOrDefault(v => v.Drive.TrimEnd('\\').Equals(drive, StringComparison.OrdinalIgnoreCase));
        if (system is null) { yield return new(Area, HealthLevel.Info, "Windows doesn't offer drive encryption for this PC or edition, so files on it could be read if the drive were removed."); yield break; }
        yield return (system.Conversion, system.Protection) switch
        {
            (1, 1) => new(Area, HealthLevel.Good, $"{drive} is encrypted and protected."),
            (1, _) => new(Area, HealthLevel.Watch, $"{drive} is encrypted, but protection is suspended (common during firmware or Windows updates). It normally resumes after a restart; if not, resume it in BitLocker settings.", EncryptionWhere),
            (2, _) => new(Area, HealthLevel.Info, $"{drive} is being encrypted. Keep the PC on until it finishes.", EncryptionWhere),
            (3 or 5, _) => new(Area, HealthLevel.Info, $"{drive} is being decrypted or decryption is paused.", EncryptionWhere),
            (4, _) => new(Area, HealthLevel.Watch, $"Encryption of {drive} is paused before it finished.", EncryptionWhere),
            _ => new(Area, HealthLevel.Info, $"{drive} isn't encrypted. If the PC is lost or stolen, its files can be read by removing the drive. Device encryption or BitLocker can protect it (keep the recovery key safe).", EncryptionWhere),
        };
    }

    public static IEnumerable<HealthFinding> Battery(IReadOnlyList<BatteryHealth>? batteries)
    {
        foreach (var battery in batteries ?? [])
        {
            if (battery.HealthPercent is not int health) continue;
            string cycles = battery.Cycles is > 0 ? $" after {battery.Cycles} charge cycles" : "";
            yield return health switch
            {
                < 60 => new("Battery", HealthLevel.Watch, $"The battery holds about {health}% of its original charge{cycles}. Expect much shorter battery life; a replacement would restore it.", BatteryWhere),
                < 80 => new("Battery", HealthLevel.Info, $"The battery holds about {health}% of its original charge{cycles}, which is normal wear for an older battery.", BatteryWhere),
                _ => new("Battery", HealthLevel.Good, $"The battery holds about {Math.Min(100, health)}% of its original charge{cycles}."),
            };
        }
    }

    private static string Days(long days) => days switch { 0 => "today", 1 => "yesterday", _ => $"{days} days ago" };
    private static string Clean(string name) => StartupInventory.Clean(name, 60) is { Length: > 0 } n ? n : "another antivirus";
}
