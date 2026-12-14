using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private const string AllActions = "All actions", MyCommands = "My custom commands";
    private TrayMenuPreferences trayDraft = new TrayMenuPreferences().Normalize();
    private bool loadingTray;
    private sealed record TrayRow(TrayMenuEntry Entry, TrayActionDefinition Action, bool Available)
    {
        public override string ToString() => (Entry.Submenu.Length > 0 ? Entry.Submenu + "  ›  " : "") + Action.Label + (Available ? "" : "  (not available on this PC)");
    }

    // Tray right-click: built from the saved preferences each time the menu opens.
    internal IReadOnlyList<Control> BuildTrayMenuItems() => BuildTrayMenuItems(preferences.TrayMenu);
    internal IReadOnlyList<Control> BuildTrayMenuItems(TrayMenuPreferences menu)
    {
        // Settings and Check for updates are built in, so saved actions do not duplicate them.
        static bool Shown(TrayActionDefinition action) => action.Key is not (UpdatesAction or SettingsAction);
        var items = new List<Control>();
        foreach (var node in TrayActions.Layout(menu))
            if (node is TrayMenuAction single) { if (Shown(single.Action)) items.Add(TrayItem(single.Action, menu.ConfirmPower)); }
            else if (node is TrayMenuGroup group && group.Actions.Any(Shown))
            {
                var parent = new MenuItem { Header = MenuText(group.Name) };
                foreach (var action in group.Actions.Where(Shown)) parent.Items.Add(TrayItem(action, menu.ConfirmPower));
                items.Add(parent);
            }
        return items;
    }
    private const string UpdatesAction = "app.updates", SettingsAction = "app.settings";
    // Tray > Check for updates: open the Updates section and run the same check as its button.
    internal void CheckUpdatesFromTray() => RunAppAction(UpdatesAction);
    internal void OpenSettingsFromTray() { if (WindowAcceptsTrayNavigation()) RunAppAction(SettingsAction); }
    private static string MenuText(string text) => text.Replace("_", "__"); // Underscores are WPF access-key markers.
    private MenuItem TrayItem(TrayActionDefinition action, bool confirmPower)
    {
        bool available = TrayActionRunner.Available(action);
        var item = new MenuItem { Header = MenuText(action.Label) + (TrayActions.NeedsConfirmation(action, confirmPower) ? "…" : ""), IsEnabled = available, Tag = action };
        if (!available) item.ToolTip = "Not available on this PC";
        item.Click += (_, _) => RunTrayAction(action, confirmPower);
        return item;
    }
    private void RunTrayAction(TrayActionDefinition action, bool confirmPower)
    {
        if (TrayActions.NeedsConfirmation(action, confirmPower) &&
            Dialogs.Show(IsVisible ? this : null, ConfirmText(action), "RMPCS tray action", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { TrayActionRunner.Run(action, RunAppAction); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { Dialogs.Show(IsVisible ? this : null, action.Label + " could not start.\n\n" + ex.Message, "RMPCS tray action", MessageBoxButton.OK, MessageBoxImage.Information); }
    }
    private static string ConfirmText(TrayActionDefinition action) => action.Key switch
    {
        "quick.recyclebin" => "Permanently empty the Recycle Bins for this Windows account?\n\nThis can't be undone.",
        "power.shutdown" => "Shut down this PC now?\n\nSave your work first. Windows may close open apps.",
        "power.restart" => "Restart this PC now?\n\nSave your work first. Windows may close open apps.",
        "power.signout" => "Sign out of Windows now?\n\nSave your work first. Open apps will be closed.",
        "power.hibernate" => "Hibernate this PC now?",
        "power.sleep" => "Put this PC to sleep now?",
        _ => $"Run \"{action.Label}\" now?"
    };
    private void RunAppAction(string key)
    {
        void Page(string page) { ShowFromTray(); MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, page); }
        switch (key)
        {
            case "app.health": Page("Health"); HealthScan_Click(this, new RoutedEventArgs()); break;
            case "app.maintenance": Page("Maintenance"); break;
            case "app.startup": Page("Startup"); break;
            case "app.drives": Page("Drives"); break;
            case "app.filecleanup":Page("FileCleanup");break;
            case "app.diagnostics": Page("Diagnostics"); break;
            case "app.history": Page("History"); break;
            case SettingsAction: Page("Settings"); break;
            case "app.help": Page("Help"); break;
            case "app.updates": ShowFromTray(); ShowUpdates_Click(this, new RoutedEventArgs()); CheckUpdates_Click(this, new RoutedEventArgs()); break;
            case "app.wizard": ShowFromTray(); if (!busy) RunSetupWizard(firstRun: false); break;
            case "app.logs": AppData.Ensure(); TrayActionRunner.OpenFolder(SessionLog.Folder); break;
            default: throw new InvalidOperationException("Unknown RMPCS action.");
        }
    }

    // Settings > Tray menu actions. Edits stay in a draft until Save settings (TrayApply_Click remains for the isolated checks).
    private void InitializeTrayControls()
    {
        TrayCategoryChoice.ItemsSource = new[] { AllActions }.Concat(TrayActions.Categories).Append(MyCommands).ToArray();
        TrayCategoryChoice.SelectedIndex = 0;
    }
    private void PutTrayControls()
    {
        trayDraft = preferences.TrayMenu.Normalize();
        loadingTray = true;
        try { TrayMenuEnabledChoice.IsChecked = trayDraft.Enabled; TrayConfirmChoice.IsChecked = trayDraft.ConfirmPower; }
        finally { loadingTray = false; }
        RefreshTrayLists(); TrayMenuStatus.Text = "Changes here apply when you choose Save settings.";
    }
    private void RefreshTrayLists(int? select = null)
    {
        var rows = trayDraft.Items.Select(e => TrayActions.Resolve(e.Action, trayDraft.Custom) is { } action ? new TrayRow(e, action, TrayActionRunner.Available(action)) : null).OfType<TrayRow>().ToArray();
        TrayMenuItemsList.ItemsSource = rows;
        if (select is int index && rows.Length > 0) TrayMenuItemsList.SelectedIndex = Math.Clamp(index, 0, rows.Length - 1);
        var submenus = trayDraft.Items.Select(i => i.Submenu).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        TraySubmenuHint.Text = (submenus.Length == 0 ? "No submenus yet." : "Submenus: " + string.Join(", ", submenus) + ".") + $" {trayDraft.Items.Length}/{TrayActions.MaximumItems} items · {trayDraft.Custom.Length}/{TrayActions.MaximumCustom} custom commands.";
        RefreshTrayCatalog();
    }
    private void RefreshTrayCatalog()
    {
        string category = TrayCategoryChoice.SelectedItem as string ?? AllActions;
        var custom = trayDraft.Custom.Select(TrayActions.Definition);
        TrayCatalogList.ItemsSource = category switch
        {
            AllActions => TrayActions.Catalog.Concat(custom).ToArray(),
            MyCommands => custom.ToArray(),
            _ => TrayActions.Catalog.Where(a => a.Category == category).ToArray()
        };
        TrayDeleteCustomButton.Visibility = category == MyCommands ? Visibility.Visible : Visibility.Collapsed;
    }
    private void TrayChanged(string message, int? select = null) { RefreshTrayLists(select); TrayMenuStatus.Text = message + " Choose Save settings to keep the changes."; }
    private void TrayCategory_Changed(object sender, SelectionChangedEventArgs e) { if (TrayCatalogList is not null) RefreshTrayCatalog(); }
    private void TrayMenuItem_Changed(object sender, SelectionChangedEventArgs e) { if (TrayMenuItemsList.SelectedItem is TrayRow row) TraySubmenuText.Text = row.Entry.Submenu; }
    private void TrayMenuOption_Click(object sender, RoutedEventArgs e)
    {
        if (loadingTray) return;
        trayDraft = trayDraft with { Enabled = TrayMenuEnabledChoice.IsChecked == true, ConfirmPower = TrayConfirmChoice.IsChecked == true };
        TrayChanged(trayDraft.Enabled ? "Tray actions on." : "Tray actions off; only Open, overlay and Quit remain in the menu.");
    }
    private void TrayMove(int offset)
    {
        int index = TrayMenuItemsList.SelectedIndex, target = index + offset;
        if (index < 0 || target < 0 || target >= trayDraft.Items.Length) return;
        var items = trayDraft.Items.ToList(); (items[index], items[target]) = (items[target], items[index]);
        trayDraft = trayDraft with { Items = items.ToArray() }; TrayChanged("Order changed.", target);
    }
    private void TrayMoveUp_Click(object sender, RoutedEventArgs e) => TrayMove(-1);
    private void TrayMoveDown_Click(object sender, RoutedEventArgs e) => TrayMove(1);
    private void TrayRemove_Click(object sender, RoutedEventArgs e)
    {
        int index = TrayMenuItemsList.SelectedIndex; if (index < 0) { TrayMenuStatus.Text = "Select an item in Your tray menu first."; return; }
        trayDraft = trayDraft with { Items = trayDraft.Items.Where((_, i) => i != index).ToArray() }; TrayChanged("Item removed.", index);
    }
    private void TraySetSubmenu_Click(object sender, RoutedEventArgs e)
    {
        int index = TrayMenuItemsList.SelectedIndex; if (index < 0) { TrayMenuStatus.Text = "Select an item in Your tray menu first."; return; }
        string name = TrayActions.CleanSubmenu(TraySubmenuText.Text);
        trayDraft = trayDraft with { Items = trayDraft.Items.Select((item, i) => i == index ? item with { Submenu = name } : item).ToArray() };
        TrayChanged(name.Length == 0 ? "Item moved to the top level." : $"Item moved to the \"{name}\" submenu.", index);
    }
    private void TrayAdd_Click(object sender, RoutedEventArgs e)
    {
        var chosen = TrayCatalogList.SelectedItems.OfType<TrayActionDefinition>().ToArray();
        if (chosen.Length == 0) { TrayMenuStatus.Text = "Select one or more actions to add."; return; }
        string submenu = TrayActions.CleanSubmenu(TrayAddSubmenuText.Text); bool byCategory = TrayUseCategoryChoice.IsChecked == true;
        var existing = trayDraft.Items.Select(i => i.Action).ToHashSet(StringComparer.Ordinal);
        var added = chosen.Where(a => !existing.Contains(a.Key)).Select(a => new TrayMenuEntry(a.Key, byCategory ? TrayActions.CleanSubmenu(a.Category) : submenu)).ToArray();
        int room = TrayActions.MaximumItems - trayDraft.Items.Length;
        if (added.Length == 0) { TrayMenuStatus.Text = "Those actions are already in your tray menu."; return; }
        if (room <= 0) { TrayMenuStatus.Text = $"The tray menu holds at most {TrayActions.MaximumItems} items. Remove some first."; return; }
        trayDraft = trayDraft with { Items = trayDraft.Items.Concat(added.Take(room)).ToArray() };
        TrayChanged($"Added {Math.Min(room, added.Length)} action{(Math.Min(room, added.Length) == 1 ? "" : "s")}" + (added.Length > room ? $"; {added.Length - room} did not fit." : "."), trayDraft.Items.Length - 1);
    }
    private void TrayAddCustom_Click(object sender, RoutedEventArgs e)
    {
        string name = TrayCustomName.Text, path = TrayCustomPath.Text, arguments = TrayCustomArguments.Text;
        if (TrayActions.ValidateCustom(name, path, arguments) is string problem) { TrayMenuStatus.Text = problem; return; }
        if (trayDraft.Custom.Length >= TrayActions.MaximumCustom) { TrayMenuStatus.Text = $"You can keep at most {TrayActions.MaximumCustom} custom commands. Delete one first."; return; }
        if (trayDraft.Items.Length >= TrayActions.MaximumItems) { TrayMenuStatus.Text = $"The tray menu holds at most {TrayActions.MaximumItems} items. Remove some first."; return; }
        var command = TrayActions.CleanCustom(new TrayCustomCommand(TrayActions.NewId(), name, path, arguments))!;
        trayDraft = trayDraft with { Custom = trayDraft.Custom.Append(command).ToArray(), Items = trayDraft.Items.Append(new TrayMenuEntry("custom:" + command.Id, TrayActions.CleanSubmenu(TrayAddSubmenuText.Text))).ToArray() };
        TrayCustomName.Clear(); TrayCustomPath.Clear(); TrayCustomArguments.Clear();
        TrayChanged($"Custom command \"{command.Name}\" added.", trayDraft.Items.Length - 1);
    }
    private void TrayDeleteCustom_Click(object sender, RoutedEventArgs e)
    {
        var ids = TrayCatalogList.SelectedItems.OfType<TrayActionDefinition>().Where(a => a.Kind == TrayActionKind.Custom).Select(a => a.Key).ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0) { TrayMenuStatus.Text = "Select custom commands to delete."; return; }
        trayDraft = trayDraft with { Custom = trayDraft.Custom.Where(c => !ids.Contains("custom:" + c.Id)).ToArray(), Items = trayDraft.Items.Where(i => !ids.Contains(i.Action)).ToArray() };
        TrayChanged($"Deleted {ids.Count} custom command{(ids.Count == 1 ? "" : "s")}.");
    }
    private void TrayBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Choose a program or file for the tray menu", Filter = "Programs and scripts (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|All files (*.*)|*.*", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        TrayCustomPath.Text = dialog.FileName;
        if (TrayCustomName.Text.Length == 0) TrayCustomName.Text = TrayActions.Clean(Path.GetFileNameWithoutExtension(dialog.FileName), TrayActions.MaximumName);
    }
    private void TrayApply_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var next = (preferences with { TrayMenu = trayDraft }).Normalize();
        try { if (!TestMode) SettingsStore.Save(next); preferences = next; trayDraft = next.TrayMenu; RefreshTrayLists(); TrayMenuStatus.Text = "Tray menu saved. Right-click the tray icon to use it."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { TrayMenuStatus.Text = "The tray menu could not be saved. Your previous tray menu remains active."; }
    }
    private void TrayDiscard_Click(object sender, RoutedEventArgs e) { PutTrayControls(); TrayMenuStatus.Text = "Unsaved tray menu changes discarded."; }
    private void TrayRecommended_Click(object sender, RoutedEventArgs e)
    {
        trayDraft = trayDraft with { Items = TrayActions.Recommended() }; trayDraft = trayDraft.Normalize();
        TrayChanged("Recommended menu restored (your custom commands are kept but no longer listed in the menu).");
    }
}
