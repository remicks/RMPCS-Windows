using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v1.0.1 previous Windows files and old installers. Fixture rows only: no folder is measured,
    // no Downloads folder or app list is read, Settings is not opened and nothing is recycled.
    internal int VerifyVersion101Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Maintenance");RevealToolTab(PreviousWindowsButton); UpdateLayout();
        Check(PreviousWindowsButton.IsVisible && StorageSettingsButton.IsVisible && PreviousWindowsText.IsReadOnly && PreviousWindowsText.Text == "Not checked yet.", "Previous Windows files appear on Clean up & repair, read-only and not yet checked");
        PreviousWindows_Click(this, new()); StorageSettings_Click(this, new());
        Check(PreviousWindowsText.Text == "Not checked yet." && !busy, "Isolated UI mode never measures folders or opens Settings");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "FileCleanup");RevealToolTab(OldInstallerButton); UpdateLayout();
        Check(OldInstallerButton.IsVisible && OldInstallerRows.Items.Count == 0 && OldInstallerStatus.Text == "No search has run.", "Old installers appear on Disk cleanup with no results yet");
        OldInstallerScan_Click(this, new()); OldInstallerRemove_Click(this, new());
        Check(oldInstallerScan is null && OldInstallerRows.Items.Count == 0 && OldInstallerStatus.Text == "No search has run.", "Isolated UI mode never reads Downloads or recycles installers");
        OldInstallerRows.ItemsSource = new[] { new OldInstallerRow(new("fixture", @"C:\Users\Fixture\Downloads\FixtureSetup.exe", 5L << 20, DateTime.UtcNow.AddDays(-60), "Fixture", "file name")) }; UpdateLayout();
        Check(OldInstallerRows.Items.OfType<OldInstallerRow>().Single() is { Selected: false, App: "Fixture (by file name)", Name: "FixtureSetup.exe" }, "Installer rows start unselected and say how they matched");
        ClearFinderScans();
        Check(OldInstallerRows.ItemsSource is null, "Clearing finder results also clears old installers");

        MainTabs.SelectedIndex = tab; UpdateLayout();
        return checks;
    }
}
