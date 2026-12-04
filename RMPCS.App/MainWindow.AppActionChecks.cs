using System.IO;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for the uninstall and update controls. Fixture rows only: nothing is read, started or changed.
    internal int VerifyAppActionsUi()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Apps"); UpdateLayout();
        AppsSections.SelectedIndex=0;
        installedApps = [new("Fixture app", "1.0", "Fixture publisher", "All users", "Desktop / 64-bit registry", @"C:\Fixture", 100, "LocalMachine/Registry64/fixture")]; AppsFilter.Text = ""; FilterApps();
        AppsList.SelectedIndex = -1; AppsSelection_Changed(this, null!);
        Check(!AppsUninstallButton.IsEnabled, "Uninstall is disabled until an app is selected");
        AppsList.SelectedIndex = 0; ((AppPickRow)AppsList.Items[0]).Picked=true; UpdateLayout();
        Check(AppsUninstallButton.IsEnabled && AppsUninstallButton.IsVisible && AppQueueStatus.IsVisible, "Checking an app enables a visible uninstall action and queue guidance");
        AppsUninstall_Click(this, new());
        Check(!appActionStarted && AppsActionStatus.Text.Contains("not started") && uninstallWatch is null, "Isolated UI mode never starts an uninstaller or watches the registry");
        ShowWingetUpdates("Name     Id              Version  Available Source\n---------------------------------------------------\nFixture  Fixture.Package 1.0      2.0       winget\n");
        Check(ThirdPartyList.Items.Count == 1 && ThirdPartyActionStatus.Text.Contains("1 update"), "Readable WinGet rows appear in the update list");
        AppsSections.SelectedIndex=2; ThirdPartyList.SelectedIndex = 0; ((UpdatePickRow)ThirdPartyList.Items[0]).Picked=true; ThirdPartyUpdate_Click(this, new());
        Check(!appActionStarted && ThirdPartyActionStatus.Text.Contains("not started"), "Isolated UI mode never starts WinGet");
        ShowWingetUpdates("");
        Check(ThirdPartyList.Items.Count == 0 && wingetUpdates.Count == 0, "An empty or failed report clears the update list");
        AppsSections.SelectedIndex=0;
        installedApps = []; FilterApps(); ThirdPartyList.ItemsSource = null; wingetUpdates = [];
        MainTabs.SelectedIndex = tab;
        return checks;
    }
}
