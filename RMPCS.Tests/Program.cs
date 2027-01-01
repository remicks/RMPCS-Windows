using RMPCS.Core;

// Checks a real release's signature with the same code Install update uses: --verify-signature <tag> <SHA256SUMS.txt> <SHA256SUMS.txt.sig>
if (args.Length == 4 && args[0] == "--verify-signature")
{
    bool valid = UpdateSignature.Verify(args[1], File.ReadAllBytes(args[2]), File.ReadAllText(args[3]));
    Console.WriteLine(valid ? "Release signature for " + args[1] + " verifies with the public key built into RMPCS." : "Release signature for " + args[1] + " does NOT verify.");
    Environment.ExitCode = valid ? 0 : 1;
    return;
}
if (args.Length == 1 && args[0] == "--github-smoke")
{
    using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false };
    using var client = new HttpClient(handler);
    var result = await new UpdateChecker(client).CheckAsync("0.9.2", true);
    if (result.Latest is null) throw new Exception(result.Message);
    Console.WriteLine("Live public GitHub update request and release parsing passed: " + result.Latest.Tag);
    return;
}

if (args.Length == 1 && args[0] == "--audit-picks")
{
    await AuditPicksChecks.RunAsync((ok, name) =>
    {
        if (!ok) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
    });
    return;
}

if (args.Length == 1 && args[0] == "--servicing-admission")
{
    int count=0;
    void AdmissionCheck(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++;}
    await ServicingAdmissionChecks.RunAsync(AdmissionCheck);
    ScheduledAdmissionChecks.Run(AdmissionCheck);
    await ScheduledWorkloadAdmissionChecks.RunAsync(AdmissionCheck);
    Console.WriteLine($"Servicing and scheduled admission: {count} checks passed.");return;
}

if (args.Length == 1 && args[0] == "--scheduled-workload")
{
    int count=0;
    await ScheduledWorkloadAdmissionChecks.RunAsync((ok,name)=>{ if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++; });
    await ScheduledPlaybackBoundaryChecks.RunAsync((ok,name)=>{ if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++; });
    Console.WriteLine($"Scheduled workload admission: {count} checks passed.");return;
}

if (args.Length == 1 && args[0] == "--scheduled-composition")
{
    int count=0;
    ScheduledCareCompositionChecks.Run((ok,name)=>{ if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++; });
    Console.WriteLine($"Scheduled care composition: {count} checks passed.");return;
}

