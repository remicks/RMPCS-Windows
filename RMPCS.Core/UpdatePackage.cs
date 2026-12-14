using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace RMPCS.Core;

public sealed record ReleaseAsset(string Name, string Url, long Size);

// Release-download rules. The setup file is accepted only from this repository's release download URL
// (redirects may go to GitHub's release-asset storage) and only when its size and SHA-256 match the
// release's own SHA256SUMS.txt, and since v1.0.9 only when that list carries a valid offline signature
// (SHA256SUMS.txt.sig, see UpdateSignature). The signature proves the release came from the maintainer;
// it does not replace Windows code signing, so Windows still shows "Unknown publisher".
public static class UpdatePackage
{
    public const long MaximumSetupBytes = 64L * 1024 * 1024, MaximumSumsBytes = 64 * 1024;
    public const string SumsName = "SHA256SUMS.txt";
    public static string SetupName(string tag) =>
        tag.Length > 1 && tag[0] == 'v' && ReleaseVersion.TryParse(tag, out _) ? $"RMPCS-Setup-{tag[1..]}-x64.exe" : throw new ArgumentException("Unsupported release tag.");
    public static string AssetUrl(string tag, string name) => ProductInfo.Releases + "/download/" + Uri.EscapeDataString(tag) + "/" + Uri.EscapeDataString(name);
    public static bool AllowedHost(Uri uri) => uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
        // Release downloads start at github.com and redirect to GitHub's release-asset hosts; nothing else is followed.
        uri.Host.ToLowerInvariant() is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
    public static IReadOnlyDictionary<string, string> ParseSums(string text)
    {
        if (text.Length > MaximumSumsBytes) throw new InvalidDataException("The checksum list is too large.");
        var sums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim(); if (line.Length == 0) continue;
            int space = line.IndexOfAny([' ', '\t']);
            if (space != 64) throw new InvalidDataException("The checksum list has an unexpected format.");
            string hash = line[..64], name = line[64..].TrimStart(' ', '\t').TrimStart('*');
            if (!hash.All(Uri.IsHexDigit) || name.Length is 0 or > 200 || name.IndexOfAny(['/', '\\', ':', '"']) >= 0 || name.Contains(".."))
                throw new InvalidDataException("The checksum list has an unexpected entry.");
            if (!sums.TryAdd(name, hash.ToLowerInvariant())) throw new InvalidDataException("The checksum list repeats a file name.");
        }
        return sums;
    }
    public static (ReleaseAsset Setup, ReleaseAsset Sums, ReleaseAsset Signature) Select(ReleaseOffer offer)
    {
        string setupName = SetupName(offer.Tag);
        ReleaseAsset Require(string name, long maximum)
        {
            var matches = offer.Assets?.Where(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if (matches is not { Length: 1 }) throw new InvalidDataException("This release does not list exactly one " + name + ".");
            var asset = matches[0];
            if (!string.Equals(asset.Name, name, StringComparison.Ordinal) || asset.Size <= 0 || asset.Size > maximum ||
                !string.Equals(asset.Url, AssetUrl(offer.Tag, name), StringComparison.Ordinal))
                throw new InvalidDataException("The release lists unsupported metadata for " + name + ".");
            return asset;
        }
        var setup = Require(setupName, MaximumSetupBytes);
        var sums = Require(SumsName, MaximumSumsBytes);
        var signature = Require(UpdateSignature.FileName, UpdateSignature.MaximumBytes);
        return (setup, sums, signature);
    }
}

public sealed class UpdateDownloader(HttpClient client, string userAgent)
{
    public async Task<string> FetchTextAsync(string url, long maximum, CancellationToken token) =>
        Encoding.UTF8.GetString(await FetchBytesAsync(url, maximum, token).ConfigureAwait(false));
    public async Task<byte[]> FetchBytesAsync(string url, long maximum, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await CopyAsync(url, buffer, maximum, null, null, token).ConfigureAwait(false);
        return buffer.ToArray();
    }
    // Streams to destination, enforcing the exact expected size, and returns the lowercase SHA-256.
    public async Task<string> DownloadAsync(string url, Stream destination, long expectedSize, IProgress<long>? progress, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long written = await CopyAsync(url, destination, expectedSize, hash, progress, token).ConfigureAwait(false);
        if (written != expectedSize) throw new InvalidDataException("The download was incomplete.");
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private async Task<long> CopyAsync(string url, Stream destination, long maximum, IncrementalHash? hash, IProgress<long>? progress, CancellationToken token)
    {
        var current = new Uri(url);
        if (!url.StartsWith(ProductInfo.Releases + "/download/", StringComparison.Ordinal)) throw new InvalidDataException("Downloads are limited to this project's GitHub releases.");
        for (int hop = 0; hop < 5; hop++)
        {
            if (!UpdatePackage.AllowedHost(current)) throw new InvalidDataException("The download was redirected outside GitHub.");
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.UserAgent.ParseAdd(userAgent);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var location = response.Headers.Location ?? throw new InvalidDataException("GitHub sent an incomplete redirect.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maximum) throw new InvalidDataException("The download is larger than expected.");
            using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            byte[] buffer = new byte[81920]; long total = 0; int read;
            while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
            {
                total += read; if (total > maximum) throw new InvalidDataException("The download is larger than expected.");
                hash?.AppendData(buffer, 0, read);
                await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                progress?.Report(total);
            }
            return total;
        }
        throw new InvalidDataException("GitHub redirected the download too many times.");
    }
}
