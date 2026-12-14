using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v1.0.7. Fixture rows only: no folder is scanned, nothing is removed, no notice is shown
    // and no settings are written.
    internal int VerifyVersion107Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }

        // Duplicate keep-rules tick rows only.
        var fixture = new[] { new DuplicateRow(new("1", "g", @"C:\Users\Fixture\Downloads\a.jpg", @"C:\Users\Fixture\Pictures\a.jpg", 10)), new DuplicateRow(new("2", "g", @"C:\Users\Fixture\Pictures\b\a.jpg", @"C:\Users\Fixture\Pictures\a.jpg", 10)) };
        DuplicateFiles.ItemsSource = fixture; UpdateLayout();
        Check(DuplicateDownloadsButton.Content as string == "Check copies in Downloads" && DuplicateNewerButton.Content as string == "Keep the oldest", "Duplicate finder offers the keep-rule helpers");
        Check(ApplyDuplicateRule(r => r.File.Contains(@"\Downloads\"), "inside Downloads") == 1 && fixture[0].Selected && !fixture[1].Selected && FileToolsStatus.Text.Contains("1 of 2"), "A rule ticks matching extra copies and says how many are ticked");
        Check(ApplyDuplicateRule(_ => true, "for the check") == 2 && ApplyDuplicateRule(_ => false, null) == 0 && fixture.All(r => !r.Selected) && FileToolsStatus.Text.Contains("cleared"), "Rules add to the ticks and Clear checks removes them");
        DuplicateNewerButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Check(fixture.All(r => !r.Selected), "Keep the oldest leaves copies unticked when their times can't be read");
        DuplicateFiles.ItemsSource = null;
        Check(ApplyDuplicateRule(_ => true, "x") == 0 && FileToolsStatus.Text == "Scan for duplicates first.", "Rules need a scan first");

        // One Save button in Settings.
        Check(SaveSettingsButton.Content is string saveLabel && saveLabel.Replace("_", "").Equals("Save changes", StringComparison.Ordinal) && SettingsSaveFooter.Parent == SettingsLayout && !SettingsHasButton("Apply sidebar settings") && !SettingsHasButton("Apply tray menu") && !SettingsHasButton("Apply Windows startup"), "Settings has one Save settings button for the sidebar, tray menu and (since 1.0.8) Windows startup");

        // Update notices need a tray icon; isolated sessions have none, so nothing is shown.
        Check(UpdateNoticeText("v9.9.9") is null, "Isolated UI mode never shows an update notice");
        return checks;
    }

    private bool SettingsHasButton(string text)
    {
        bool found = false;
        void Walk(DependencyObject node)
        {
            if (found) return;
            if (node is System.Windows.Controls.Button { Content: string content } && content == text) { found = true; return; }
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) Walk(child);
        }
        Walk(this); return found;
    }
}
