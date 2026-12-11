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
        bool listed = newer && offer?.Assets is { Count: > 0 };
        updateNewer = listed && offer!.Assets!.Any(a => a.Name == UpdateSignature.FileName);
        InstallUpdateButton.IsEnabled = updateNewer && !TestMode;
        InstallUpdateButton.Content = updateNewer ? "Install " + offer!.Tag : "Install update";
        DownloadStatus.Text = updateNewer ? "Choose Install " + offer!.Tag + ". RMPCS downloads and verifies the setup, closes, installs the update with your current shortcut choices and opens again. Your settings are kept." :
            listed ? "This release isn't signed for in-app updates, so Install update is off. Use Open matching release to install it yourself." :
            newer ? "This release has no downloadable setup listed. Use Open matching release instead." :
            "When a newer release is found, Install update downloads it, checks the release's signature and SHA-256 list, installs it and reopens RMPCS. Nothing installs without your OK.";
    }

    // Shown once after an update hand-off: "Updated from X to Y", or that the update didn't finish.
    internal void ReportFinishedUpdate()
    {
        if (TestMode || UpdateHandoff.Finish(UpdateNotePath, AppVersion, DateTime.UtcNow) is not string message) return;
        UpdateStatus.Text = Status.Text = message; Log(message);
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode || checkingUpdates || !updateNewer || updateOffer is not { } offer) return;
        if (!Confirm($"Install RMPCS {offer.Tag} now?\n\nRMPCS downloads the setup from GitHub, checks it against the release's signed SHA-256 list, closes, installs the update and opens again." +
            (InstalledCopy ? "" : "\n\nThis copy isn't the installed one, so setup installs RMPCS to Program Files.") + "\n\nYour settings and shortcut choices are kept.", "Install update")) return;
        checkingUpdates = true; CheckUpdatesButton.IsEnabled = InstallUpdateButton.IsEnabled = false;
        string? partial = null; bool closing = false;
        try
        {
            var (setup, sums, signature) = UpdatePackage.Select(offer);
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false };
            using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token); deadline.CancelAfter(TimeSpan.FromMinutes(10));
            var downloader = new UpdateDownloader(client, "RMPCS/" + AppVersion);
            DownloadStatus.Text = "Downloading the release's signed checksum list…";
            byte[] sumBytes = await downloader.FetchBytesAsync(sums.Url, UpdatePackage.MaximumSumsBytes, deadline.Token);
            string sigText = Encoding.ASCII.GetString(await downloader.FetchBytesAsync(signature.Url, UpdateSignature.MaximumBytes, deadline.Token));
            if (!UpdateSignature.Verify(offer.Tag, sumBytes, sigText))
                throw new InvalidDataException("The release's checksum list isn't signed with the RMPCS release key, so nothing was downloaded or run. Report this on GitHub.");
            Log("Release signature verified for " + offer.Tag + ".");
            var list = UpdatePackage.ParseSums(Encoding.UTF8.GetString(sumBytes));
            if (!list.TryGetValue(setup.Name, out var expected)) throw new InvalidDataException("The release's checksum list does not include " + setup.Name + ".");
            string root = UpdatesRoot;
            SensorComponents.PrepareProtectedFolder(root);
            foreach (string old in Directory.GetFiles(root, "RMPCS-Setup-*")) File.Delete(old); // only earlier downloads live here
            partial = Path.Combine(root, setup.Name + ".partial");
            var progress = new Progress<long>(n => DownloadStatus.Text = $"Downloading {setup.Name}: {n / 1048576d:N1} of {setup.Size / 1048576d:N1} MiB…");
            string actual;
            using (var file = SensorComponents.CreateProtectedFile(partial)) { actual = await downloader.DownloadAsync(setup.Url, file, setup.Size, progress, deadline.Token); await file.FlushAsync(deadline.Token); }
            if (actual != expected) throw new InvalidDataException("The downloaded file does not match the SHA-256 published with the release, so it was deleted and will not be run.");
            string final = Path.Combine(root, setup.Name);
            File.Move(partial, final, true); partial = null;
            Log("Update download verified: " + setup.Name + " (SHA-256 " + actual + ").");
            if (busy) throw new InvalidOperationException("Another task started while the update downloaded. Finish or stop it, then choose Install again.");

            DownloadStatus.Text = "Verified. Starting setup and closing RMPCS…";
            // Held open (no writing or deleting) from the final hash until setup has started.
            using (var held = new FileStream(final, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                SensorComponents.AssertProtected(final);
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(held)), expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The verified setup changed after it was checked, so it will not be run.");
                try { AppData.Ensure(); UpdateHandoff.Write(UpdateNotePath, AppVersion, offer.Tag.TrimStart('v'), DateTime.UtcNow); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log("Update note not saved (the update still runs): " + ex.Message); }
                using var process = Process.Start(new ProcessStartInfo(final, UpdateHandoff.SetupArgument) { UseShellExecute = true, WorkingDirectory = root })
                    ?? throw new IOException("Setup did not start.");
            }
            Log("Started verified setup " + setup.Name + " to update RMPCS; closing.");
            closing = true; skipExitConfirmation = true; RequestExit(); // the install confirmation already covered closing RMPCS
        }
        catch (OperationCanceledException) { if (!windowLifetime.IsCancellationRequested) DownloadStatus.Text = "The download took too long and was stopped. Nothing was installed. Try again or use Open matching release."; }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { DownloadStatus.Text = "Setup was cancelled at the Windows permission prompt. Nothing was installed."; }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or Win32Exception)
        { DownloadStatus.Text = "Update not installed: " + ex.Message + " You can still use Open matching release."; }
        finally
        {
            if (partial is not null) try { File.Delete(partial); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (!closing)
            {
                try { File.Delete(UpdateNotePath); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                checkingUpdates = false; CheckUpdatesButton.IsEnabled = true; InstallUpdateButton.IsEnabled = updateNewer;
            }
        }
    }
}
