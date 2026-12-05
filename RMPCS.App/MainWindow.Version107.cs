using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

// v1.0.7 duplicate finder keep-rule helpers. They only tick rows in the review list; removal still needs the
// permanent-removal confirmation, and every copy is compared again before anything is removed.
public partial class MainWindow
{
    private void DuplicateRuleDownloads_Click(object sender, RoutedEventArgs e)
    {
        string downloads = PersonalRoots().FirstOrDefault(r => r.Label == "Downloads").Root ?? "";
        if (downloads.Length == 0) { FileToolsStatus.Text = "The Downloads folder couldn't be found."; return; }
        ApplyDuplicateRule(row => DuplicateRules.InFolder(row.File, downloads), "inside Downloads");
    }

    private void DuplicateRuleNewer_Click(object sender, RoutedEventArgs e) =>
        ApplyDuplicateRule(row => DuplicateRules.NewerThanKept(row.File, row.Keep, DuplicateRules.ChangedUtc), "newer than the copy that's kept");

    private void DuplicateRuleClear_Click(object sender, RoutedEventArgs e) => ApplyDuplicateRule(_ => false, null);

    // Adds to the current ticks (Clear checks removes them all). Returns how many rows are ticked.
    internal int ApplyDuplicateRule(Func<DuplicateRow, bool> rule, string? description)
    {
        if (busy) return 0;
        var rows = DuplicateFiles.Items.OfType<DuplicateRow>().ToArray();
        if (rows.Length == 0) { FileToolsStatus.Text = "Scan for duplicates first."; return 0; }
        DuplicateFiles.CommitEdit(); DuplicateFiles.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        int added = 0;
        foreach (var row in rows)
        {
            if (description is null) row.Selected = false;
            else if (!row.Selected && rule(row)) { row.Selected = true; added++; }
        }
        DuplicateFiles.Items.Refresh();
        int ticked = rows.Count(r => r.Selected);
        FileToolsStatus.Text = description is null ? "All checks cleared. Nothing will be removed."
            : $"Checked {added} more extra cop{(added == 1 ? "y" : "ies")} {description}; {ticked} of {rows.Length} are checked. The Keep column still shows what stays. Review the list, then choose Delete checked duplicates.";
        return ticked;
    }
}
