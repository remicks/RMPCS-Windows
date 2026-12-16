using RMPCS.Core;

internal static class PresentationChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(FontCatalog.Names.SequenceEqual(SuiteAppearance.SuiteAppearanceCatalog.BundledFonts.Concat(SuiteAppearance.SuiteAppearanceCatalog.WindowsFonts))&&
            FontCatalog.Names.Count==26&&FontCatalog.LicenseIds.Count==20&&FontCatalog.Normalize("https://example.test/font.ttf")=="Barlow"&&FontCatalog.Normalize(null)=="Barlow",
            "all twenty bundled and six Windows font choices are allowlisted, never paths or URLs");
        check(ThemeCatalog.Presets.Count==53&&ThemeCatalog.Presets.All(p=>SuiteAppearance.SuiteAppearanceCatalog.Themes.Any(t=>p.Name==t.Name&&p.Hex==t.Accent)),
            "RMPCS consumes the exact fifty-three shared theme names and accents");
        check(new AppPreferences() is {AccentName:"Crimson Red",UiFont:"Barlow",ThemeMode:"System"}&&ThemeCatalog.Wallpaper("Crimson Red") is null,
            "RMPCS keeps its original initial appearance without background decoration");
        check(ThemeCatalog.Presets.Count(p=>ThemeCatalog.Wallpaper(p.Name) is not null)==4&&ThemeCatalog.WallpaperOpacity(true)==.12&&ThemeCatalog.WallpaperOpacity(false)==.08,
            "only four bundled botanical palettes have wallpaper, protected by the shared scrim");
        foreach (string family in FontCatalog.Names)
        {
            var preference = new AppPreferences { UiFont = family };
            check(AppPreferences.Parse(preference.ToJson()).UiFont == family, "font choice persists: " + family);
            check(new PreferenceUndo(new(), preference).Restore(preference) == new AppPreferences(), "font choice participates in preference undo: " + family);
        }
        foreach (var preset in ThemeCatalog.Presets)
        foreach (bool dark in new[] { false, true })
        {
            var palette = ThemeCatalog.Surfaces(preset.Name, dark);
            var preference = new AppPreferences { AccentName = preset.Name, ThemeMode = dark ? "Dark" : "Light" };
            check(AppPreferences.Parse(preference.ToJson()) == preference, "coordinated theme persists: " + preset.Name);
            foreach (string surface in new[] { palette.Window, palette.Surface, palette.Raised, palette.Hover, palette.Selection })
                check(ThemeCatalog.Contrast(palette.Text, surface) >= 4.5 && ThemeCatalog.Contrast(palette.Muted, surface) >= 4.5, "body and secondary text retain contrast: " + preset.Name + (dark ? " Dark" : " Light") + " " + surface);
            // Original accent-only RMPCS profiles retain their established non-text chrome.
            if(preset.Name is not ("Midnight Purple" or "Electric Blue" or "Neon Cyan" or "Emerald Green" or "Crimson Red" or "Sunset Orange" or "Hot Pink" or "Gold"))
                check(ThemeCatalog.Contrast(palette.Border, palette.Surface) >= 3 && ThemeCatalog.Contrast("#FFFFFF", palette.SwitchOff) >= 3, "control edges and off-state switch thumb remain distinct: " + preset.Name);
            if(ThemeCatalog.Wallpaper(preset.Name) is not null)
            {
                var (r,g,b)=ThemeCatalog.Components(palette.Window);double opacity=ThemeCatalog.WallpaperOpacity(dark);
                foreach(int end in new[]{0,255})
                {
                    int Mix(int value)=>(int)Math.Round(value+(end-value)*opacity);
                    string backing=ThemeCatalog.Rgb(Mix(r),Mix(g),Mix(b));
                    check(ThemeCatalog.Contrast(palette.Text,backing)>=4.5&&ThemeCatalog.Contrast(palette.Muted,backing)>=4.5&&
                        ThemeCatalog.Contrast(ThemeCatalog.PreviewAccentText(preset.Hex,palette,true,dark),backing)>=4.5,
                        "botanical wallpaper extreme retains readable body, secondary and accent copy: "+preset.Name);
                }
            }
            check(ThemeCatalog.Contrast(ThemeCatalog.ReadableAccent(preset.Hex, palette.Surface), palette.Surface) >= 4.5, "accent text adapts to the coordinated surface: " + preset.Name);
        }
        var history = new SectionHistory("Health");
        check(!history.CanGoBack && history.Back() is null, "Back on the initial page is inert");
        history.Visit("Health"); history.Visit("arbitrary-command");
        check(!history.CanGoBack, "duplicate and unknown navigation entries cannot create actions or history");
        history.Visit("Maintenance"); history.Visit("Settings"); history.Visit("Results");
        check(history.Back() == "Settings" && history.Back() == "Maintenance" && history.Back() == "Health" && !history.CanGoBack, "Back traverses sections and results in reverse order without replaying visits");
        history.Visit("Help"); history.Visit("Health"); history.Back(); history.Visit("Diagnostics");
        check(history.Back() == "Help" && history.Back() == "Health", "new navigation after Back follows the visited branch");
        for (int i = 0; i < 1000; i++) history.Visit(i % 2 == 0 ? "Help" : "Health");
        int count = 0; while (history.Back() is not null) count++;
        check(count == 64, "navigation memory is bounded");
    }
}
