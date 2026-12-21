using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// One-step verified updates (v1.0.3, modelled on RustyLlama's Install update). After the user confirms once, RMPCS:
// downloads the release's setup into a folder only administrators can change, checks it against the release's
// SHA256SUMS.txt (whose offline signature must verify first, v1.0.9), re-hashes it from a held handle, starts it with --update and closes. Setup then installs with the
// saved shortcut choices and reopens RMPCS, which reports "Updated from X to Y". RMPCS always runs as administrator,
// so the setup it launches does too; that is why the download is protected and verified before it starts.
public partial class MainWindow
{
    private bool updateNewer;
    internal static string UpdateNotePath => AppData.File("update-handoff.json");
    internal static string UpdatesRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RMPCS-Updates");
    internal static string InstalledFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Degenerates Inc", "RMPCS");
    private static bool InstalledCopy => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)), InstalledFolder, StringComparison.OrdinalIgnoreCase);

    private void ResetUpdateDownload(ReleaseOffer? offer, bool newer)
    {
        updateNewer = false;
        string? unavailable = null;
        if (newer && offer is not null)
        {
            try { _ = UpdatePackage.Select(offer); updateNewer = true; }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { unavailable = ex.Message; }
        }
        InstallUpdateButton.IsEnabled = updateNewer && !TestMode && !busy && !checkingUpdates;
        InstallUpdateButton.Content = updateNewer ? "Install " + offer!.Tag : "Install update";
        DownloadStatus.Text = updateNewer ? "Ready to verify: installer and signature metadata are complete. Install verifies the signed manifest and installer before anything runs." :
            unavailable is not null ? "Install blocked: " + unavailable + " Use Open matching release to review it." :
            offer is not null && !newer ? "No newer matching release is available to install." :
            "When a newer release is found, Install update verifies it before anything installs.";

    }

    private void EnsureUpdateCanProceed(ReleaseOffer offer, long stamp)
    {
        if (busy) throw new InvalidOperationException("Another task is active. Finish it and choose Install again.");
        if (!OfferIsCurrent(offer, stamp)) throw new InvalidOperationException("The release channel changed. Check again before installing.");
    }

    private static FileStream LockUpdateFolder(string root)
    {
        string gate = Path.Combine(root, "update.lock");
        if (!File.Exists(gate))
        {
            try { using var created = SensorComponents.CreateProtectedFile(gate); }
            catch (IOException) when (File.Exists(gate)) { } // Another instance created the same gate.
        }
        SensorComponents.AssertProtected(gate);
        return new FileStream(gate, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    // Retention for the protected setup cache. Keeps the running version's setup, any newer one (an update that hasn't
    // finished can reuse it) and the newest older one (to go back). Removes other older setups and partial downloads
    // left by an interrupted download. Call only while holding the update gate, so no download is in progress.
    internal static void PruneVerifiedSetups(string managedCache, string runningVersion)
    {
        const string prefix = "RMPCS-Setup-", suffix = "-x64.exe", partialSuffix = ".partial";
        if (!ReleaseVersion.TryParse("v" + runningVersion, out var running)) return;
        try
        {
            // Restrict to this updater's protected cache and exact canonical installer names.
            var older = new List<(string Path, ReleaseVersion Version)>();
            foreach (string path in Directory.EnumerateFiles(managedCache, "*", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(path);
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (name.EndsWith(partialSuffix, StringComparison.Ordinal)) { DeleteCachedFile(path); continue; }
                if (!name.EndsWith(suffix, StringComparison.Ordinal) || name.Length <= prefix.Length + suffix.Length) continue;
                string tag = "v" + name[prefix.Length..^suffix.Length];
                if (!ReleaseVersion.TryParse(tag, out var version) || UpdatePackage.SetupName(tag) != name) continue;
                if (version.CompareTo(running) < 0) older.Add((path, version));
            }
            foreach (var candidate in older.OrderByDescending(x => x.Version).ThenBy(x => x.Path, StringComparer.Ordinal).Skip(1))
                DeleteCachedFile(candidate.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static void DeleteCachedFile(string path)
    {
        try
        {
            SensorComponents.AssertProtected(path);
            using (var opened = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                DiagnosticArchive.ValidateDestination(opened, path);
            File.Delete(path); // Protected namespace, exclusively gated; preserve files still in use.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static async Task<bool> MatchesHeldSetupAsync(FileStream held, ReleaseAsset setup, string expected, CancellationToken token)
    {
        if (held.Length != setup.Size) return false;
        byte[] digest = await Task.Run(() => SHA256.HashDataAsync(held, token).AsTask(), token);
        return string.Equals(Convert.ToHexString(digest), expected, StringComparison.OrdinalIgnoreCase);
    }

    // Shown once after an update hand-off: "Updated from X to Y", or that the update didn't finish.
    internal void ReportFinishedUpdate()
    {
        if (TestMode) return;
        if (UpdateHandoff.Finish(UpdateNotePath, AppVersion, DateTime.UtcNow, out bool completed) is string message)
        {
            UpdateStatus.Text = Status.Text = message; Log(message);
            if (!completed) return; // A failed or interrupted setup preserves the cache, so Install update can reuse it.
        }
        TidyVerifiedSetups();
    }

    // Runs at each start, not only after an in-app update, so setups don't pile up after manual updates.
    private static void TidyVerifiedSetups()
    {
        try
        {
            string cache = Path.Combine(UpdatesRoot, "verified-setups");
            if (!Directory.Exists(cache)) return;
            SensorComponents.AssertProtected(UpdatesRoot);
            SensorComponents.AssertProtected(cache);
            using var gate = LockUpdateFolder(UpdatesRoot); // fails while another RMPCS is downloading; tidy next time
            PruneVerifiedSetups(cache, AppVersion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) { }
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode || checkingUpdates || !updateNewer || updateOffer is not { } offer) return;
        long stamp = updateOfferStamp;
        if (!OfferIsCurrent(offer, stamp)) return;
        if (!Confirm($"Install RMPCS {offer.Tag} now?\n\nRMPCS downloads the setup from GitHub, checks it against the release's signed SHA-256 list, closes, installs the update and opens again." +
            (InstalledCopy ? "" : "\n\nThis copy isn't the installed one, so setup installs RMPCS to Program Files.") + "\n\nYour settings and shortcut choices are kept.", "Install update")) return;
        if (busy || checkingUpdates || !OfferIsCurrent(offer, stamp)) return;
        checkingUpdates = true; CheckUpdatesButton.IsEnabled = InstallUpdateButton.IsEnabled = false;
        string? partial = null; bool closing = false, readingMetadata = true, wroteHandoff = false;
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        SetUpdateCancellation(operation);
        try
        {
            var (setup, sums, signature) = UpdatePackage.Select(offer);
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false };
            using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            var downloader = new UpdateDownloader(client, "RMPCS/" + AppVersion);
            byte[] sumBytes; string sigText;
            using (var metadata = CancellationTokenSource.CreateLinkedTokenSource(operation.Token))
            {
                metadata.CancelAfter(TimeSpan.FromSeconds(20));
                DownloadStatus.Text = "Fetching the release checksum list…";
                sumBytes = await downloader.FetchBytesAsync(sums.Url, UpdatePackage.MaximumSumsBytes, metadata.Token);
                EnsureUpdateCanProceed(offer, stamp);
                DownloadStatus.Text = "Fetching the release signature…";
                sigText = Encoding.ASCII.GetString(await downloader.FetchBytesAsync(signature.Url, UpdateSignature.MaximumBytes, metadata.Token));
                metadata.Token.ThrowIfCancellationRequested();
            }
            DownloadStatus.Text = "Verifying the signed release metadata…";
            if (!UpdateSignature.Verify(offer.Tag, sumBytes, sigText))
                throw new InvalidDataException("The release's checksum list isn't signed with the RMPCS release key, so nothing was downloaded or run. Report this on GitHub.");
            Log("Release signature verified for " + offer.Tag + ".");
            var list = UpdatePackage.ParseSums(Encoding.UTF8.GetString(sumBytes));
            if (!list.TryGetValue(setup.Name, out var expected)) throw new InvalidDataException("The release's checksum list does not include " + setup.Name + ".");
            EnsureUpdateCanProceed(offer, stamp);
            operation.Token.ThrowIfCancellationRequested();
            readingMetadata = false;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(operation.Token);
            deadline.CancelAfter(TimeSpan.FromMinutes(10));
            DownloadStatus.Text = "Preparing to verify or download the installer…";
            string root = UpdatesRoot;
            SensorComponents.PrepareProtectedFolder(root);
            using var gate = LockUpdateFolder(root);
            string cache = Path.Combine(root, "verified-setups");
            SensorComponents.PrepareProtectedFolder(cache);
            string final = Path.Combine(cache, setup.Name);
            // Reuse only an exactly matching protected asset, checked against the freshly signed manifest.
            bool reuse = false;
            FileStream? held = null;
            try
            {
                if (File.Exists(final))
                {
                    SensorComponents.AssertProtected(final);
                    held = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.Read);
                    reuse = await MatchesHeldSetupAsync(held, setup, expected, deadline.Token);
                }
                EnsureUpdateCanProceed(offer, stamp);
                if (!reuse)
                {
                    held?.Dispose(); held = null;
                    partial = Path.Combine(cache, setup.Name + "." + Guid.NewGuid().ToString("N") + ".partial");
                    var progress = new Progress<long>(n => { if (OfferIsCurrent(offer, stamp)) DownloadStatus.Text = $"Downloading {setup.Name}: {n / 1048576d:N1} of {setup.Size / 1048576d:N1} MiB."; });
                    using (var file = SensorComponents.CreateProtectedFile(partial))
                    {
                        string actual = await downloader.DownloadAsync(setup.Url, file, setup.Size, progress, deadline.Token);
                        await file.FlushAsync(deadline.Token);
                        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("The downloaded file does not match the signed SHA-256; it will not be run.");
                    }
                    // Cache only the signed, hash-matching artifact before checking for maintenance again.
                    File.Move(partial, final, true); partial = null;
                    EnsureUpdateCanProceed(offer, stamp);
                    SensorComponents.AssertProtected(final);
                    held = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (!await MatchesHeldSetupAsync(held, setup, expected, deadline.Token))
                        throw new InvalidDataException("The setup changed after verification; it will not be run.");
                }
                // Still hold the exact verified file. Awaited I/O may have allowed another operation or channel change.
                EnsureUpdateCanProceed(offer, stamp);
                deadline.Token.ThrowIfCancellationRequested();
                // No await or cancel UI after this handoff boundary.
                SetUpdateCancellation(null);
                DownloadStatus.Text = "Verified. Starting setup and closing RMPCS.";
                try { AppData.Ensure(); UpdateHandoff.Write(UpdateNotePath, AppVersion, offer.Tag.TrimStart('v'), DateTime.UtcNow); wroteHandoff = true; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Update note not saved (the update still runs): " + ex.Message); }
                using var process = Process.Start(new ProcessStartInfo(final, UpdateHandoff.SetupArgument) { UseShellExecute = true, WorkingDirectory = root })
                    ?? throw new IOException("Setup did not start.");
            }
            finally { held?.Dispose(); }
            Log("Started verified setup " + setup.Name + " to update RMPCS; closing.");
            closing = true; skipExitConfirmation = true; RequestExit(); // the install confirmation already covered closing RMPCS
        }
        catch (OperationCanceledException)
        {
            if (!windowLifetime.IsCancellationRequested && OfferIsCurrent(offer, stamp))
                DownloadStatus.Text = operation.IsCancellationRequested ? "Update canceled before setup. Nothing was installed. Choose Install update to retry."
                    : readingMetadata ? "Signed release metadata timed out. Nothing was installed. Try again or open the matching release."
                    : "Installer download or verification timed out. Nothing was installed. Try again or open the matching release.";
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { if (OfferIsCurrent(offer, stamp)) DownloadStatus.Text = "Setup was cancelled at the Windows permission prompt. Nothing was installed."; }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or Win32Exception)
        { if (OfferIsCurrent(offer, stamp)) DownloadStatus.Text = "Update not installed: " + ex.Message + " You can still use Open matching release."; }
        finally
        {
            SetUpdateCancellation(null);
            if (partial is not null) try { File.Delete(partial); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (!closing)
            {
                if (wroteHandoff) try { File.Delete(UpdateNotePath); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                checkingUpdates = false; CheckUpdatesButton.IsEnabled = true; InstallUpdateButton.IsEnabled = updateNewer && !busy;
            }
        }
    }
}
