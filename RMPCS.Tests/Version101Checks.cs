using RMPCS.Core;

// v1.0.1: repair explanations, previous Windows files and old installers in Downloads. File checks use a private
// temporary folder; nothing else is touched.
internal static class Version101Checks
{
    internal static void Run(Action<bool, string> check)
    {
        // Repair explanations
        check(RepairOutcome.Dism(0, "No component store corruption detected.").Contains("healthy") && RepairOutcome.Dism(0, "The component store corruption was repaired.").Contains("repaired them") && RepairOutcome.Dism(0, "").Contains("without errors"), "DISM success is explained by what it found");
        check(RepairOutcome.Dism(3010, "").Contains("restart") && RepairOutcome.Dism(unchecked((int)0x800F081F), "").Contains("Windows Update") && RepairOutcome.Dism(unchecked((int)0x800F0907), "").Contains("policy"), "DISM restart, missing-source and policy codes read plainly");
        check(RepairOutcome.Dism(unchecked((int)0x80070005), "").Contains("0x80070005") && RepairOutcome.Dism(-1, "").Contains("couldn't be started"), "unknown DISM codes point to the DISM log");
        check(RepairOutcome.Sfc(0, "Windows Resource Protection did not find any integrity violations.").Contains("no damaged") && RepairOutcome.Sfc(0, "Windows Resource Protection found corrupt files and successfully repaired them.").Contains("repaired them"), "SFC results are recognised");
        check(RepairOutcome.Sfc(0, "Windows Resource Protection found corrupt files but was unable to fix some of them.").Contains("Run Repair Windows components (DISM) first") && RepairOutcome.Sfc(0, "There is a system repair pending which requires reboot to complete.").Contains("waiting for a restart"), "SFC failures say what to try next");
        check(RepairOutcome.Sfc(0, "Le Protection des ressources Windows...").Contains("Its own message") && RepairOutcome.Sfc(-1, "").Contains("couldn't be started"), "other languages fall back to SFC's own message");
        var ops = new RepairFake();
        var result = MaintenanceRunner.RunAsync(new MaintenancePlan { RepairImage = true, ScanFiles = true }, ops, _ => { }).GetAwaiter().GetResult();
        check(result.RepairNotes.Count == 2 && result.RepairNotes[0].Contains("healthy") && result.RepairNotes[1].Contains("no damaged"), "maintenance runs collect a plain explanation for each repair");
        check(RunSummary.Format(result, TimeSpan.FromSeconds(5), [], []).Contains("REPAIR RESULTS"), "the run summary lists repair results");

        string temp = Path.Combine(Path.GetTempPath(), "RMPCS-101-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            // Previous Windows files
            string old = Path.Combine(temp, "Windows.old", "Windows"); Directory.CreateDirectory(old);
            File.WriteAllBytes(Path.Combine(old, "a.dll"), new byte[3000]); File.WriteAllBytes(Path.Combine(old, "b.dll"), new byte[2000]);
            var measured = PreviousWindows.Measure(Path.Combine(temp, "Windows.old"), PreviousWindows.Candidates[0].Kind, CancellationToken.None);
            check(measured is { Bytes: 5000, Files: 2, Partial: false } && PreviousWindows.Measure(Path.Combine(temp, "missing"), "x", CancellationToken.None) is null, "previous Windows folders are measured read-only and missing ones are skipped");
            var now = DateTime.UtcNow;
            string fresh = PreviousWindows.Summary([measured! with { CreatedUtc = now.AddDays(-2) }], now);
            check(fresh.Contains("go back") && fresh.Contains("doesn't delete") && !PreviousWindows.Summary([measured! with { CreatedUtc = now.AddDays(-20) }], now).Contains("go back"), "the go-back window is mentioned only while it lasts");
            check(PreviousWindows.Summary([], now).Contains("No previous Windows"), "a clean drive is reported");

            // Old installers
            string downloads = Path.Combine(temp, "Downloads"); Directory.CreateDirectory(Path.Combine(downloads, "Unpacked"));
            void Make(string name, int days, int size = 1000) { string p = Path.Combine(downloads, name); File.WriteAllBytes(p, new byte[size]); File.SetLastWriteTimeUtc(p, now.AddDays(-days)); }
            Make("FixtureEditorSetup-x64-1.2.3.exe", 60, 4000); Make("fixture-player_installer.msi", 45); Make("FixtureEditorSetup-new.exe", 5);
            Make("Unknown-Tool-Setup.exe", 90); Make("notes.txt", 90); Make("PalFixtureSaveTools-v2.exe", 90);
            File.WriteAllBytes(Path.Combine(downloads, "Unpacked", "FixtureEditor.exe"), new byte[10]); File.SetLastWriteTimeUtc(Path.Combine(downloads, "Unpacked", "FixtureEditor.exe"), now.AddDays(-90));
            InstalledApp App(string name, string publisher) => new(name, "1", publisher, "Machine", "Registry", "", null, name);
            var apps = new[] { App("Fixture Editor", "Fixture Co"), App("Fixture Player 2", "Fixture Co"), App("PalFixture", "Other") };
            check(OldInstallerScan.FileKey("VSCodeUserSetup-x64-1.95.3.exe") == "vscode" && OldInstallerScan.FileKey("steam_installer.exe") == "steam", "installer file names reduce to the app's name");
            check(OldInstallerScan.Match("ChromeSetup.exe", null, OldInstallerScan.AppKeys([App("Google Chrome", "Google LLC")])) is { App: "Google Chrome" }, "a publisher prefix in the app name doesn't stop a match");
            check(OldInstallerScan.Match("x.exe", "7-Zip SFX", OldInstallerScan.AppKeys([App("7-Zip 24.08", "Igor Pavlov")])) is null && OldInstallerScan.Match("epic.exe", null, OldInstallerScan.AppKeys([App("Epic Games Launcher", "Epic"), App("Epic Online Services", "Epic")])) is null, "archive wrappers and vague names that fit several apps are not matched");
            var scan = OldInstallerScan.Scan(downloads, apps, p => p.Contains("PalFixtureSave") ? "PalFixtureSaveTools" : null, now, CancellationToken.None);
            check(scan.Installers == 4 && scan.Entries.Select(e => Path.GetFileName(e.Path)).SequenceEqual(["FixtureEditorSetup-x64-1.2.3.exe", "fixture-player_installer.msi"]), "only old top-level installers of installed apps are listed; recent files, other file types, subfolders, unknown and longer-named tools are not");
            check(scan.Entries[0] is { App: "Fixture Editor", How: "file name" }, "each match names the installed app and how it matched");
            var recycled = new List<string>();
            File.AppendAllText(Path.Combine(downloads, "fixture-player_installer.msi"), "x");
            var removal = scan.Remove(scan.Entries.Select(e => e.Id).Append("unknown").ToArray(), p => { recycled.Add(p); return true; }, CancellationToken.None);
            check(removal is { Recycled: 1, Skipped: 2 } && recycled.SequenceEqual([Path.Combine(downloads, "FixtureEditorSetup-x64-1.2.3.exe")]), "changed installers and unknown ids are skipped at removal");
        }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
    }

    private sealed class RepairFake : IMaintenanceOperations
    {
        public string? RepairBlockReason() => null; // Explicit inert fixture clearance.
        public Task<CleanupResult> CleanAsync(CleanupArea area, int minimumAgeDays) => throw new InvalidOperationException();
        public Task<int> RunAsync(SystemCommand command) => Task.FromResult(0);
        public Task<(int ExitCode, string Output)> RunWithOutputAsync(SystemCommand command) => Task.FromResult((0, command == SystemCommand.RepairImage ? "No component store corruption detected." : "Windows Resource Protection did not find any integrity violations."));
        public Task ResetSearchAsync() => Task.CompletedTask;
    }
}
