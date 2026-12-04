using RMPCS.Core;

// v1.0.3: one-step updates. The hand-off note lives in a private temporary folder; nothing is downloaded or run.
internal static class Version103Checks
{
    internal static void Run(Action<bool, string> check)
    {
        string temp = Path.Combine(Path.GetTempPath(), "RMPCS-103-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            string note = Path.Combine(temp, "RMPCS", "update-handoff.json");
            var now = DateTime.UtcNow;
            check(UpdateHandoff.Finish(note, "1.0.3", now) is null, "no hand-off note means nothing to report");
            UpdateHandoff.Write(note, "1.0.3", "1.0.4", now);
            check(UpdateHandoff.Finish(note, "1.0.4", now.AddMinutes(2)) == "Updated from 1.0.3 to 1.0.4." && !File.Exists(note), "a finished update is reported once and the note is removed");
            UpdateHandoff.Write(note, "1.0.3", "1.0.4", now);
            check(UpdateHandoff.Finish(note, "1.0.3", now.AddMinutes(2)) is string failed && failed.Contains("didn't finish") && failed.Contains("Install update"), "an update that didn't finish says so and how to retry");
            UpdateHandoff.Write(note, "1.0.3", "1.0.4", now.AddDays(-8));
            check(UpdateHandoff.Finish(note, "1.0.4", now) is null && !File.Exists(note), "old notes are discarded silently");
            File.WriteAllText(note, "not json");
            check(UpdateHandoff.Finish(note, "1.0.4", now) is null, "a damaged note is ignored");
            foreach(string invalid in new[]{"{\"From\":null,\"To\":\"1.0.4\",\"StartedUtc\":\""+now.ToString("O")+"\"}", "{\"From\":\"1.0.3\",\"To\":null,\"StartedUtc\":\""+now.ToString("O")+"\"}", "{\"From\":\"1.0.3\",\"To\":\"1.0.4\",\"StartedUtc\":\"9999-12-31T23:59:59.9999999Z\"}"})
            {
                File.WriteAllText(note,invalid);
                check(UpdateHandoff.Finish(note,"1.0.4",now) is null&&!File.Exists(note),"invalid hand-off fields and extreme timestamps cannot crash launch or claim success");
            }
            UpdateHandoff.Write(note, "1.0.3", "1.0.4", now);
            check(UpdateHandoff.Finish(note, "2.0.0", now) is null, "an unrelated version reports nothing");
            check(UpdateHandoff.SetupArgument == "--update", "setup is started in its update mode");
            check(UpdatePackage.SetupName("v1.0.4") == "RMPCS-Setup-1.0.4-x64.exe", "the update installs the release's own setup");
        }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
    }
}
