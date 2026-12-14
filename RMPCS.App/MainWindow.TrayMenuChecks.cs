using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal static int VerifyTrayWindowActions()
    {
        int count = 0;
        void Check(bool value, string what)
        {
            if (!value) throw new InvalidDataException("Tray window action check failed: " + what);
            count++;
        }
        bool visible = false; int opened = 0, hidden = 0, settingsOpened = 0;
        using (var fixture = new TrayService(() => opened++, () => { }, toggleWindow: () => hidden++,
            notificationOverride: _ => true, canHideWindow: () => visible, openSettings: () => settingsOpened++))
        {
            MenuItem Item(string title) => fixture.BuildMenu().Items.OfType<MenuItem>().Single(i => Equals(i.Header, title));
            void Click(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Click(Item("Open RMPCS")); Click(Item("Settings"));
            Check(opened == 1 && settingsOpened == 1, "tray menu opens the window and Settings through separate actions");
            visible = true;
            Click(Item("Hide RMPCS"));
            var stale = Item("Hide RMPCS"); visible = false; Click(stale);
            Check(hidden == 1, "tray Hide action rechecks state before hiding");
        }
        return count;
    }

    internal int VerifyIndependentTrayPreference()
    {
        if (!TestMode) throw new InvalidOperationException("Isolated test session required.");
        if (!StartupInTrayChoice.IsEnabled || WindowsStartupChoice.IsChecked == true)
            throw new InvalidDataException("Start in tray must be available with startup off.");
        StartupInTrayChoice.IsChecked = true;
        StartInTray_Click(this, new RoutedEventArgs());
        if (WindowsStartupChanged()) throw new InvalidDataException("Tray preference must not change Windows registration.");
        SavePreferences_Click(this, new RoutedEventArgs());
        if (StartInTrayPreference != true || WindowsStartupChoice.IsChecked == true || IsVisible)
            throw new InvalidDataException("Save must remember Start in tray independently without opening the window.");
        return 3;
    }

    internal void VerifyTrayMenuUi(string output)
    {
        if (!TestMode) throw new InvalidOperationException("Tray menu checks require an isolated test session.");
        int checks = 0; var initial = preferences;
        void Check(bool value, string what) { if (!value) throw new InvalidDataException("Tray menu check failed: " + what); checks++; }
        static IEnumerable<MenuItem> Leaves(IEnumerable<Control> items) => items.OfType<MenuItem>().SelectMany(i => i.HasItems ? i.Items.OfType<MenuItem>() : [i]);
        try
        {
            MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings"); TrayMenuSection.IsExpanded = true; UpdateLayout();
            var built = BuildTrayMenuItems();
            Check(built.Count == 3 && built.All(i => i is MenuItem { HasItems: true }) && Leaves(built).Count() == 11, "the recommended menu builds three nested submenus with eleven actions");
            Check(Leaves(built).Where(i => i.Tag is TrayActionDefinition { Category: "Power & session" } a && a.Key is not ("power.lock" or "power.displayoff")).All(i => (i.Header as string)!.EndsWith('…')) && Leaves(built).Single(i => (i.Tag as TrayActionDefinition)!.Key == "quick.recyclebin").Header is string h && h.EndsWith('…'), "actions that ask first are marked with an ellipsis");
            Check(Leaves(built).Where(i => i.Tag is TrayActionDefinition { Kind: TrayActionKind.Program }).All(i => i.IsEnabled == (TrayActionRunner.ProgramPath((TrayActionDefinition)i.Tag) is not null)), "built-in programs missing from this PC are shown disabled instead of failing");
            Check(TrayActions.Catalog.Where(a => a.Kind == TrayActionKind.Program).Select(TrayActionRunner.ProgramPath).OfType<string>().All(p => p.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)), "every resolved built-in program is inside the Windows folder");
            Check(TrayMenuItemsList.Items.Count == 11 && TrayMenuEnabledChoice.IsChecked == true && TrayConfirmChoice.IsChecked == true, "Settings shows the saved tray menu and its options");

            TrayCategoryChoice.SelectedItem = "Power & session"; Check(TrayCatalogList.Items.Count == 7, "category filter shows only that category");
            TrayCategoryChoice.SelectedItem = "Windows tools"; TrayCatalogList.SelectedItems.Clear();
            foreach (var key in new[] { "win.cmd", "win.taskmgr" }) TrayCatalogList.SelectedItems.Add(TrayCatalogList.Items.OfType<TrayActionDefinition>().Single(a => a.Key == key));
            TrayAddSubmenuText.Text = "Admin"; TrayAdd_Click(this, new RoutedEventArgs());
            Check(trayDraft.Items.Length == 12 && trayDraft.Items[^1] == new TrayMenuEntry("win.cmd", "Admin"), "adding selected actions skips ones already in the menu and uses the chosen submenu");
            TrayMenuItemsList.SelectedIndex = 11; TrayMoveUp_Click(this, new RoutedEventArgs());
            Check(trayDraft.Items[10].Action == "win.cmd" && TrayMenuItemsList.SelectedIndex == 10, "Move up reorders the selected item and keeps it selected");
            TraySubmenuText.Text = ""; TraySetSubmenu_Click(this, new RoutedEventArgs());
            Check(trayDraft.Items[10].Submenu == "", "a blank submenu moves the item to the top level");

            TrayCustomName.Text = "Bad"; TrayCustomPath.Text = @"\\server\share\tool.exe"; TrayAddCustom_Click(this, new RoutedEventArgs());
            Check(trayDraft.Custom.Length == 0 && TrayMenuStatus.Text.Contains("Network"), "a network-path custom command is rejected with a reason");
            TrayCustomName.Text = "My_Notepad"; TrayCustomPath.Text = Path.Combine(Environment.SystemDirectory, "notepad.exe"); TrayCustomArguments.Text = ""; TrayAddSubmenuText.Text = "Mine"; TrayAddCustom_Click(this, new RoutedEventArgs());
            Check(trayDraft.Custom.Length == 1 && trayDraft.Items[^1].Action == "custom:" + trayDraft.Custom[0].Id && trayDraft.Items[^1].Submenu == "Mine" && TrayCustomPath.Text.Length == 0, "a valid custom command is added to the menu and the form clears");
            TrayCategoryChoice.SelectedItem = "My custom commands"; Check(TrayCatalogList.Items.Count == 1 && TrayDeleteCustomButton.Visibility == Visibility.Visible, "custom commands are listed in their own category with a delete option");
            Check(preferences == initial, "editing the tray menu changes nothing until it is applied");

            TrayApply_Click(this, new RoutedEventArgs());
            Check(preferences.TrayMenu == trayDraft && preferences.TrayMenu.Items.Length == 13, "Apply tray menu saves the draft into the running preferences");
            var applied = BuildTrayMenuItems();
            Check(applied.OfType<MenuItem>().Any(i => !i.HasItems && i.Tag is TrayActionDefinition { Key: "win.cmd" }) && applied.OfType<MenuItem>().Single(i => i.Header as string == "Mine").Items.OfType<MenuItem>().Single().Header as string == "My__Notepad", "the built menu mixes top-level items and submenus, escaping underscores in names");
            Check(applied.OfType<MenuItem>().First(i => i.HasItems).Header as string == "Windows tools", "submenus appear where their first item is placed");
            var tray = new ContextMenu(); foreach (var item in applied) tray.Items.Add(item);
            tray.ApplyTemplate(); var group = applied.OfType<MenuItem>().First(i => i.HasItems); group.ApplyTemplate();
            Check(group.Template.FindName("PART_Popup", group) is System.Windows.Controls.Primitives.Popup, "themed menu items host nested submenus");
            tray.Items.Clear();
            TrayCategoryChoice.SelectedItem = "My custom commands"; TrayCatalogList.SelectAll(); TrayDeleteCustom_Click(this, new RoutedEventArgs());
            Check(trayDraft.Custom.Length == 0 && trayDraft.Items.All(i => !i.Action.StartsWith("custom:", StringComparison.Ordinal)), "deleting a custom command also removes it from the menu");
            TrayMenuEnabledChoice.IsChecked = false; TrayMenuOption_Click(this, new RoutedEventArgs()); TrayApply_Click(this, new RoutedEventArgs());
            Check(BuildTrayMenuItems().Count == 0, "turning tray actions off leaves only the built-in tray entries");
            TrayDiscard_Click(this, new RoutedEventArgs()); TrayRecommended_Click(this, new RoutedEventArgs());
            Check(trayDraft.Items.SequenceEqual(TrayActions.Recommended()), "Restore recommended menu resets the menu items");
            TrayMenuEnabledChoice.IsChecked = true; TrayMenuOption_Click(this, new RoutedEventArgs());
            TrayCategoryChoice.SelectedItem = "All actions"; UpdateLayout(); Snapshot("settings");
            int updateChecks = 0;
            using (var fixture = new TrayService(() => { }, () => { }, toggleOverlay: () => { }, actions: BuildTrayMenuItems, notificationOverride: _ => true, checkUpdates: () => updateChecks++))
            {
                var menu = fixture.BuildMenu(); var headers = menu.Items.OfType<MenuItem>().Select(m => m.Header as string).ToArray();
                Check(headers.Length >= 3 && headers[0] == "Open RMPCS" && headers[1] == "Show / hide system overlay" && headers[2] == "Check for updates" && headers[^1] == "Exit RMPCS", "tray right-click offers Check for updates directly under the system overlay item");
                menu.Items.OfType<MenuItem>().First(m => m.Header as string == "Check for updates").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(updateChecks == 1, "the tray Check for updates item runs the update check");
            }
            checks += VerifyTrayWindowActions();
            // Ported from RustyLlama: pause item and status icons. In-memory state only; nothing is written.
            bool? fixturePaused = false; int toggles = 0;
            using (var fixture = new TrayService(() => { }, () => { }, toggleOverlay: () => { }, checkUpdates: () => { }, notificationOverride: _ => true,
                carePaused: () => fixturePaused, toggleCarePause: () => { toggles++; fixturePaused = !fixturePaused; }))
            {
                string[] Headers() => fixture.BuildMenu().Items.OfType<MenuItem>().Select(m => m.Header as string ?? "").ToArray();
                var headers = Headers();
                Check(headers[2] == "Check for updates" && headers[3] == "Pause automatic care", "tray menu offers Pause automatic care under Check for updates");
                fixture.BuildMenu().Items.OfType<MenuItem>().First(m => m.Header as string == "Pause automatic care").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(toggles == 1 && Headers()[3] == "Resume automatic care", "the tray pause item toggles and then offers Resume");
                fixturePaused = null;
                Check(fixture.BuildMenu().Items.OfType<MenuItem>().First(m => (m.Header as string ?? "").EndsWith("automatic care")).IsEnabled == false, "an unreadable pause state disables the tray item");
                foreach (var look in new[] { TrayLook.Busy, TrayLook.Attention, TrayLook.Paused })
                {
                    Check(fixture.HasDrawnIcon(look), "a status icon is drawn for " + look);
                    fixture.Status(look); Check(fixture.Look == look, "the tray shows the " + look + " look");
                }
                fixture.Status(TrayLook.Ready); Check(fixture.Look == TrayLook.Ready, "the tray returns to the Ready look");
            }
            Check(TrayIconFactory.Create(TrayLook.Attention, 16) is var small && small != IntPtr.Zero && DestroyIcon(small), "status icons also draw at the 16-pixel tray size");
            SetCareRunning(false);
            Check(MainTabs.Template.FindName("NavCarePause", MainTabs) is Button { IsEnabled: false } && FooterVersion.Text == "v" + AppVersion && MainTabs.Template.FindName("NavQuit", MainTabs) is Button,
                "idle navigation disables Pause, keeps Quit below it, and moves the version to the main footer");
            bool idlePaused=carePausedState==true;NavCarePause_Click(this,new RoutedEventArgs());
            Check(carePausedState==idlePaused,"disabled navigation pause cannot change scheduled-care state through its handler");
            SetCareRunning(true);
            bool pausedBefore = carePausedState == true; NavCarePause_Click(this, new RoutedEventArgs());
            Check(carePausedState == !pausedBefore && MainTabs.Template.FindName("NavCarePauseLabel", MainTabs) is TextBlock label && label.Text == (pausedBefore ? "Pause care" : "Resume care"),
                "the navigation pause action toggles its label (test session: nothing saved)");
            NavCarePause_Click(this, new RoutedEventArgs());
            SetCareRunning(false);
            var withUpdates = new TrayMenuPreferences { Items = [new("app.updates", ""), new("app.settings", "")] }.Normalize();
            var listed = BuildTrayMenuItems(withUpdates).OfType<MenuItem>().Select(m => m.Header as string).ToArray();
            Check(listed.Length == 0, "optional Settings and updates actions are not repeated beside the built-in items");
        }
        finally { preferences = initial; PutPreferenceControls(); ApplyPreferences(); TrayMenuSection.IsExpanded = false; }
        File.WriteAllText(output, $"{checks} tray menu UI checks passed. Test session only: no preferences were written and no tray action, program, power or session command was run.\n");

        void Snapshot(string name)
        {
            TrayMenuSection.BringIntoView(); UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(this); var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.ChangeExtension(output, "." + name + ".png")); encoder.Save(stream);
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
