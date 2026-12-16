using RMPCS.Core;

// v0.14.19: uninstall and WinGet update launch plans. Pure planning and parsing only; nothing is started.
internal static class AppActionChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string sys = @"C:\Windows\System32";
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"C:\Program Files\Fixture App\unins000.exe", @"C:\Program Files\Fixture App\Uninstall Fixture.exe",
            @"C:\Program Files\Fixture\uninst.exe", @"C:\Windows\System32\rundll32.exe", @"C:\Windows\System32\cmd.exe"
        };
        bool Exists(string path) => existing.Contains(path);
        InstalledApp App(string name = "Fixture App", string source = "Desktop / 64-bit registry") => new(name, "1.0", "Fixture", "All users", source, "", null, "LocalMachine/Registry64/fixture");
        UninstallEntry Entry(string command, bool msi = false, string key = "fixture", bool noRemove = false) => new(key, command, msi, noRemove);
        (LaunchPlan? Plan, string? Problem) P(string command, bool msi = false, string key = "fixture", InstalledApp? app = null, bool noRemove = false) =>
            UninstallCommand.Plan(app ?? App(), Entry(command, msi, key, noRemove), sys, Exists);

        const string product = "{12345678-ABCD-4ABC-8ABC-123456789ABC}";
        var msiPlan = P(@"MsiExec.exe /I{12345678-abcd-4abc-8abc-123456789abc}", msi: true, key: product.ToLowerInvariant()).Plan;
        check(msiPlan is { File: @"C:\Windows\System32\msiexec.exe", Arguments: "/x " + product }, "Windows Installer apps use System32 msiexec /x with the normalized product code, not the registered text");
        check(P(@"MsiExec.exe /I{12345678-ABCD-4ABC-8ABC-123456789ABC}").Plan is { Arguments: "/x " + product, File: @"C:\Windows\System32\msiexec.exe" }, "a registered msiexec /I command is converted to a full-interface uninstall");
        check(P("msiexec /x {12345678-ABCD-4ABC-8ABC-123456789ABC} /qn").Plan is null, "msiexec commands with extra (silent) options are refused");
        check(!msiPlan!.Arguments.Contains("/q", StringComparison.OrdinalIgnoreCase), "MSI uninstalls never add quiet switches");

        var quoted = P("\"C:\\Program Files\\Fixture App\\unins000.exe\" /LOG").Plan;
        check(quoted is { File: @"C:\Program Files\Fixture App\unins000.exe", Arguments: "/LOG", Folder: @"C:\Program Files\Fixture App" }, "quoted uninstallers keep their registered arguments and run from their own folder");
        check(P(@"C:\Program Files\Fixture App\Uninstall Fixture.exe").Plan?.File == @"C:\Program Files\Fixture App\Uninstall Fixture.exe", "unquoted paths with spaces resolve to the existing .exe");
        check(P(@"C:\Program Files\Fixture\uninst.exe _?=C:\Program Files\Fixture").Plan is { File: @"C:\Program Files\Fixture\uninst.exe", Arguments: @"_?=C:\Program Files\Fixture" }, "unquoted commands split after the shortest existing .exe prefix");
        check(quoted!.Display == "\"C:\\Program Files\\Fixture App\\unins000.exe\" /LOG", "the confirmation shows the exact quoted command");

        foreach (var silent in new[] { "/S", "/SILENT", "/VERYSILENT", "/quiet", "--silent", "/qn", "-q" })
            check(P($"\"C:\\Program Files\\Fixture App\\unins000.exe\" {silent}").Problem?.Contains(silent) == true, $"silent switch {silent} is refused");
        check(P(@"C:\Windows\System32\rundll32.exe fixture.dll,Uninstall").Problem?.Contains("rundll32.exe") == true, "rundll32 registrations are refused");
        check(P("\"C:\\Windows\\System32\\cmd.exe\" /c del x").Plan is null, "cmd.exe registrations are refused");
        check(P(@"C:\Missing\uninst.exe").Plan is null && P("uninst.exe").Plan is null && P(@"\\server\share\uninst.exe").Plan is null, "missing, relative and network uninstallers are refused");
        check(P(@"C:\Program Files\Fixture\..\Fixture\uninst.exe").Plan is null, "non-canonical paths are refused rather than normalized");
        check(P("\"C:\\Program Files\\Fixture App\\unins000.exe\"\n/S").Plan is null && P(new string('a', 1025)).Plan is null, "control characters and oversized commands are refused");
        check(P("").Problem?.Contains("no registered uninstall command") == true, "apps without an uninstall command are explained");
        check(P("\"C:\\Program Files\\Fixture App\\unins000.exe\"", noRemove: true).Problem?.Contains("not removable") == true, "NoRemove registrations are refused");
        check(P("x", app: App("Store fixture", "Packaged app (MSIX / Store)")).Problem?.Contains("Windows Settings") == true, "packaged apps are sent to Windows Settings");
        check(P("\"C:\\Program Files\\Fixture App\\unins000.exe\"", app: App("RMPCS - Rusty's PC Toolkit")).Problem?.Contains("can't uninstall itself") == true, "RMPCS refuses to uninstall itself");
        check(UninstallCommand.ProductCode("fixture") is null && UninstallCommand.ProductCode(product) == product, "only exact product-code key names use msiexec");

        string report = "   - \r   \\ \r\nName                 Id                     Version     Available   Source\r\n" +
            "---------------------------------------------------------------------------\r\n" +
            "Fixture Browser      Fixture.Browser        120.0.1     121.0.0     winget\r\n" +
            "7-Zip                7zip.7zip              23.01       24.08       winget\r\n" +
            "Long Name Packag…    Fixture.VeryLongPack…  1.0         2.0         winget\r\n" +
            "3 upgrades available.\r\n" +
            "2 package(s) have version numbers that cannot be determined. Use --include-unknown to see all results.\r\n\r\n" +
            "The following packages have an upgrade available, but require explicit targeting for upgrade:\r\n" +
            "Name    Id             Version  Available Source\r\n------------------------------------------------\r\nPinned  Fixture.Pinned 1.0      2.0       winget\r\n";
        var (rows, skipped) = WingetReport.Parse(report);
        check(rows.Count == 2 && rows[0] == new WingetUpdate("Fixture Browser", "Fixture.Browser", "120.0.1", "121.0.0") && rows[1].Id == "7zip.7zip", "WinGet table rows parse by header columns, ignoring progress characters");
        check(skipped == 1 && rows.All(r => r.Id != "Fixture.Pinned"), "truncated identifiers are skipped, the table ends at WinGet's summary lines, and explicit-targeting tables are left out");
        check(WingetReport.Parse("No installed package found matching input criteria.").Rows.Count == 0, "reports without a table produce no rows");
        var whole = WingetReport.Read(report);
        check(whole.Complete && whole.Rows.SequenceEqual(rows) && whole.Skipped == skipped && whole.Listed.Count == 3 && whole.Listed[2].Id == "Fixture.Pinned" && whole.ListedSkipped == 1,
            "the whole report also lists packages from WinGet's explicit-targeting table, without making them startable");
        foreach (var bad in new[] { "a&b", "a|b", "a b", "a\"b", "a^b", "a%b", "-id", "", new string('a', 129), "Fixture.VeryLongPack…" })
            check(!WingetReport.ValidId(bad), $"WinGet identifier {bad} is rejected");
        var upgrade = WingetReport.UpgradePlan(sys, rows[0]);
        check(upgrade.File == @"C:\Windows\System32\cmd.exe" && upgrade.Arguments == "/k winget upgrade --id Fixture.Browser --exact --source winget --interactive", "updates open one interactive, exact-ID winget upgrade in a visible console");
        check(!upgrade.Arguments.Contains("accept", StringComparison.OrdinalIgnoreCase) && !upgrade.Arguments.Contains("silent", StringComparison.OrdinalIgnoreCase) && !upgrade.Arguments.Contains("disable-interactivity"), "updates never accept agreements or run silently");
        bool threw = false; try { WingetReport.UpgradePlan(sys, rows[0] with { Id = "x&calc" }); } catch (ArgumentException) { threw = true; }
        check(threw, "update plans refuse identifiers that could inject console commands");
    }
}
