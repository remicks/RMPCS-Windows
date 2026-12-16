using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private SectionHistory? sectionHistory;
    private bool goingBack;
    private bool navigationShortcutsWired;
    private bool syncingFunctionTree;
    private void FunctionNavigation_Loaded(object sender, RoutedEventArgs e) => RefreshFunctionTree();
    private void FunctionNavigation_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (syncingFunctionTree || e.NewValue is not FunctionNode { Page: string page }) return;
        ShowPage(page);
    }
    // Selects a page by its name in AppPreferences.Pages, so reordering the pages can't send a shortcut to the wrong one.
    private void ShowPage(string page) { int index = Array.IndexOf(AppPreferences.Pages, page); if (index >= 0) MainTabs.SelectedIndex = index; }
    private void RefreshFunctionTree()
    {
        if (sidebarVisual || MainTabs.Template.FindName("FunctionNavigation", MainTabs) is not TreeView tree) return;
        syncingFunctionTree = true;
        try
        {
            string key = AppPreferences.Pages[Math.Max(0, MainTabs.SelectedIndex)];
            foreach (FunctionNode root in tree.Items)
                if (tree.ItemContainerGenerator.ContainerFromItem(root) is TreeViewItem group)
                {
                    foreach (FunctionNode node in root.Children)
                        if (group.ItemContainerGenerator.ContainerFromItem(node) is TreeViewItem item && node.Page == key) { item.IsSelected = true; item.BringIntoView(); }
                }
        }
        finally { syncingFunctionTree = false; }
    }
    private void InitializeNavigation()
    {
        sectionHistory = new(AppPreferences.Pages[Math.Max(0, MainTabs.SelectedIndex)]);
        RefreshNavigation();
        if (navigationShortcutsWired) return;
        navigationShortcutsWired = true;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt) { Back_Click(this, new RoutedEventArgs()); e.Handled = true; }
        };
        PreviewMouseDown += (_, e) => { if (e.ChangedButton == MouseButton.XButton1) { Back_Click(this, new RoutedEventArgs()); e.Handled = true; } };
    }
    private void TrackSection()
    {
        if (sectionHistory is null || goingBack) return;
        string key = sidebarVisual && SidebarPageChoice.SelectedValue as string == "Results" ? "Results" : AppPreferences.Pages[Math.Max(0, MainTabs.SelectedIndex)];
        sectionHistory.Visit(key); RefreshNavigation(); ProblemReporter.Page(key);
    }
    private void RefreshNavigation()
    {
        string key = sectionHistory?.Current ?? "Health";
        SectionTitle.Text = key == "Results" ? "Results & activity" : PageCatalog.All.FirstOrDefault(p => p.Key == key)?.Label ?? "Overview";
        SectionSubtitle.Text = PageCatalog.Description(key);
        RefreshFunctionTree();
    }
    private void Back_Click(object sender, RoutedEventArgs e)
    {
        string? key = sectionHistory?.Back(); if (key is null) return;
        goingBack = true;
        try
        {
            if (key == "Results")
            {
                if (sidebarVisual) SidebarPageChoice.SelectedValue = key;
                  else { ActivityLogSection.IsExpanded = true; Activity.Focus(); }
            }
            else MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, key);
            // Selecting the same retained tab does not raise SelectionChanged.
            if (key != "Results") { SyncSidebarPage(); UpdateSidebarPane(); }
        }
        finally { goingBack = false; RefreshNavigation(); }
    }
}
