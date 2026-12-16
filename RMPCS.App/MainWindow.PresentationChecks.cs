using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal void VerifyPresentationUi(string output)
    {
        if (!TestMode) throw new InvalidOperationException("Presentation checks require an isolated test session.");
        VerifyStartupManagerUi(output+".startup.txt");
        int checks = 0;
        void Check(bool value, string label) { if (!value) throw new InvalidDataException(label); checks++; }
        var initial = preferences;
        var plan = SelectedPlan();
        Check(Grid.GetRow(ResultsPanel) == 0 && Grid.GetColumn(ResultsPanel) == 2, "Desktop activity is beside the tool page on the right");
        Check(!ActivityLogSection.IsExpanded && Activity.Text.Length == 0, "Idle activity log starts compact and empty");
        Check(ActivityLogSection.Header as string == "Activity log", "The themed log expander renders a plain readable header");
        var originalTray = tray;
        using (var syntheticTray = new TrayService(ShowFromTray, RequestExit, toggleWindow: ToggleWindowFromTray, notificationOverride: _ => true))
        {
            try
            {
                AttachTray(syntheticTray);
                Check(syntheticTray.Available, "Synthetic shell accepts the isolated notification icon");
                syntheticTray.HandleLeftButtonMessage(0x202); Check(!IsVisible, "One tray click hides the real main window");
                syntheticTray.HandleLeftButtonMessage(0x203); Check(!IsVisible, "Double-click down does not trigger an additional visibility change");
                syntheticTray.HandleLeftButtonMessage(0x202); Check(IsVisible && WindowState == WindowState.Normal, "The next tray click opens the real main window");
            }
            finally { tray = originalTray; ShowFromTray(); }
        }
        WindowsStartupChoice.IsChecked = true; StartupOptions_Changed(this, new RoutedEventArgs());
        Check(WindowsStartupScope.IsEnabled && StartupInTrayChoice.IsEnabled && WindowsStartupScope.Items.Count == 2, "Startup offers current-user and all-user scope with an independent tray choice");
        WindowsStartupChoice.IsChecked = false; StartupOptions_Changed(this, new RoutedEventArgs());
        Check(!WindowsStartupScope.IsEnabled && StartupInTrayChoice.IsEnabled, "Startup scope is disabled while Windows startup is off; Start in tray remains available");
        foreach (string name in FontCatalog.Names)
        {
            preferences = initial with { UiFont = name }; PutAppearanceControls(); ApplyPreferences(); UpdateLayout();
            Check(FontFamily.Source == FontManager.Family(name).Source && Activity.FontFamily.Source == FontFamily.Source, "Font choice reaches the window and output controls");
            if (FontCatalog.IsWindows(name))
            {
                string requested=name=="Windows system"?"Segoe UI Variable Text":name;
                var installed=Fonts.SystemFontFamilies.FirstOrDefault(family=>family.Source.Equals(requested,StringComparison.OrdinalIgnoreCase))
                    ?? Fonts.SystemFontFamilies.First(family=>family.Source.Equals("Segoe UI",StringComparison.OrdinalIgnoreCase));
                static IEnumerable<Uri> Glyphs(FontFamily family) => family.GetTypefaces()
                    .Select(face=>face.TryGetGlyphTypeface(out var glyph)&&glyph.FontUri.IsAbsoluteUri&&glyph.FontUri.Scheme!="pack"&&glyph.CharacterToGlyphMap.ContainsKey('A')?glyph.FontUri:null)
                    .OfType<Uri>();
                Check(FontFamily.Source.Equals(installed.Source,StringComparison.OrdinalIgnoreCase)&&Glyphs(FontFamily).Intersect(Glyphs(installed)).Any(),
                    "Windows font uses a native glyph from the installed named family or Segoe UI fallback: "+name+" ("+FontFamily.Source+" / "+installed.Source+")");
                continue;
            }
            foreach (var weight in new[] { FontWeights.Normal, FontWeights.SemiBold })
            {
                var face = new Typeface(FontFamily, FontStyles.Normal, weight, FontStretches.Normal);
                Check(face.TryGetGlyphTypeface(out var glyph) && glyph.FontUri.Scheme == "pack" && glyph.FamilyNames.Values.Contains(name), "Bundled font resolves from application resources without Windows installation: " + name);
            }
        }
        foreach (string family in FontCatalog.LicenseIds)
        {
            // The licence texts ship once, as files beside RMPCS.exe (no longer also embedded as resources).
            string license = Path.Combine(AppContext.BaseDirectory, $"OFL-{family}.txt");
            Check(File.Exists(license) && File.ReadAllText(license).Contains("SIL OPEN FONT LICENSE"), "Bundled font copyright/license text is packaged");
        }
        preferences = initial; PutAppearanceControls(); ApplyPreferences();
        FontChoice.SelectedItem = "Rajdhani"; UpdateLayout();
        Check(FontFamily.Source == FontManager.Family("Rajdhani").Source && preferences.UiFont == initial.UiFont, "Font selection previews without saving preferences");
        DiscardTheme_Click(this, new RoutedEventArgs());
        Check(FontFamily.Source == FontManager.Family(initial.UiFont).Source && FontChoice.SelectedItem as string == initial.UiFont, "Discard restores the saved font and selection");
        MainTabs.SelectedIndex = 0; UpdateLayout();
        var originalSelectedBrush = Application.Current.Resources["SelectedTextBrush"];
        Application.Current.Resources["SelectedTextBrush"] = Brushes.Yellow; UpdateLayout();
        Check(((TabItem)MainTabs.Items[0]).Foreground is SolidColorBrush foreground && foreground.Color != Colors.Yellow, "Selected navigation text colors do not leak into page content");
        Application.Current.Resources["SelectedTextBrush"] = originalSelectedBrush;
        MainTabs.SelectedIndex = 0; InitializeNavigation();
        Check(sectionHistory?.CanGoBack != true, "Back begins disabled in both layouts");
        MainTabs.SelectedIndex = 1; MainTabs.SelectedIndex = 5;
        Back_Click(this, new RoutedEventArgs()); Check(MainTabs.SelectedIndex == 1 && sectionHistory?.Current == "Maintenance", "Desktop Back returns to the previous section");
        Back_Click(this, new RoutedEventArgs()); Check(MainTabs.SelectedIndex == 0 && sectionHistory?.CanGoBack != true, "Back reaches the start without closing or hiding the window");
        preferences = initial with { SidebarEnabled = true }; PutSidebarControls(); ApplySidebarPreferences();
        MainTabs.SelectedIndex = 0; InitializeNavigation();
        SidebarPageChoice.SelectedValue = "Maintenance"; ShowSidebarResults();
        Check(sectionHistory?.Current == "Results", "Sidebar results are included in navigation history");
        Back_Click(this, new RoutedEventArgs()); Check(MainTabs.IsVisible && MainTabs.SelectedIndex == 1 && SidebarPageChoice.SelectedValue as string == "Maintenance", "Sidebar Back reveals the retained tool page");
        Back_Click(this, new RoutedEventArgs()); Check(MainTabs.SelectedIndex == 0 && sectionHistory?.CanGoBack != true, "Sidebar Back returns to overview without invoking Quit");
        preferences = initial; PutSidebarControls(); ApplySidebarPreferences();
        MainTabs.SelectedIndex = 5; UpdatesSection.IsExpanded = false; ShowUpdates_Click(this, new RoutedEventArgs());
        Check(UpdatesSection.IsExpanded, "Updates shortcut expands the grouped settings section");
        MainTabs.SelectedIndex = 1; UpdateLayout(); UserTemp.ApplyTemplate();
        Check(UserTemp.Template.FindName("Box", UserTemp) is Border { CornerRadius.TopLeft: 6 }, "Task checkbox uses the rounded theme template");
        MainTabs.SelectedIndex = 0; ActivityLogSection.IsExpanded = true; UpdateLayout(); Activity.ApplyTemplate();
        Check(Activity.Template.FindName("PART_ContentHost", Activity) is ScrollViewer, "Styled output retains WPF's editing/scroll host");
        Activity.Text = string.Join('\n', Enumerable.Range(1, 200).Select(i => $"Read-only fixture line {i}: Aa 0123456789"));
        Activity.Select(0, 9); Check(Activity.SelectedText == "Read-only" && Activity.IsReadOnly, "Styled read-only output remains selectable");
        Activity.ScrollToEnd(); UpdateLayout(); Check(Activity.VerticalOffset > 0, "Styled output supports long-report scrolling");
        if (MainTabs.Template.FindName("FunctionNavigation", MainTabs) is FrameworkElement nav && MainTabs.Template.FindName("PageFrame", MainTabs) is FrameworkElement frame)
        {
            var log = ResultsPanel.TranslatePoint(new Point(), this);
            double navBottom = nav.TranslatePoint(new Point(0, nav.ActualHeight), this).Y, frameBottom = frame.TranslatePoint(new Point(0, frame.ActualHeight), this).Y, frameRight = frame.TranslatePoint(new Point(frame.ActualWidth,0), this).X;
            double logBottom = ResultsPanel.TranslatePoint(new Point(0,ResultsPanel.ActualHeight),this).Y;
            Check(frameRight<=log.X && Math.Abs(frameBottom-logBottom)<2 && navBottom<=frameBottom, "Expanded activity sits to the right and aligns with the full-height page; navigation retains room for its footer");
        }
        else Check(false, "Desktop navigation and page frame are present");
        // v0.14.8 sections: present, read-only by default, and the update download stays off in test sessions.
        Check(!InstallUpdateButton.IsEnabled && DriveHealthText.Text == "Not checked yet." && DriveHealthText.IsReadOnly && StartupInventoryList.IsReadOnly && StartupInventoryList.Columns.Count == 3 && StartupInventoryWindowsTasks.IsChecked != true, "new update, drive health and startup sections start idle and read-only");
        var offer = new ReleaseOffer("v99.0.0", ProductInfo.Releases + "/tag/v99.0.0", "", new ReleaseVersion(99, 0, 0, ""), false, [new("RMPCS-Setup-99.0.0-x64.exe", UpdatePackage.AssetUrl("v99.0.0", "RMPCS-Setup-99.0.0-x64.exe"), 10), new(UpdatePackage.SumsName, UpdatePackage.AssetUrl("v99.0.0", UpdatePackage.SumsName), 90), new(UpdateSignature.FileName, UpdatePackage.AssetUrl("v99.0.0", UpdateSignature.FileName), 90)]);
        ResetUpdateDownload(offer with { Assets = [offer.Assets![0], offer.Assets[1]] }, true);
        Check(!updateNewer && (string)InstallUpdateButton.Content == "Install update" && DownloadStatus.Text.Contains(UpdateSignature.FileName), "a newer release without a signature doesn't offer Install update");
        ResetUpdateDownload(offer with { Assets = [offer.Assets![0], offer.Assets[2]] }, true);
        Check(!updateNewer && DownloadStatus.Text.Contains(UpdatePackage.SumsName), "an offer with a signature but no checksums cannot enable Install");
        ResetUpdateDownload(offer, true);
        Check(updateNewer && !InstallUpdateButton.IsEnabled && (string)InstallUpdateButton.Content == "Install v99.0.0" && DownloadStatus.Text.Contains("signed manifest"), "a newer release with a setup offers one-step install outside test sessions only");
        ResetUpdateDownload(null, false);
        Check(CrashDetailsButton.IsEnabled && CrashDetailsText.IsReadOnly && RestartStatusText.Text == "Not checked yet." && RestartStatusText.IsReadOnly && UsageResults.Text == "Not analyzed yet." && UsageResults.IsReadOnly &&
              IntegrityStatus.Text == "Not checked yet." && !IntegrityRepairButton.IsEnabled && MainTabs.Items.Count == AppPreferences.Pages.Length, "crash details, restart status, disk breakdown and installed-files sections start idle and read-only");
        Check(SelectedPlan() == plan && !busy && IsVisible, "Navigation and typography checks neither authorize maintenance nor exit the app");
        void Snapshot(string suffix)
        {
            UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(this);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.ChangeExtension(output, suffix + ".png")); encoder.Save(file);
        }
        Activity.Text = "[12:00:00] Example check started.\n[12:00:01] Read-only example result.\n[12:00:02] Complete. No changes made.";
        Status.Text = "Example check complete."; Snapshot("activity");
        OpenAppStartupSettings();
        Check(ActivityLogSection.IsExpanded && InstallationSection.IsExpanded, "Startup settings preserve the chosen activity view and expand the correct settings section");
        Snapshot("startup");
        File.WriteAllText(output, $"{checks} bundled-font, Back navigation and styled-control checks passed. No font installation, preferences, maintenance or network requests were made.\n");
    }
}
