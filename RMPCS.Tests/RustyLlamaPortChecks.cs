using RMPCS.Core;

// Features ported from RustyLlama: navigation icons, tray status, automatic-care pause and window options.
internal static class RustyLlamaPortChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var pages = FunctionTree.Roots.SelectMany(r => r.Children).ToArray();
        check(pages.All(p => p.Icon is { Length: 1 } icon && icon[0] is >= '' and <= '') && pages.Select(p => p.Icon).Distinct().Count() == pages.Length,
            "every navigation page has its own Fluent/MDL2 icon glyph");
        check(FunctionTree.Roots.All(r => r.Icon is null && r.Caption == r.Label.ToUpperInvariant()), "navigation groups are icon-free capital headers");

        check(TrayStatus.For(false, false, false) == TrayLook.Ready && TrayStatus.For(true, true, true) == TrayLook.Busy
            && TrayStatus.For(false, true, true) == TrayLook.Attention && TrayStatus.For(false, false, true) == TrayLook.Paused,
            "tray look precedence: running, then needs review, then paused, then ready");
        check(Enum.GetValues<TrayLook>().All(l => TrayStatus.Tip(l).StartsWith("Rusty's PC Toolkit • ", StringComparison.Ordinal) && TrayStatus.Tip(l).Length < 128)
            && Enum.GetValues<TrayLook>().Select(TrayStatus.Tip).Distinct().Count() == 4, "each tray look has a distinct tooltip within the shell limit");
        check(Enum.GetValues<CompletionNotice>().Count(TrayStatus.NeedsAttention) == 1 && TrayStatus.NeedsAttention(CompletionNotice.NeedsReview),
            "only runs that need review mark the tray icon");

        check(CarePause.Interpret(null) == false && CarePause.Interpret(0) == false && CarePause.Interpret(1) == true, "a missing or stored pause value is read as expected");
        check(CarePause.Interpret(2) is null && CarePause.Interpret("1") is null && CarePause.Interpret(1L) is null, "an unexpected pause value is unknown, so scheduled care skips");
        check(CarePause.SkippedMessage.Contains("No maintenance started") && CarePause.UnreadableMessage.Contains("No maintenance started"), "pause skips say that nothing ran");

        var bounds = new WindowBounds(-1920.5, 40, 1320, 820, true);
        check(WindowBounds.Parse(bounds.Format()) == bounds && WindowBounds.Parse(new WindowBounds(10, 20, 960, 620, false).Format())!.Maximized == false,
            "window bounds round-trip, including a left monitor and the maximized flag");
        check(new[] { null, "", "1,2,3,4", "1,2,300,200,huge", "0,0,100,620,normal", "0,0,960,100,normal", "NaN,0,960,620,normal", "0,0,Infinity,620,normal", "99999,0,960,620,normal", new string('1', 121) }
            .All(text => WindowBounds.Parse(text) is null), "corrupt or impossible window bounds are ignored");
        check(WindowBounds.Parse("1,2,960.5,620,normal") is { Width: 960.5 }, "window bounds use invariant decimals");

        var defaults = new AppPreferences();
        check(defaults.ShowTaskbarButton && !defaults.ConfirmExit && defaults.RememberWindow, "new window options default to taskbar on, no exit prompt, remember size");
        var legacy = AppPreferences.Parse("{\"CloseToTray\":false}");
        check(legacy.ShowTaskbarButton && !legacy.ConfirmExit && legacy.RememberWindow && !legacy.CloseToTray, "preferences saved by earlier versions keep the new defaults");
        var changed = defaults with { ShowTaskbarButton = false, ConfirmExit = true, RememberWindow = false };
        check(AppPreferences.Parse(changed.ToJson()) == changed.Normalize(), "window options survive save and load");
    }
}
