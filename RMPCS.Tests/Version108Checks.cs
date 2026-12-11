using System.Diagnostics;
using RMPCS.Core;

// v1.0.8: copying RMPCS's own files out of the old per-user folder must refuse folder links. Uses a private
// temporary folder and a directory junction inside it; nothing else is touched.
internal static class Version108Checks
{
    internal static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "rmpcs-108-" + Guid.NewGuid().ToString("N"));
        string legacy = Path.Combine(root, "legacy"), target = Path.Combine(root, "target"), outside = Path.Combine(root, "outside"), linked = Path.Combine(legacy, "Logs");
        Directory.CreateDirectory(legacy); Directory.CreateDirectory(target); Directory.CreateDirectory(outside);
        try
        {
            File.WriteAllText(Path.Combine(legacy, "health-history.json"), "{}");
            check(LegacyFiles.Copy(Path.Combine(legacy, "health-history.json"), legacy, Path.Combine(target, "health-history.json"), 1000) && File.ReadAllText(Path.Combine(target, "health-history.json")) == "{}", "a file from the old folder is copied to the protected folder");
            check(!LegacyFiles.Copy(Path.Combine(legacy, "health-history.json"), legacy, Path.Combine(target, "health-history.json"), 1000), "an existing copy is never overwritten");
            File.WriteAllText(Path.Combine(legacy, "big.json"), new string('x', 2000));
            check(!LegacyFiles.Copy(Path.Combine(legacy, "big.json"), legacy, Path.Combine(target, "big.json"), 1000) && !File.Exists(Path.Combine(target, "big.json")) && !File.Exists(Path.Combine(target, "big.json.tmp")), "oversized files are skipped and leave nothing behind");
            check(!LegacyFiles.Copy(Path.Combine(legacy, "missing.json"), legacy, Path.Combine(target, "missing.json"), 1000), "missing files are skipped");

            File.WriteAllText(Path.Combine(outside, "secret.txt"), "not ours");
            using (var junction = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{linked}\" \"{outside}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!) junction.WaitForExit();
            bool made = Directory.Exists(linked) && (File.GetAttributes(linked) & FileAttributes.ReparsePoint) != 0;
            check(made, "fixture junction was created");
            check(!LegacyFiles.Copy(Path.Combine(linked, "secret.txt"), linked, Path.Combine(target, "secret.txt"), 1000) && !File.Exists(Path.Combine(target, "secret.txt")), "a file reached through a folder link is not copied");
            check(!LegacyFiles.Copy(Path.Combine(linked, "secret.txt"), legacy, Path.Combine(target, "secret2.txt"), 1000), "a link inside the old folder can't lead outside it");
            check(!LegacyFiles.Delete(Path.Combine(linked, "secret.txt"), legacy) && File.Exists(Path.Combine(outside, "secret.txt")), "deleting through a folder link is refused and the outside file stays");

            File.WriteAllText(Path.Combine(legacy, "update-handoff.json"), "{}");
            check(LegacyFiles.Delete(Path.Combine(legacy, "update-handoff.json"), legacy) && !File.Exists(Path.Combine(legacy, "update-handoff.json")), "the old update note is removed through a checked handle");
            check(!LegacyFiles.Delete(Path.Combine(legacy, "update-handoff.json"), legacy), "deleting a file that's already gone reports nothing removed");
        }
        finally
        {
            if (Directory.Exists(linked)) Directory.Delete(linked); // removes the junction only
            Directory.Delete(root, true);
        }
    }
}