if (args.Length == 1 && args[0] == "--temperature-feed")
{
    int count=0;
    TemperatureFeedChecks.Run((ok,name)=>{ if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++; });
    Console.WriteLine($"Temperature feed: {count} checks passed.");return;
}
// Isolated fixture only. Never scans or cleans the machine's real temp roots.
var fixture = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "RMPCS-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(fixture);
var root = Path.Combine(fixture, "allowed");
var outside = Path.Combine(fixture, "allowed-sibling");
Directory.CreateDirectory(root);
Directory.CreateDirectory(outside);
var checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); checks++; }
string Make(string directory, string name, int days)
{
    var path = Path.Combine(directory, name);
    File.WriteAllText(path, "fixture data");
    File.SetCreationTimeUtc(path, DateTime.UtcNow.AddDays(-days));
    File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-days));
    return path;
}
try
{
    var old = Make(root, "old.txt", 10);
    var recent = Make(root, "recent.txt", 1);
    var changed = Make(root, "changed.txt", 10);
    var locked = Make(root, "locked.txt", 10);
    var other = Make(outside, "outside.txt", 10);
    var nested = Directory.CreateDirectory(Path.Combine(root, "nested")).FullName;
    var child = Make(nested, "child.txt", 10);
    var cleaner = new TempCleaner(new[] { root });
    var now = DateTime.UtcNow;
    var scan = cleaner.Scan(now);
    Check(scan.Files.Count == 4 && scan.Bytes == 48, "scan finds only old files including nested files");
    Check(cleaner.Measure(now) == new CleanupMeasurement(scan.Files.Count, scan.Bytes, scan.Skipped), "totals-only measurement matches preview");
    using (var cancelled = new CancellationTokenSource())
    {
        cancelled.Cancel();
        bool stopped = false;
        try { cleaner.Measure(now, cancelled.Token); } catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "a superseded estimate can stop before walking any files");
    }
    using (var duringScan = new CancellationTokenSource())
    {
        int visited = 0;
        var interruptible = new TempCleaner([root], 7, _ => { visited++; duringScan.Cancel(); return true; });
        bool stopped = false;
        try { interruptible.Measure(now, duringScan.Token); } catch (OperationCanceledException) { stopped = true; }
        Check(stopped && visited == 1, "an in-flight estimate stops at the next entry and does not return partial totals");
    }
    Check(File.Exists(old) && File.Exists(child), "preview does not delete files");
    File.SetLastWriteTimeUtc(changed, DateTime.UtcNow);
    using (var held = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
    {
        var result = cleaner.Clean(scan);
        Check(result.Deleted == 2 && result.Bytes == 24 && result.Skipped == 2, "cleanup reports changed and locked files as skipped");
    }
    Check(File.Exists(recent) && File.Exists(changed) && File.Exists(locked), "recent, changed and locked files survive");
    Check(File.Exists(other), "outside-root file survives");
    Check(Directory.Exists(nested), "directories are preserved");
    var forged = new CleanupPreview(new[] { other }, 12, 0, DateTime.UtcNow.AddDays(-7));
    Check(cleaner.Clean(forged).Deleted == 0 && File.Exists(other), "forged sibling path rejected");
    bool rejected = false;
    try { _ = new TempCleaner(new[] { Path.GetPathRoot(root)! }); } catch (ArgumentException) { rejected = true; }
    Check(rejected, "filesystem root rejected");
    var missing = new TempCleaner(new[] { Path.Combine(fixture, "missing") }).Scan(DateTime.UtcNow);
    Check(missing.Files.Count == 0, "missing temp folder handled");
    // Junction creation does not require developer mode / symlink privileges.
    var junction = Path.Combine(root, "link");
    var command = new System.Diagnostics.ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    command.Arguments = $"/d /c mklink /J \"{junction}\" \"{outside}\"";
    bool linked;
    using (var p = System.Diagnostics.Process.Start(command)!) { var output = p.StandardOutput.ReadToEnd(); var error = p.StandardError.ReadToEnd(); p.WaitForExit(); linked = p.ExitCode == 0; if (!linked) Console.WriteLine("SKIP: junction fixture is blocked by this environment: " + error.Trim()); }
    if (linked)
    {
        Check(!cleaner.Scan(DateTime.UtcNow).Files.Contains(Path.Combine(junction, "outside.txt")), "junction is not traversed");
        Check(new TempCleaner(new[] { junction }).Scan(DateTime.UtcNow).Files.Count == 0, "junction cleanup root rejected");
        Check(new TempCleaner([junction]).Measure(DateTime.UtcNow) == new CleanupMeasurement(0, 0, 1), "totals-only measurement excludes a junction root");
        Directory.Delete(junction); // Remove the junction itself, never recurse into its target.
    }
    // Advanced all-age cleanup still enforces scope, extension and file protection.
    var pf = Make(root, "cache.pf", 0);
    var metadata = Make(root, "layout.ini", 10);
    var advanced = new TempCleaner(new[] { root }, 0, p => Path.GetExtension(p) == ".pf");
    var advancedScan = advanced.Scan(DateTime.UtcNow.AddSeconds(1));
    Check(advancedScan.Files.SequenceEqual(new[] { pf }), "all-age Prefetch policy only selects .pf files");
    var filteredForgery = new CleanupPreview(new[] { metadata }, 12, 0, DateTime.UtcNow.AddSeconds(1));
    Check(advanced.Clean(filteredForgery).Deleted == 0 && File.Exists(metadata), "cleanup revalidates extension policy against forged preview");
    File.SetAttributes(pf, File.GetAttributes(pf) | FileAttributes.ReadOnly);
    Check(advanced.Clean(advancedScan).Deleted == 0 && File.Exists(pf), "read-only files are preserved");
    File.SetAttributes(pf, FileAttributes.Normal);
    await AuditPicksChecks.RunAsync(Check);
    await ServicingAdmissionChecks.RunAsync(Check);
    ScheduledAdmissionChecks.Run(Check);
    await ScheduledWorkloadAdmissionChecks.RunAsync(Check);
    ScheduledCareCompositionChecks.Run(Check);
    await WorkflowChecks.RunAsync(Check);
    await Version03Checks.RunAsync(Check);
    await Version06Checks.RunAsync(Check);
    await Version07Checks.RunAsync(Check, fixture);
    Version08Checks.Run(Check);
    Version09Checks.Run(Check);
    SidebarChecks.Run(Check);
    PresentationChecks.Run(Check);
    DriveOptimizationChecks.Run(Check);
    MonitoringChecks.Run(Check);
    OverlayLayoutChecks.Run(Check);
    MetricViewChecks.Run(Check);
    TemperatureWidgetChecks.Run(Check);
    TemperatureFeedChecks.Run(Check);
    FriendlyNamesChecks.Run(Check);
    OutputLinesChecks.Run(Check);
    SetupWizardChecks.Run(Check);
    TrayActionsChecks.Run(Check);
    ConsistencyChecks.Run(Check);
    FileToolsChecks.Run(Check,fixture);
    Check(DesktopPolicy.StartHidden(new[] { "--startup" }) && !DesktopPolicy.StartHidden(Array.Empty<string>()), "sign-in startup hides to tray; normal launches stay visible");
    Check(!DesktopPolicy.StartHidden(new[] { "--scheduled-light" }) && !DesktopPolicy.StartHidden(new[] { "--scheduled-repair" }), "maintenance profiles remain separate from desktop tray startup");
    Check(DesktopPolicy.HideOnClose(true, false, false) && !DesktopPolicy.HideOnClose(false, false, false), "close hides only when a tray icon is available");
    Check(!DesktopPolicy.HideOnClose(true, true, false) && !DesktopPolicy.HideOnClose(true, false, true), "explicit exit and smoke checks close without hiding");
    Check(!DesktopPolicy.CanExit(true) && DesktopPolicy.CanExit(false), "explicit exit cannot interrupt an active operation");
    Check(!InstallLaunchPolicy.CanRun(false), "standard sessions cannot run RMPCS regardless of saved installer preference");
    Check(InstallLaunchPolicy.CanRun(true), "administrator sessions can run installed and portable RMPCS");
    AppStartupChecks.Run(Check);
    FamilyPaletteChecks.Run(Check);
    Version0148Checks.Run(Check);
    Version0149Checks.Run(Check, fixture);
    Version01410Checks.Run(Check);
    GamingChecks.Run(Check);
    NavigationLayoutChecks.Run(Check);
    StartupEditorChecks.Run(Check);
    RustyLlamaPortChecks.Run(Check);
    AppActionChecks.Run(Check);
    HealthSummaryChecks.Run(Check);
    CleanupFinderChecks.Run(Check);
    Version0153Checks.Run(Check);
    Version0154Checks.Run(Check);
    Version0155Checks.Run(Check);
    Version0156Checks.Run(Check);
    Version0157Checks.Run(Check);
    Version101Checks.Run(Check);
    Version103Checks.Run(Check); Version107Checks.Run(Check); Version108Checks.Run(Check); Version109Checks.Run(Check); Version1012Checks.Run(Check); ReviewFixChecks.Run(Check);
    Console.WriteLine($"{checks} checks passed.");
}
finally
{
    // Delete only known fixture files; no recursive removal or link traversal.
    foreach (var folder in new[] { Path.Combine(root, "nested"), root, outside })
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
        }
    if (Directory.Exists(fixture) && Directory.GetFileSystemEntries(fixture).Length == 0) Directory.Delete(fixture);
}
