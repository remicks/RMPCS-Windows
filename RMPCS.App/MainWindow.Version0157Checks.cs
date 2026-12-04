using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.7 protection findings, drive optimization history and Wi-Fi details. Fixture data only:
    // no event log, WMI class or Wi-Fi adapter is read.
    internal int VerifyVersion0157Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Drives"); UpdateLayout();
        RevealToolTab(OptimizationHistoryButton);UpdateLayout();
        Check(OptimizationHistoryButton.IsVisible && OptimizationHistoryButton.IsEnabled && OptimizationHistoryText.IsReadOnly && OptimizationHistoryText.Text == "Not checked yet.", "Optimization history appears on Drive care, read-only and not yet read");
        OptimizationHistory_Click(this, new());
        Check(OptimizationHistoryText.Text == "Not checked yet." && OptimizationHistoryButton.IsEnabled, "Isolated UI mode never reads the optimization log");
        OptimizationHistoryText.Text = OptimizationHistory.Summary([new(DateTime.UtcNow.AddDays(-2), "retrim", "Fixture (C:)")], DateTime.UtcNow); UpdateLayout();
        Check(OptimizationHistoryText.Text.Contains("C: (Fixture): Trim 2 days ago") && OptimizationHistoryText.ActualHeight <= 241, "Optimization history reads per drive and stays bounded");
        OptimizationHistoryText.Text = "Not checked yet.";

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Diagnostics"); UpdateLayout();
        RevealToolTab(WifiButton);UpdateLayout();
        Check(WifiButton.IsVisible && WifiButton.IsEnabled && WifiText.IsReadOnly && WifiText.Text == "Not checked yet.", "Wi-Fi details appear on Troubleshooting, read-only and not yet read");
        Wifi_Click(this, new());
        Check(WifiText.Text == "Not checked yet." && WifiButton.IsEnabled, "Isolated UI mode never queries Wi-Fi adapters");
        WifiText.Text = WifiReport.Describe([new("Fixture Wi-Fi", true, 35, -78, 144, 72, 6, 7, null, null)], DateTime.UtcNow); UpdateLayout();
        Check(WifiText.Text.Contains("Weak signal") && !WifiText.Text.Contains("SSID"), "Wi-Fi advice shows and the network name is never included");
        WifiText.Text = "Not checked yet.";

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Health"); UpdateLayout();
        ShowHealthSteps(SecurityChecks.Antivirus(new("Normal", true, false, 0, 1, 1, true), [], null).Concat(SecurityChecks.Encryption([new("C:", 0, 0)], @"C:\", null)).ToArray());
        Check(HealthStepsPanel.Visibility == Visibility.Collapsed, "Protection findings point to Windows Security or Settings and add no RMPCS button that could change protection");
        ShowHealthSteps([]);

        MainTabs.SelectedIndex = tab; UpdateLayout();
        return checks;
    }
}
