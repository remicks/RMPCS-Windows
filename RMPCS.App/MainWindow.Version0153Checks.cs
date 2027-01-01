using System.IO;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.3 delayed startup, driver backup and the leftover review. Fixture rows only:
    // no task is registered, no driver is listed or exported and nothing is scanned or recycled.
    internal int VerifyVersion0153Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Startup"); UpdateLayout();
        Check(StartupDelayBar.IsVisible && StartupDelayChoice.Items.Count == StartupDelayChoices.Length && StartupDelayChoice.SelectedIndex == 0 && StartupDelayButton.IsVisible, "Startup apps shows the delay choice, starting at No delay");
        var fixture = new StartupItem(new string('b', 64), "Fixture", @"C:\Fixture\app.exe", "User64", false, false, "");
        Check(StartupDelayFor(fixture) is null, "Isolated UI mode never reads Task Scheduler");
        string delayText = StartupDelayStatus.Text; StartupDelayChoice.SelectedIndex = 2; StartupDelay_Click(this, new());
        Check(!busy && StartupDelayStatus.Text == delayText, "Isolated UI mode never creates or removes a delay task"); StartupDelayChoice.SelectedIndex = 0;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Protection"); UpdateLayout();
        RevealToolTab(DriverListButton);UpdateLayout();
        Check(DriverListButton.IsVisible && DriverBackupButton.IsVisible && DriverRows.Items.Count == 0 && driverList is null, "Driver backup appears on Recovery without a list");
        string driverText = DriverStatus.Text; DriverList_Click(this, new()); DriverBackup_Click(this, new());
        Check(!busy && fileWorkCancel is null && driverList is null && DriverStatus.Text == driverText, "Isolated UI mode never runs the PnP Utility or opens a folder dialog");
        DriverRows.ItemsSource = new[] { new DriverRow(new("oem5.inf", "net.inf", "Fixture Inc.", "Net", "2.0.0.1", new DateTime(2024, 1, 2), "WHCP", true)) }; UpdateLayout();
        Check(DriverRows.IsReadOnly && DriverRows.Items.OfType<DriverRow>().Single() is { Note: "Older copy", Published: "oem5.inf" }, "Driver rows are read-only and label older copies");
        DriverRows.ItemsSource = null;
        SetBusy(true); Check(!DriverPanel.IsEnabled, "Driver actions are disabled while another operation runs"); SetBusy(false); Check(DriverPanel.IsEnabled, "Driver actions recover when idle");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Apps"); UpdateLayout();
        RevealToolTab(LeftoverScanButton);UpdateLayout();
        Check(LeftoverScanButton.IsVisible && !LeftoverScanButton.IsEnabled && leftoverApp is null, "The leftover review waits until an app is uninstalled from RMPCS");
        string leftoverText = LeftoverStatus.Text; LeftoverScan_Click(this, new());
        Check(!busy && fileWorkCancel is null && leftoverScan is null && LeftoverRows.Items.Count == 0 && LeftoverStatus.Text == leftoverText, "Isolated UI mode never scans leftovers");
        LeftoverRemove_Click(this, new());
        Check(!busy && fileWorkCancel is null && leftoverScan is null && LeftoverRows.Items.Count == 0 && LeftoverStatus.Text == "Review only. Automatic folder removal is paused until exact native file identity can be verified; no files were moved." && Equals(LeftoverRemoveButton.Content, "Removal safety"), "Isolated leftover removal changes only the read-only safety notice");
        LeftoverRows.ItemsSource = new[] { new LeftoverRow(new("f", @"C:\Program Files\Fixture", "Folder", "Program Files", 2048, 3, true, "Named after the app")), new LeftoverRow(new("k", @"HKEY_CURRENT_USER\Software\Fixture", "Registry key", "Registry (you)", 0, 0, false, "Review only")) };
        UpdateLayout();
        var rows = LeftoverRows.Items.OfType<LeftoverRow>().ToArray();
        Check(rows.All(r => !r.Selected) && rows[0].Removable && !rows[1].Removable && rows[1].Size.Length == 0, "Leftover rows start unselected and registry keys can't be selected");
        rows[0].Selected = true; var priorRows = LeftoverRows.ItemsSource; LeftoverRemove_Click(this, new());
        Check(!busy && fileWorkCancel is null && leftoverScan is null && ReferenceEquals(LeftoverRows.ItemsSource, priorRows) && rows[0].Selected && LeftoverStatus.Text.StartsWith("Review only.", StringComparison.Ordinal), "Selected leftover row remains intact; removal safety never starts file work");
        Check(LeftoverRoots().Length >= 5 && LeftoverRoots().All(r => Path.IsPathFullyQualified(r.Root)), "Leftover review covers Program Files, ProgramData and AppData");
        LeftoverRows.ItemsSource = null;
        SetBusy(true); Check(!LeftoverPanel.IsEnabled, "Leftover actions are disabled while another operation runs"); SetBusy(false);
        MainTabs.SelectedIndex = tab;
        return checks;
    }
}
