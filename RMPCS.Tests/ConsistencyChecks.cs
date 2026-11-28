using RMPCS.Core;
// Guards against Help and page text drifting away from the actual interface.
internal static class ConsistencyChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(PageCatalog.All.All(p => PageCatalog.Description(p.Key).Length is > 20 and < 100) && PageCatalog.Description("Results").Length > 0, "every page and the results view have a one-line description under the title");
        check(PageCatalog.All.Select(p => PageCatalog.Description(p.Key)).Distinct().Count() == PageCatalog.All.Count, "page descriptions are specific rather than one shared sentence");
        string help = string.Join("\n", HelpCatalog.Articles.Select(a => a.Title + " " + a.Body));
        foreach (string stale in new[] { "Select full batch", "Unlock widgets / disable click-through", "Show metrics as separate widgets", "Use result as baseline", "Cancel restart can", "informational preview", "eight LootDrop-inspired", "Drive optimization in the sidebar", "14 presets", "Settings > Sidebar choose", "right-click for Open/Exit" })
            check(!help.Contains(stale, StringComparison.Ordinal), "Help no longer uses an outdated label or claim: " + stale);
        check(FontCatalog.Names.Where(n => n != "Windows system").All(n => help.Contains(n, StringComparison.Ordinal)) && help.Contains("19 presets", StringComparison.Ordinal), "Help lists every bundled font and the current palette count");
        check(ThemeCatalog.Presets.Skip(8).All(p => help.Contains(p.Name, StringComparison.Ordinal)), "Help names every coordinated and minimal palette");
        check(HelpCatalog.Search("tray menu").Count > 0 && HelpCatalog.Search("wizard").Count > 0 && HelpCatalog.Search("Montserrat").Count > 0 && HelpCatalog.Search("Lilac Haze").Count > 0, "new features, fonts and palettes are findable in Help search");
    }
}
