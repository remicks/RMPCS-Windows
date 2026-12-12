using System.Security.Cryptography;
using System.Text;

namespace RMPCS.Core;

// Signed update checksums (v1.0.9). Each release's SHA256SUMS.txt is signed offline on the maintainer's PC with an
// ECDSA P-256 key that never goes to GitHub (see Sign-Release.ps1), and the signature is published as
// SHA256SUMS.txt.sig. Install update refuses a release whose checksum list doesn't verify against the public key
// below, so someone who only takes over the GitHub account can't publish an update that RMPCS installs.
// The signature vouches for the files the release workflow built: Sign-Release.ps1 checks that the draft was built
// from the checked-out commit and that its files match its checksum list, but it doesn't rebuild or compare the
// binaries. A compromised workflow, runner, SDK or dependency could still produce files that get signed.
// The signed text names this repository and the release tag, so a signature can't be reused for another release.
public static class UpdateSignature
{
    public const string FileName = UpdatePackage.SumsName + ".sig";
    public const int MaximumBytes = 1024;
    public const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE1DZ7vc8RWOeKifQ865oYaGml2pMqTtC6G5JmYEy7v5opF8LLXtfB6eZl1/LiLIJ00V8GzIlkGtYcbS79JbEKAQ==";

    // Must match Get-Payload in Sign-Release.ps1.
    public static byte[] Payload(string tag, byte[] sums) =>
        [.. Encoding.UTF8.GetBytes("remicks/RMPCS-Windows update signature v1\n" + tag + "\n"), .. sums];

    public static bool Verify(string tag, byte[] sums, string signature, string publicKey = PublicKey)
    {
        if (string.IsNullOrWhiteSpace(signature) || signature.Length > MaximumBytes || sums.Length > UpdatePackage.MaximumSumsBytes) return false;
        byte[] raw;
        try { raw = Convert.FromBase64String(signature.Trim()); }
        catch (FormatException) { return false; }
        if (raw.Length != 64) return false;
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
        return key.KeySize == 256 && key.VerifyData(Payload(tag, sums), raw, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    }
}
