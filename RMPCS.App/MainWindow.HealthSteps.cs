using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

// v0.15.4 Check my PC next-step buttons. Each one opens the page a finding points to and focuses the tool
// there; it never starts that tool.
public partial class MainWindow
{
    internal sealed class HealthStepRow(HealthFinding finding, HealthStep step)
    {
        public HealthFinding Finding { get; } = finding; public HealthStep Step { get; } = step;
        public string Level => HealthSummary.LevelName(Finding.Level); public string Text => $"{Finding.Area}: {Finding.Text}"; public string Label => Step.Label;
    }

    private void ShowHealthSteps(IEnumerable<HealthFinding> findings)
    {
        var rows = findings.Select((f, i) => (f, i)).OrderByDescending(x => x.f.Level).ThenBy(x => x.i)
            .Select(x => HealthSummary.StepFor(x.f) is HealthStep step ? new HealthStepRow(x.f, step) : null).OfType<HealthStepRow>()
            .GroupBy(r => r.Step).Select(g => g.First()).ToArray();
        HealthSteps.ItemsSource = rows;
        HealthStepsPanel.Visibility = rows.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HealthStep_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HealthStepRow row) return;
        OpenHealthStep(row.Step);
    }

    internal bool OpenHealthStep(HealthStep step)
    {
        int page = Array.IndexOf(AppPreferences.Pages, step.Page);
        if (page < 0 || FindName(step.Control) is not FrameworkElement target) return false;
        MainTabs.SelectedIndex = page; RevealToolTab(target); UpdateLayout();
        target.BringIntoView(); target.Focus();
        Status.Text = $"Opened {PageCatalog.All.FirstOrDefault(p => p.Key == step.Page)?.Label ?? step.Page}. Nothing was started; choose the highlighted tool when you're ready.";
        return true;
    }
    private void RevealToolTab(FrameworkElement target)
    {
        if(ReferenceEquals(target,ThirdPartyButton)||ReferenceEquals(target,ThirdPartyUpdateButton))AppsSections.SelectedIndex=2;
        if(ReferenceEquals(target,LeftoverRemoveButton))AppsSections.SelectedIndex=1;
        var tabs=new List<TabItem>();
        for(DependencyObject? parent=target;parent is not null;parent=LogicalTreeHelper.GetParent(parent))
            if(parent is TabItem tab)tabs.Add(tab);
        foreach(var tab in tabs.AsEnumerable().Reverse())
            if(ItemsControl.ItemsControlFromItemContainer(tab) is TabControl owner)owner.SelectedItem=tab;
    }
}
