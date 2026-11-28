using RMPCS.Core;
internal static class SetupWizardChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var at = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        SetupCompletion Record(SetupOutcome outcome) => new(SetupCompletion.CurrentVersion, outcome, at, "0.13.11");
        check(SetupWizardPolicy.OfferOnLaunch(false, null), "a new Windows identity with no saved preferences is offered the setup wizard");
        check(!SetupWizardPolicy.OfferOnLaunch(true, null), "existing users upgrading with saved preferences are not interrupted on launch");
        check(SetupWizardPolicy.OfferOnLaunch(true, Record(SetupOutcome.Later)) && SetupWizardPolicy.OfferOnLaunch(false, Record(SetupOutcome.Later)), "Later asks again at the next launch");
        check(!SetupWizardPolicy.OfferOnLaunch(false, Record(SetupOutcome.Skipped)) && !SetupWizardPolicy.OfferOnLaunch(false, Record(SetupOutcome.Completed)), "Skipped and Completed never auto-open the wizard");

        var saved = Record(SetupOutcome.Completed);
        check(SetupCompletion.Parse(saved.ToJson()) == saved, "completion records round-trip");
        check(SetupCompletion.Parse(null) is null && SetupCompletion.Parse("") is null && SetupCompletion.Parse("{not json") is null && SetupCompletion.Parse(new string(' ', 2000) + saved.ToJson()) is null, "missing, malformed and oversized completion records are ignored");
        check(SetupCompletion.Parse((saved with { Version = 99 }).ToJson()) is null && SetupCompletion.Parse((saved with { Version = 0 }).ToJson()) is null, "unknown completion-record versions are not trusted");
        check(SetupCompletion.Parse(saved.ToJson().Replace("\"Outcome\":0", "\"Outcome\":7")) is null && SetupCompletion.Parse((saved with { AppVersion = "" }).ToJson()) is null, "undefined outcomes and empty versions are rejected");

        var basis = new AppPreferences { SidebarEnabled = true, SidebarWidth = 440, CleanupAgeDays = 30, ExpandTechnicalDetails = true, Overlay = new OverlayPreferences { Enabled = true, IntervalSeconds = 5 }.Normalize() }.Normalize();
        var draft = SetupDraft.From(basis);
        check(draft.ApplyTo(basis) == basis, "an unchanged draft produces exactly the original preferences");
        var changed = draft with { ThemeMode = "Dark", AccentName = "Electric Blue", UiFont = "Lato", CloseToTray = false, StartPage = "Help", CheckUpdatesOnLaunch = true, ShowTechnicalNames = true, RestoreBeforeRepair = true };
        var after = changed.ApplyTo(basis);
        check(after.ThemeMode == "Dark" && after.AccentName == "Electric Blue" && after.UiFont == "Lato" && !after.CloseToTray && after.StartPage == "Help" && after.CheckUpdatesOnLaunch && after.ShowTechnicalNames && after.RestoreBeforeRepair, "draft choices are applied to the saved preferences");
        check(after.SidebarEnabled && after.SidebarWidth == 440 && after.CleanupAgeDays == 30 && after.ExpandTechnicalDetails && after.Overlay == basis.Overlay, "sidebar, cleanup age, detail expansion and overlay settings the wizard does not edit are preserved");
        check(new PreferenceUndo(basis, after).Restore(after) == basis, "Recovery undo reverses a saved wizard result in one step");
        var hostile = (draft with { ThemeMode = "Neon", AccentName = "<script>", UiFont = "../font", StartPage = "Registry" }).ApplyTo(basis);
        check(hostile.ThemeMode == "System" && hostile.AccentName == "Crimson Red" && hostile.UiFont == "Barlow" && hostile.StartPage == "Health", "unsupported draft values fall back to safe defaults");

        var review = SetupDraft.Review(basis, after);
        check(review.Count == 8 && review.Any(l => l.StartsWith("Theme: System → Dark", StringComparison.Ordinal)) && review.Any(l => l.Contains("Overview → Help")), "the review step lists each changed choice with friendly page names");
        check(SetupDraft.Review(basis, basis).Count == 0, "an unchanged draft reports no changes");
        check(SetupGuide.Steps.Select(s => s.Key).SequenceEqual(["Welcome", "Appearance", "Window", "Updates", "Safety", "Finish"]), "the wizard steps cover welcome, appearance, window, updates, safety and review in order");
    }
}
