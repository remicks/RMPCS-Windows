using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal int VerifyUnifiedSettingsUi()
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
