using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    // Isolated UI checks for v0.15.6 check history, crash patterns and the UI tidy-up. Fixture findings only: no health
    // scan runs, no history file is read or written and no event log is read.
    internal int VerifyVersion0156Ui()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated checks only.");
        int checks = 0; void Check(bool ok, string name) { if (!ok) throw new InvalidDataException(name); checks++; }
        int tab = MainTabs.SelectedIndex;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Health"); UpdateLayout();
        Check(SectionSubtitle.Text == PageCatalog.Description("Health") && SectionSubtitle.Text.Contains("changed since last time"), "The Overview subtitle mentions what changed and no longer repeats the check card");
        var trend = new HealthFinding(HealthHistory.TrendsArea, HealthLevel.Attention, "Fixture SSD: uncorrected read/write errors rose from 0 to 3 since 1/12/2026.", HealthSummary.DriveWhere);
        ShowHealthSteps([trend, new(HealthHistory.TrendsArea, HealthLevel.Good, "No notable change.")]); UpdateLayout();
        Check(HealthStepsPanel.Visibility == Visibility.Visible && HealthSteps.Items.Count == 1 && HealthSteps.Items[0] is HealthStepRow { Step.Page: "Drives" }, "A drive trend alert offers the drive health next step; steady trends add no button");
        ShowHealthSteps([]);
        Check(HealthStepsPanel.Visibility == Visibility.Collapsed, "Next steps clear again");

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Diagnostics"); UpdateLayout();
        RevealToolTab(CrashDetailsText);UpdateLayout();
        Check(double.IsNaN(CrashDetailsText.Height) && CrashDetailsText.MaxHeight == 320 && CrashDetailsText.ActualHeight < 200, "Crash details size to their content instead of a large empty box");
        string crashText = CrashDetailsText.Text;
        CrashDetailsText.Text = CrashHistory.Format([new(DateTime.UtcNow, "crash", "Fixture.exe", "module nvwgf2umx.dll"), new(DateTime.UtcNow.AddDays(-1), "crash", "Fixture.exe", "module nvwgf2umx.dll")], [], 30, []); UpdateLayout();
        Check(CrashDetailsText.Text.Contains("Repeated crash patterns") && CrashDetailsText.ActualHeight <= 320 + 1, "Crash patterns show with a hint and the box stays bounded");
        CrashDetailsText.Text = crashText;

        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "FileCleanup"); UpdateLayout();
        RevealToolTab(UsageFolder);UpdateLayout();
        Check(UsageFolder.Text.Length == 0 && UsageFolder.Visibility == Visibility.Collapsed, "No empty folder box shows before a folder is chosen");
        UsageFolder.Text = @"C:\Fixture"; UpdateLayout();
        Check(UsageFolder.Visibility == Visibility.Visible, "The chosen folder shows once picked");
        UsageFolder.Text = ""; UpdateLayout();

        var headings = Labels(MainTabs).Where(t => t.Text.Length > 3 && t.Text.Any(char.IsLetter) && t.Text == t.Text.ToUpperInvariant() && t.Text.Count(char.IsLetter) > 3 && !t.Text.Contains("0123456789")).ToArray();
        Check(headings.Length >= 20 && headings.All(t => t.FontSize < 16), "Every section heading uses the same compact style; none uses the large page-title size");

        MainTabs.SelectedIndex = tab; UpdateLayout();
        return checks;
    }

    private static IEnumerable<TextBlock> Labels(DependencyObject root)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
            if (child is DependencyObject node)
            {
                if (node is TextBlock text) yield return text;
                foreach (var nested in Labels(node)) yield return nested;
            }
    }
}
