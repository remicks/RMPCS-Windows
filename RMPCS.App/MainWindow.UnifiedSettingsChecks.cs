using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal int VerifyUnifiedSettingsUi(string? fixturePath=null)
    {
        if (!TestMode || IsVisible) throw new InvalidOperationException("Use a hidden instance in test mode.");
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException(message);
            checks++;
        }
        var original = preferences;
        var e = new RoutedEventArgs();
        Check(new[] { SettingsGeneral, SettingsWindow, SettingsAppearance, SettingsUpdates, SettingsAdvanced }
            .Select(x => SettingsPanel.Children.IndexOf(x)).SequenceEqual(
                new[] { SettingsGeneral, SettingsWindow, SettingsAppearance, SettingsUpdates, SettingsAdvanced }
                    .Select(x => SettingsPanel.Children.IndexOf(x)).Order()), "settings category order");
        Check(Grid.GetRow(SettingsScroll) < Grid.GetRow(SettingsSaveFooter) && SettingsSaveFooter.Parent == SettingsLayout,
            "save footer is pinned outside the scroll area");
        var bounds = new Size(430, 450);
        SettingsLayout.Measure(bounds);
        SettingsLayout.Arrange(new Rect(bounds));
        var footerBounds = SettingsSaveFooter.TranslatePoint(new Point(), SettingsLayout);
        Check(SettingsSaveFooter.ActualHeight > 0 && footerBounds.Y + SettingsSaveFooter.ActualHeight <= bounds.Height + 1 &&
            SettingsScroll.ActualHeight < bounds.Height && SettingsScroll.ActualHeight > 0, "compact bounds keep settings scrolling and the footer in view");
        var keyboardButtons = SettingsLayout.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().ToArray();
        Check(keyboardButtons.Length == 5 && keyboardButtons.All(button => button.Focusable && button.IsTabStop && (button.Content as string)?.Contains('_') == true),
            "all categories remain keyboard focusable and have access keys");
        Check(System.Windows.Automation.AutomationProperties.GetHeadingLevel(SettingsUpdates) == System.Windows.Automation.AutomationHeadingLevel.Level2 &&
            System.Windows.Automation.AutomationProperties.GetLiveSetting(UpdateStatus) == System.Windows.Automation.AutomationLiveSetting.Polite,
            "update heading and status carry accessibility metadata");
        UpdatesSection.IsExpanded = false;
        JumpSettings_Click(new Button { Tag = "SettingsUpdates" }, e);
        Check(UpdatesSection.IsExpanded, "category key opens Updates");
        Check(AccentChoice.Items.Count==54&&FontChoice.Items.Count==26&&AppearanceSample.Child is Grid,
            "all shared themes and font choices populate the existing Appearance editor and inert preview card");
        AccentChoice.SelectedItem="AMOLED Black";
        Check(AppearancePreview().ThemeMode=="Dark"&&preferences==original,"explicit dark preset changes only its draft");
        AccentChoice.SelectedItem="Arctic Day";
        Check(AppearancePreview().ThemeMode=="Light"&&preferences==original,"light-preferring preset changes only its draft");
        FontChoice.SelectedItem="Inter";
        Check(AppearancePreview().UiFont=="Inter"&&preferences==original&&FontFamily.Source==FontManager.Family("Inter").Source,
            "bundled font applies immediately to the never-shown app without saving");
        foreach(string theme in new[]{"Grandaddy Purple","Kush After Dark","Northern Lights Out","Sour Diesel"})
        foreach(string mode in new[]{"Light","Dark"})
        {
            ThemeModeChoice.SelectedItem=mode;AccentChoice.SelectedItem=theme;
            var wallpaper=Application.Current.Resources["WallpaperBrush"];
            Check(SystemParameters.HighContrast ? ReferenceEquals(wallpaper,System.Windows.Media.Brushes.Transparent) :
                wallpaper is System.Windows.Media.ImageBrush image&&image.ImageSource is System.Windows.Media.Imaging.BitmapImage bitmap&&
                bitmap.UriSource.OriginalString.EndsWith(ThemeCatalog.Wallpaper(theme)!,StringComparison.Ordinal)&&image.Opacity==ThemeCatalog.WallpaperOpacity(mode=="Dark"),
                "bundled wallpaper, High Contrast and common scrim follow the live preview: "+theme+" "+mode);
        }
        if(fixturePath is not null)
        {
            void Snapshot(string name,string mode)
            {
                ThemeModeChoice.SelectedItem=mode;AccentChoice.SelectedItem=name;FontChoice.SelectedItem="Inter";
                MainTabs.SelectedIndex=5;
                AppearanceSection.IsExpanded=true;
                var root=(FrameworkElement)Content;
                var size=new Size(1180,760);
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                SettingsScroll.ScrollToVerticalOffset(SettingsScroll.VerticalOffset+AppearanceSection.TranslatePoint(new Point(),SettingsScroll).Y-8);
                root.UpdateLayout();
                var image=new System.Windows.Media.Imaging.RenderTargetBitmap(1180,760,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                var visual=new System.Windows.Media.DrawingVisual();
                using(var draw=visual.RenderOpen())
                {
                    draw.DrawRectangle(Background,null,new Rect(size));
                    draw.DrawRectangle(new System.Windows.Media.VisualBrush(root){Stretch=System.Windows.Media.Stretch.Fill},null,new Rect(size));
                }
                image.Render(visual);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                string file=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fixturePath))!,
                    "RMPCS-"+name.Replace(' ','-')+"-"+mode+"-Inter.png");
                using var output=File.Create(file);png.Save(output);
            }
            Snapshot("Grandaddy Purple","Dark");
            Snapshot("Arctic Day","Light");
        }
        DiscardSettings_Click(this,e);
        Check(AccentChoice.SelectedItem as string==original.AccentName&&FontChoice.SelectedItem as string==original.UiFont&&
            ThemeModeChoice.SelectedItem as string==original.ThemeMode&&preferences==original,"discard restores prior theme, mode and font");
        SetPreviewAccent(FamilyPalette.Parse("""{"format":"family-palette","version":1,"accent":"#4d7e95"}"""u8.ToArray()));
        Check(AppearancePreview().CustomAccent == "#4D7E95" && preferences == original, "palette import previews and does not save");
        WindowsStartupChoice.IsChecked = !WindowsStartupChoice.IsChecked;
        StartInTray_Click(this, e);
        CloseToTrayChoice.IsChecked = !original.CloseToTray;
        DiscardSettings_Click(this, e);
        Check(preferences == original && !WindowsStartupChanged() && !startInTrayEdited &&
            CloseToTrayChoice.IsChecked == original.CloseToTray && CustomAccentHex.Text == original.CustomAccent, "discard resets all drafts");
        SetPreviewAccent("#2255AA");
        SavePreferences_Click(this, e);
        Check(preferences.CustomAccent == "#2255AA" && preferences.AccentName == "Custom", "Save applies preview in test mode");
        ResetAppearancePreview_Click(this, e);
        Check(AppearancePreview().AccentName == new AppPreferences().AccentName && preferences.CustomAccent == "#2255AA",
            "reset appearance is only a preview");
        DiscardSettings_Click(this, e);
        Check(AppearancePreview().CustomAccent == "#2255AA", "discard rolls back an appearance reset");
        HelpSearch.Text = "accent palette";
        Check(HelpResults.SelectedItem is HelpArticle { Section: "AppearanceSection" }, "offline palette help includes a deep link");
        SettingsSearchBox.Text = "start in tray";
        Check(SettingsSearchList.Visibility == Visibility.Visible && SettingsSearchList.SelectedItem is SettingEntry { Name: "Start in tray" },
            "offline settings search ranks the actual control before description-only matches");
        InstallationSection.IsExpanded = false;
        Check(JumpToSelectedSetting() && InstallationSection.IsExpanded && SettingsSearchBox.Text.Length == 0,
            "search activation opens its precise section and clears transient results");
        SettingsSearchBox.Text = "unmatched-synthetic-setting";
        Check(!JumpToSelectedSetting() && SettingsSearchStatus.Text == "No matching settings.", "unmatched settings search cannot jump");
        SettingsSearchBox.Clear();

        WindowsStartupChoice.IsChecked = true;
        StartupOptions_Changed(this, e);
        Check(StartupPlanPreview.Text.Contains("After saving: this Windows user") && StartupPlanPreview.Text.Contains("next sign-in") && loadedStartup is { Enabled: false },
            "startup preview projects a pending change without changing the loaded registration");
        WindowsStartupScope.SelectedIndex = 1;
        Check(StartupPlanPreview.Text.Contains("all Windows users") && StartupPlanPreview.Text.Contains("not available"),
            "portable fixture previews all-user startup as unavailable");
        DiscardSettings_Click(this, e);
        Check(StartupPlanPreview.Text.Contains("After saving: off"), "discard restores the original startup preview");

        var originalRegistration = loadedStartup;
        loadedStartup = new AppStartupState(true, true, false, true, true);
        WindowsStartupChoice.IsChecked = true;
        WindowsStartupScope.SelectedIndex = 1;
        RefreshStartupPlanPreview();
        Check(StartupPlanPreview.Text.Contains("this Windows user, all Windows users, legacy sign-in task") &&
            StartupPlanPreview.Text.Contains("stays as-is until reviewed"), "preview exposes legacy and duplicate registrations without changing them");
        loadedStartup = originalRegistration;
        RefreshStartupPlanPreview();

        RecordSuccessfulUpdateCheck(false, DateTimeOffset.Now);
        Check(UpdateChannelCard.Text.Contains("Stable only") && UpdateLastSuccessCard.Text.Contains("this session") && !UpdateLastSuccessCard.Text.EndsWith("none."),
            "the update card records a successful check for the saved channel");
        PreviewUpdatesChoice.IsChecked = true;
        PreviewUpdateChannel_Click(this, e);
        Check(UpdateChannelCard.Text.Contains("Pending: Stable + previews") && !preferences.IncludePrereleases,
            "an uncommitted channel appears as pending and does not replace the saved channel");
        SavePreferences_Click(this, e);
        Check(preferences.IncludePrereleases && UpdateLastSuccessCard.Text.EndsWith("none."),
            "changing saved channel does not borrow the old channel's successful check time");
        Check(!IsVisible, "no window shown");
        return checks;
    }
}
