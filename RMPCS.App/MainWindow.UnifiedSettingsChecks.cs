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
        Check(!IsVisible, "no window shown");
        return checks;
    }
}
