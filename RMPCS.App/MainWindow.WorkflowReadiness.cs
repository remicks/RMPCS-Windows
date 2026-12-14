using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private DateTimeOffset? lastStableSuccess, lastPreviewSuccess;

    private void RefreshUpdateReadinessCard()
    {
        if (UpdateChannelCard is null || UpdateLastSuccessCard is null) return;
        bool previews = preferences.IncludePrereleases;
        string saved = previews ? "Stable + previews" : "Stable only";
        bool pending = (PreviewUpdatesChoice.IsChecked == true) != previews;
        UpdateChannelCard.Text = "Saved channel: " + saved + (pending
            ? $". Pending: {(PreviewUpdatesChoice.IsChecked == true ? "Stable + previews" : "Stable only")} (Save changes to apply)." : ".");
        var last = previews ? lastPreviewSuccess : lastStableSuccess;
        UpdateLastSuccessCard.Text = last is { } time
            ? $"Last successful check on this channel (this session): {time.ToLocalTime():g}"
            : "Last successful check on this channel (this session): none.";
    }

    private void PreviewUpdateChannel_Click(object sender, RoutedEventArgs e) => RefreshUpdateReadinessCard();
    private void RecordSuccessfulUpdateCheck(bool previews, DateTimeOffset when)
    {
        if (previews) lastPreviewSuccess = when; else lastStableSuccess = when;
        RefreshUpdateReadinessCard();
    }

    private void SettingsSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (SettingsSearchList is null || SettingsSearchStatus is null) return;
        var hits = SettingsCatalog.Find(SettingsSearchBox.Text);
        SettingsSearchList.ItemsSource = hits;
        SettingsSearchList.Visibility = hits.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SettingsSearchList.SelectedIndex = hits.Count == 0 ? -1 : 0;
        SettingsSearchStatus.Text = string.IsNullOrWhiteSpace(SettingsSearchBox.Text) ? "" :
            hits.Count == 0 ? "No matching settings." : $"{hits.Count} matching settings. Press Enter to jump.";
    }

    private void SettingsSearch_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            SettingsSearchBox.Clear(); SettingsSearchBox.Focus(); e.Handled = true; return;
        }
        if (e.Key == Key.Down && ReferenceEquals(sender, SettingsSearchBox) && SettingsSearchList.SelectedItem is not null)
        {
            SettingsSearchList.UpdateLayout();
            if (SettingsSearchList.ItemContainerGenerator.ContainerFromItem(SettingsSearchList.SelectedItem) is ListBoxItem item)
            {
                item.Focus(); e.Handled = true;
            }
            return;
        }
        if (e.Key == Key.Enter && JumpToSelectedSetting()) e.Handled = true;
    }

    private void SettingsSearch_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(SettingsSearchList, source) is ListBoxItem item &&
            item.Content is SettingEntry entry && ShowCatalogSetting(entry.Section, entry.Name))
        {
            SettingsSearchBox.Clear();
            e.Handled = true;
        }
    }

    private bool JumpToSelectedSetting()
    {
        if (SettingsSearchList.SelectedItem is not SettingEntry entry || !ShowCatalogSetting(entry.Section, entry.Name)) return false;
        SettingsSearchBox.Clear();
        return true;
    }

    private bool ShowCatalogSetting(string sectionName, string? entry = null)
    {
        if (FindName(sectionName) is not Expander section) return false;
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, "Settings");
        section.IsExpanded = true;
        FrameworkElement? target = entry switch
        {
            "Start in tray" => StartupInTrayChoice,
            "Start RMPCS with Windows" => WindowsStartupChoice,
            "Include preview releases" => PreviewUpdatesChoice,
            "Install RMPCS updates" => CheckUpdatesButton,
            "Interface font" => FontChoice,
            "Activity text size" => ActivitySizeChoice,
            "Start page" => StartPageChoice,
            "Default cleanup age" => DefaultAgeChoice,
            _ => null
        };
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            var focus = target ?? FindSettingControl(section.Content as DependencyObject);
            (focus ?? section).BringIntoView();
            if (focus?.Focus() != true) section.Focus();
        }));
        return true;
    }

    private static Control? FindSettingControl(DependencyObject? node)
    {
        if (node is null) return null;
        if (node is Control { IsVisible: true, IsEnabled: true, Focusable: true, IsTabStop: true } control)
            return control;
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            if (FindSettingControl(child) is { } found) return found;
        return null;
    }
}
