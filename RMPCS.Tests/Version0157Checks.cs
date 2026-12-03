using RMPCS.Core;

// v0.15.7: antivirus, encryption and battery findings, drive optimization history and Wi-Fi details. Pure logic.
internal static class Version0157Checks
{
    internal static void Run(Action<bool, string> check)
    {
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        // Antivirus
        var defenderOn = new DefenderStatus("Normal", true, true, 0, 1, 4294967295, true);
        var defenderProduct = new AntivirusProduct("Windows Defender", 0x061100);
        check(defenderProduct is { Enabled: true, UpToDate: true, IsDefender: true } && new AntivirusProduct("Fixture AV", 0x060100) is { Enabled: false } && new AntivirusProduct("Fixture AV", 0x041010) is { Enabled: true, UpToDate: false }, "Security Center product states are decoded");
        var good = SecurityChecks.Antivirus(defenderOn, [defenderProduct], null).Single();
        check(good is { Level: HealthLevel.Good } && good.Text.Contains("updated today") && good.Text.Contains("last scan yesterday"), "Defender on with fresh definitions is reported as good");
        check(SecurityChecks.Age(4294967295) is null && SecurityChecks.Age(3) == 3, "never-run scans are not read as huge ages");
        check(SecurityChecks.Antivirus(defenderOn with { RealTime = false }, [], null).Single() is { Level: HealthLevel.Attention, Where: SecurityChecks.SecurityWhere }, "Defender off with no other antivirus needs attention");
        check(SecurityChecks.Antivirus(defenderOn with { Mode = "Passive Mode", RealTime = false }, [new("Fixture AV", 0x041000)], null).Single() is { Level: HealthLevel.Good } f && f.Text.Contains("Fixture AV") && f.Text.Contains("standing by"), "another active antivirus with Defender passive is good");
        check(SecurityChecks.Antivirus(null, [new("Fixture AV", 0x041010)], null).Single() is { Level: HealthLevel.Watch }, "another antivirus with out-of-date protection is worth watching");
        check(SecurityChecks.Antivirus(defenderOn with { SignatureAgeDays = 12 }, [], null).Single() is { Level: HealthLevel.Watch } s && s.Text.Contains("12 days"), "old definitions are worth watching");
        check(SecurityChecks.Antivirus(defenderOn with { QuickScanAgeDays = 4294967295 }, [], null).Single() is { Level: HealthLevel.Info } n && n.Text.Contains("no recorded scan"), "a missing scan is mentioned without alarm");
        check(SecurityChecks.Antivirus(defenderOn with { TamperProtected = false }, [], null).Single().Text.Contains("Tamper Protection"), "Tamper Protection off is pointed out");
        check(SecurityChecks.Antivirus(null, [], "access denied").Single() is { Level: HealthLevel.Info } u && u.Text.Contains("access denied"), "unreadable status is explained");

        // Encryption
        string Enc(int protection, int conversion) => SecurityChecks.Encryption([new("C:", protection, conversion), new("D:", 0, 0)], @"C:\", null).Single().Text;
        check(SecurityChecks.Encryption([new("C:", 1, 1)], @"C:\", null).Single().Level == HealthLevel.Good && Enc(1, 1).Contains("encrypted and protected"), "an encrypted, protected Windows drive is good");
        check(SecurityChecks.Encryption([new("C:", 0, 1)], @"C:\", null).Single().Level == HealthLevel.Watch && Enc(0, 1).Contains("suspended"), "suspended protection is worth watching");
        check(Enc(0, 0).Contains("isn't encrypted") && SecurityChecks.Encryption([new("C:", 0, 0)], @"C:\", null).Single().Level == HealthLevel.Info, "an unencrypted drive is informational");
        check(SecurityChecks.Encryption([], @"C:\", null).Single().Text.Contains("doesn't offer") && SecurityChecks.Encryption(null, @"C:\", "denied").Single().Text.Contains("denied"), "missing encryption support and read errors are explained");

        // Battery
        check(!SecurityChecks.Battery([]).Any() && !SecurityChecks.Battery(null).Any(), "desktops get no battery line");
        check(SecurityChecks.Battery([new(50000, 48000, 120)]).Single() is { Level: HealthLevel.Good } b && b.Text.Contains("96%") && b.Text.Contains("120 charge cycles"), "a healthy battery is reported with its cycles");
        check(SecurityChecks.Battery([new(50000, 35000, null)]).Single().Level == HealthLevel.Info && SecurityChecks.Battery([new(50000, 25000, null)]).Single().Level == HealthLevel.Watch, "battery wear raises its level as capacity falls");
        check(!SecurityChecks.Battery([new(0, 25000, null)]).Any(), "unreported capacities are skipped");

        // Optimization history
        check(OptimizationHistory.Parse(now, ["retrim", "4TB-SSD-GAMES (E:)"]) is { Operation: "retrim" } && OptimizationHistory.Parse(now, ["x"]) is null && OptimizationHistory.Parse(now, ["", "C:"]) is null, "optimizer events are read from their first two values");
        check(OptimizationHistory.Drive("4TB-SSD-GAMES (E:)") == "E:" && OptimizationHistory.Label("4TB-SSD-GAMES (E:)") == "4TB-SSD-GAMES" && OptimizationHistory.Drive("Recovery") == "Recovery", "drive letters and labels are told apart");
        check(OptimizationHistory.OperationName("retrim") == "Trim" && OptimizationHistory.OperationName("defragmentation") == "Defragmentation" && OptimizationHistory.OperationName("fixture op") == "Fixture op", "operations read plainly");
        var records = new[] { new OptimizationRecord(now.AddDays(-3), "retrim", "Games (E:)"), new OptimizationRecord(now.AddDays(-10), "retrim", "Games (E:)"), new OptimizationRecord(now.AddDays(-3), "defragmentation", "Games (E:)"), new OptimizationRecord(now.AddDays(-1), "retrim", "Windows (C:)") };
        string summary = OptimizationHistory.Summary(records, now);
        check(summary.Contains("4 completed optimizations") && summary.Contains("C: (Windows): Trim yesterday") && summary.Contains("E: (Games): Trim 3 days ago") && summary.Contains("no need to optimize"), "the latest operation per drive is listed and a running schedule is recognised");
        check(OptimizationHistory.Summary([new(now.AddDays(-50), "retrim", "Old (G:)")], now).Contains("G: hasn't been optimized in over 35 days"), "drives not optimized for over 35 days are pointed out");
        check(OptimizationHistory.Summary([], now).Contains("hasn't recorded"), "an empty log is explained");

        // Wi-Fi
        check(WifiReport.Band(6, 7) == "2.4 GHz" && WifiReport.Band(36, 8) == "5 GHz" && WifiReport.Band(37, 11) == "5 GHz or 6 GHz" && WifiReport.Band(null, 8) == "unknown band", "bands are named honestly");
        check(WifiReport.Standard(11) == "Wi-Fi 7 (802.11be)" && WifiReport.Standard(8) == "Wi-Fi 5 (802.11ac)" && WifiReport.Standard(99) == "unknown standard", "Wi-Fi standards read naturally");
        string weak = WifiReport.Describe([new("Fixture Wi-Fi", true, 30, -80, 144, 72, 6, 7, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), "1.2")], now);
        check(weak.Contains("Signal 30% (-80 dBm)") && weak.Contains("144 Mbps down / 72 Mbps up") && weak.Contains("Weak signal") && weak.Contains("2.4 GHz, which reaches farther") && weak.Contains("driver is from 2020"), "weak 2.4 GHz links on old drivers get plain advice");
        string strong = WifiReport.Describe([new("Fixture Wi-Fi", true, 90, -45, 2400, 2400, 36, 8, now.AddDays(-30), null)], now);
        check(!strong.Contains("Weak") && !strong.Contains("2.4 GHz") && !strong.Contains("driver is from"), "a strong recent 5 GHz link gets no warnings");
        check(WifiReport.Describe([new("Fixture Wi-Fi", true, null, null, null, null, null, null, null, null, "Windows withholds connection details")], now).Contains("withholds") && WifiReport.Describe([], now).Contains("No Wi-Fi adapter"), "withheld details and wired-only PCs are explained");
    }
}
