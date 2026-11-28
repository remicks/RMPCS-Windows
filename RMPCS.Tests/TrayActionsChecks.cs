using RMPCS.Core;
internal static class TrayActionsChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var catalog = TrayActions.Catalog;
        check(catalog.Count >= 75 && catalog.Select(a => a.Key).Distinct().Count() == catalog.Count && catalog.All(a => TrayActions.Categories.Contains(a.Category)), "the tray catalog offers a large set of uniquely keyed actions in known categories");
        check(TrayActions.Categories.All(c => catalog.Count(a => a.Category == c) >= 4), "every tray category has several actions to choose from");
        check(catalog.Where(a => a.Kind == TrayActionKind.Program).All(a => (a.Target.StartsWith("System32:", StringComparison.Ordinal) || a.Target.StartsWith("Windows:", StringComparison.Ordinal)) && !a.Target.Contains("..") && !a.Target.Contains('/')), "built-in programs resolve only inside System32 or the Windows folder");
        check(catalog.Where(a => a.Kind == TrayActionKind.Uri).All(a => a.Target is "ms-screenclip:" or "windowsdefender:" || a.Target.StartsWith("ms-settings:", StringComparison.Ordinal)), "built-in links are fixed Windows settings and system URIs");
        check(catalog.Where(a => a.Category == "Power & session" && a.Key is not ("power.lock" or "power.displayoff")).All(a => a.Confirm == TrayConfirm.Power) && TrayActions.Find("quick.recyclebin")!.Confirm == TrayConfirm.Always, "power and sign-out actions ask first, and emptying the Recycle Bin always asks");
        check(!TrayActions.NeedsConfirmation(TrayActions.Find("power.restart")!, false) && TrayActions.NeedsConfirmation(TrayActions.Find("power.restart")!, true) && TrayActions.NeedsConfirmation(TrayActions.Find("quick.recyclebin")!, false), "turning off power confirmations never skips the Recycle Bin confirmation");

        check(TrayActions.ValidateCustom("Tool", @"C:\Tools\app.exe", "--fast") is null && TrayActions.ValidateCustom("Folder", @"D:\Games", "") is null && TrayActions.ValidateCustom("Site", "https://example.org/page", "") is null, "local programs, folders and https links are accepted as custom commands");
        foreach (var (path, args, what) in new[] { (@"\\server\share\app.exe", "", "network path"), (@"tools\app.exe", "", "relative path"), (@"\\?\C:\app.exe", "", "extended path"), ("http://example.org", "", "plain http"),
            ("file:///C:/x.exe", "", "file URI"), (@"C:\Tools\..\Windows\cmd.exe", "", "parent traversal"), ("C:\\a\"b.exe", "", "quote"), (@"C:\app.exe", "a\nb", "line break in arguments"), ("https://user:pw@example.org", "", "credentials in link"), ("https://example.org", "x", "arguments for a link"), (@"C:\a|b.exe", "", "pipe") })
            check(TrayActions.ValidateCustom("X", path, args) is not null, "custom commands reject " + what);
        check(TrayActions.ValidateCustom("", @"C:\a.exe", "") is not null && TrayActions.ValidateCustom(new string('n', 49), @"C:\a.exe", "") is not null && TrayActions.ValidateCustom("X", "C:\\" + new string('a', 300), "") is not null && TrayActions.ValidateCustom("X", @"C:\a.exe", new string('a', 600)) is not null, "custom names, paths and arguments are length-limited");

        var good = new TrayCustomCommand("0123456789ab", " My tool\u202e ", @"C:\Tools\app.exe", "--x");
        var menu = new TrayMenuPreferences { Items = [new("win.taskmgr", "Tools"), new("custom:0123456789ab", " Tools "), new("power.sleep", ""), new("win.taskmgr", "Other"), new("not.a.key", ""), new("custom:ffffffffffff", "")],
            Custom = [good, good with { Id = "BAD" }, good with { Id = "aaaaaaaaaaaa", Path = @"\\server\x" }] }.Normalize();
        check(menu.Custom.Length == 1 && menu.Custom[0].Name == "My tool", "invalid custom commands are dropped and names are cleaned");
        check(menu.Items.Select(i => i.Action).SequenceEqual(["win.taskmgr", "custom:0123456789ab", "power.sleep"]) && menu.Items[1].Submenu == "Tools", "unknown, dangling and duplicate menu entries are dropped and submenu names trimmed");
        var big = new TrayMenuPreferences { Items = TrayActions.Catalog.Select(a => new TrayMenuEntry(a.Key, new string('s', 50))).ToArray() }.Normalize();
        check(big.Items.Length == TrayActions.MaximumItems && big.Items.All(i => i.Submenu.Length == TrayActions.MaximumSubmenu), "menus are capped at 40 items and submenu names at 32 characters");

        var layout = TrayActions.Layout(menu);
        check(layout.Count == 2 && layout[0] is TrayMenuGroup { Name: "Tools" } g && g.Actions.Select(a => a.Key).SequenceEqual(["win.taskmgr", "custom:0123456789ab"]) && layout[1] is TrayMenuAction { Action.Key: "power.sleep" }, "items sharing a submenu name are nested together where the submenu first appears");
        check(TrayActions.Layout(menu with { Enabled = false }).Count == 0, "turning the custom tray menu off removes every added item");
        var recommended = TrayActions.Layout(new TrayMenuPreferences());
        check(recommended.Count == 3 && recommended.All(n => n is TrayMenuGroup) && recommended.OfType<TrayMenuGroup>().Sum(x => x.Actions.Count) == 11, "the recommended starter menu nests eleven actions in three submenus");

        var copy = new TrayMenuPreferences { Items = menu.Items.ToArray(), Custom = menu.Custom.ToArray() };
        check(copy == menu && copy.GetHashCode() == menu.GetHashCode() && copy with { ConfirmPower = false } != menu, "tray menus compare by content, so saving and undo detect real changes");
        var prefs = new AppPreferences { TrayMenu = menu }.Normalize();
        check(AppPreferences.Parse(prefs.ToJson()) == prefs && AppPreferences.Parse("{}") == new AppPreferences() && new AppPreferences().TrayMenu == new TrayMenuPreferences().Normalize(), "tray menus round-trip with preferences and older preferences receive the recommended menu");
        var full = new AppPreferences { TrayMenu = new TrayMenuPreferences { Items = Enumerable.Range(0, 16).Select(i => new TrayMenuEntry("custom:" + i.ToString("x12"), new string('s', 32))).Concat(TrayActions.Catalog.Take(24).Select(a => new TrayMenuEntry(a.Key, new string('s', 32)))).ToArray(),
            Custom = Enumerable.Range(0, 16).Select(i => new TrayCustomCommand(i.ToString("x12"), new string('n', 48), "C:\\" + new string('p', 250), new string('a', 512))).ToArray() } }.Normalize();
        check(full.TrayMenu.Items.Length == 40 && full.TrayMenu.Custom.Length == 16 && AppPreferences.Parse(full.ToJson()) == full && PreferenceUndo.Parse(new PreferenceUndo(new AppPreferences(), full).ToJson()).Restore(full) == new AppPreferences(), "a maximum-size tray menu still saves, loads and undoes within the preference limits");
    }
}
