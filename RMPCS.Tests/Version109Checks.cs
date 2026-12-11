using System.Security.Cryptography;
using System.Text;
using RMPCS.Core;

// v1.0.9: Install update accepts a release only when its SHA256SUMS.txt is signed with the offline release key.
// Uses throwaway keys; the real private key never appears in tests.
internal static class Version109Checks
{
    internal static void Run(Action<bool, string> check)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        byte[] sums = Encoding.ASCII.GetBytes(new string('a', 64) + "  RMPCS-Setup-1.0.9-x64.exe\n");
        string Sign(string tag, byte[] data) => Convert.ToBase64String(key.SignData(UpdateSignature.Payload(tag, data), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        string good = Sign("v1.0.9", sums);

        check(UpdateSignature.Verify("v1.0.9", sums, good, publicKey) && UpdateSignature.Verify("v1.0.9", sums, good + "\n", publicKey), "a checksum list signed with the release key verifies");
        byte[] changed = (byte[])sums.Clone(); changed[0] = (byte)'b';
        check(!UpdateSignature.Verify("v1.0.9", changed, good, publicKey), "a changed checksum list fails the signature");
        check(!UpdateSignature.Verify("v1.0.10", sums, good, publicKey), "a signature can't be reused for another release tag");
        using (var other = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            check(!UpdateSignature.Verify("v1.0.9", sums, good, Convert.ToBase64String(other.ExportSubjectPublicKeyInfo())), "a signature from another key fails");
        check(!UpdateSignature.Verify("v1.0.9", sums, good, UpdateSignature.PublicKey), "throwaway test keys don't verify against the real release key");
        foreach (string bad in new[] { "", "   ", "not base64!", Convert.ToBase64String(new byte[63]), Convert.ToBase64String(new byte[64]), new string('A', UpdateSignature.MaximumBytes + 4) })
            check(!UpdateSignature.Verify("v1.0.9", sums, bad, publicKey), "empty, malformed, wrong-length or oversized signatures are refused without errors");
        check(!UpdateSignature.Verify("v1.0.9", new byte[UpdatePackage.MaximumSumsBytes + 1], good, publicKey), "an oversized checksum list is refused");

        using (var real = ECDsa.Create())
        {
            real.ImportSubjectPublicKeyInfo(Convert.FromBase64String(UpdateSignature.PublicKey), out int read);
            check(real.KeySize == 256 && read == Convert.FromBase64String(UpdateSignature.PublicKey).Length && real.ExportParameters(false).Curve.Oid.Value == "1.2.840.10045.3.1.7", "the built-in release key is a complete P-256 public key");
        }
        check(Encoding.UTF8.GetString(UpdateSignature.Payload("v1.0.9", [])) == "remicks/RMPCS-Windows update signature v1\nv1.0.9\n", "the signed text names this repository and the release tag");
        string? scriptPath = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && scriptPath is null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Sign-Release.ps1"))) scriptPath = Path.Combine(dir.FullName, "Sign-Release.ps1");
        string script = scriptPath is null ? "" : File.ReadAllText(scriptPath);
        check(script.Contains("$Repo = 'remicks/RMPCS-Windows'") && script.Contains("\"$Repo update signature v1`n$Tag`n\"") && script.Contains("'IeeeP1363FixedFieldConcatenation'"), "the signing script signs the same text and format RMPCS checks");
        check(!script.Contains("BEGIN PRIVATE KEY") && !script.Contains("ConvertTo-SecureString"), "the signing script holds no key material");

        string tag = "v1.0.9";
        ReleaseAsset Asset(string name) => new(name, UpdatePackage.AssetUrl(tag, name), 100);
        var unsigned = new ReleaseOffer(tag, ProductInfo.Releases + "/tag/" + tag, "", new ReleaseVersion(1, 0, 9, ""), false, [Asset("RMPCS-Setup-1.0.9-x64.exe"), Asset(UpdatePackage.SumsName)]);
        bool refused = false; try { UpdatePackage.Select(unsigned); } catch (InvalidDataException) { refused = true; }
        check(refused, "a release without SHA256SUMS.txt.sig can't be installed in-app");
        var signed = unsigned with { Assets = [.. unsigned.Assets!, Asset(UpdateSignature.FileName)] };
        check(UpdatePackage.Select(signed).Signature.Name == "SHA256SUMS.txt.sig", "a signed release offers its signature for checking");
    }
}
