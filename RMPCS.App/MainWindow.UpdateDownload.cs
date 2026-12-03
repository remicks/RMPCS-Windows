using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// #2 verified update download. RMPCS always runs as administrator, so the setup it launches does too.
// The file is therefore saved only in a folder that administrators alone can change, verified against
// the release's SHA256SUMS.txt, re-hashed from a held handle immediately before it starts, and started
// only when the user chooses Run verified setup.
public partial class MainWindow
{
    private bool updateNewer;
    private string? verifiedSetup, verifiedHash;
    internal static string UpdatesRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RMPCS-Updates");

    private void ResetUpdateDownload(ReleaseOffer? offer, bool newer)
    {
        updateNewer = newer && offer?.Assets is { Count: > 0 };
        verifiedSetup = verifiedHash = null;
        DownloadUpdateButton.IsEnabled = updateNewer && !TestMode; RunUpdateButton.IsEnabled = false;
        DownloadStatus.Text = updateNewer ? "Choose Download and verify setup to fetch " + offer!.Tag + " and check it against its published SHA-256 list." :
            newer ? "This release has no downloadable setup listed. Use Open matching release instead." :
            "When a newer release is found, RMPCS can download its setup and check it against that release's published SHA-256 list before you run it. Nothing installs on its own.";
    }

    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (busy || TestMode || checkingUpdates || !updateNewer || updateOffer is not { } offer) return;
        checkingUpdates = true; CheckUpdatesButton.IsEnabled = DownloadUpdateButton.IsEnabled = RunUpdateButton.IsEnabled = false;
        verifiedSetup = verifiedHash = null; string? partial = null;
        try
        {
            var (setup, sums) = UpdatePackage.Select(offer);
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false };
            using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token); deadline.CancelAfter(TimeSpan.FromMinutes(10));
            var downloader = new UpdateDownloader(client, "RMPCS/" + AppVersion);
            DownloadStatus.Text = "Downloading the release's checksum list…";
            var list = UpdatePackage.ParseSums(await downloader.FetchTextAsync(sums.Url, UpdatePackage.MaximumSumsBytes, deadline.Token));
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
            File.Move(partial, final, true); partial = null; SensorComponents.AssertProtected(final);
            verifiedSetup = final; verifiedHash = actual; RunUpdateButton.IsEnabled = true;
            DownloadStatus.Text = $"Verified {setup.Name} ({setup.Size / 1048576d:N1} MiB). Its SHA-256 matches the list published with {offer.Tag}. Saved in a folder only administrators can change:\n{final}\nChoose Run verified setup when you're ready; RMPCS closes first. This confirms the file is the one GitHub published for this release; RMPCS releases are not yet code-signed.";
            Log("Update download verified: " + setup.Name + " (SHA-256 " + actual + ").");
        }
        catch (OperationCanceledException) { if (!windowLifetime.IsCancellationRequested) DownloadStatus.Text = "The download took too long and was stopped. Nothing was run. Try again or use Open matching release."; }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { DownloadStatus.Text = "Download not verified: " + ex.Message + " Nothing was run. You can still use Open matching release."; }
        finally
        {
            if (partial is not null) try { File.Delete(partial); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            checkingUpdates = false; CheckUpdatesButton.IsEnabled = true; DownloadUpdateButton.IsEnabled = updateNewer;
        }
    }

    private void RunUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode || verifiedSetup is not string path || verifiedHash is not string expected) return;
        if (busy) { DownloadStatus.Text = "Finish or stop the active task before running setup."; return; }
        if (!Confirm("Close RMPCS and run the verified setup?\n\n" + Path.GetFileName(path) + "\n\nSetup opens next; follow its steps. Your settings are kept.")) return;
        try
        {
            // Held open (no writing or deleting) from the final hash until setup has started.
            using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            SensorComponents.AssertProtected(path);
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(held)), expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The verified setup changed after it was checked, so it will not be run.");
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! })
                ?? throw new IOException("Setup did not start.");
            Log("Started verified setup " + Path.GetFileName(path) + "; closing RMPCS.");
            skipExitConfirmation = true; RequestExit(); // the setup confirmation already covered closing RMPCS
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { DownloadStatus.Text = "Setup was cancelled at the Windows permission prompt. RMPCS stays open."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
        { verifiedSetup = verifiedHash = null; RunUpdateButton.IsEnabled = false; DownloadStatus.Text = "Setup was not started: " + ex.Message; }
    }
}
