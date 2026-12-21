using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private AppPreferences preferences = new();
    internal bool? StartInTrayPreference => preferences.StartInTray;
    private int? appliedCleanupAge;
    private readonly CancellationTokenSource windowLifetime = new();
    private ReleaseOffer? updateOffer;
    private bool checkingUpdates;
    private CancellationTokenSource? cancelableUpdate;
    private void SetUpdateCancellation(CancellationTokenSource? operation)
    {
        cancelableUpdate = operation;
        CancelUpdateButton.Visibility = operation is null ? Visibility.Collapsed : Visibility.Visible;
        CancelUpdateButton.IsEnabled = operation is not null;
    }
    private void CancelUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (cancelableUpdate is not { } operation) return;
        CancelUpdateButton.IsEnabled = false;
        operation.Cancel();
    }
    private readonly UpdateOfferScope releaseOfferScope = new();
    private long updateOfferStamp;
    internal static string AppVersion => Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    private void InitializePreferences()
    {
        string? warning = null;
        preferences = TestMode ? new() : SettingsStore.Load(out warning);
        StartPageChoice.ItemsSource = PageCatalog.All;StartPageChoice.DisplayMemberPath="Label";StartPageChoice.SelectedValuePath="Key";
        ActivitySizeChoice.ItemsSource = Enumerable.Range(11, 8).ToArray();
        InitializeAppearance(); InitializeSidebar(); InitializeOverlay(); InitializeTrayControls();InitializeFileTools();
        PutPreferenceControls(); ApplyPreferences();
        MainTabs.SelectedIndex = Array.IndexOf(AppPreferences.Pages, preferences.StartPage);
        InitializeNavigation();
        UpdateCurrentVersion.Text = $"Current version: v{AppVersion}";
        VersionLabel.Text = $"Rusty's PC Toolkit • RMPCS {AppVersion}";
        RefreshInstallPreference(); RefreshAppStartup(); RefreshHelp();
        SupportSummary.Text = $"Rusty's PC Toolkit / RMPCS {AppVersion}\nWindows: {Environment.OSVersion.Version}\n.NET: {Environment.Version}\nArchitecture: OS {RuntimeInformation.OSArchitecture}, process {RuntimeInformation.ProcessArchitecture}\nSession: {(admin ? "Administrator" : "Standard")}\nEdition: {(TaskSchedulerService.IsInstalled ? "Installed" : "Portable / development")}";
        Closed += (_, _) => { windowLifetime.Cancel(); windowLifetime.Dispose(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.F1) { ShowPage("Help"); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.F && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control && MainTabs.SelectedIndex == Array.IndexOf(AppPreferences.Pages, "Settings")) { SettingsSearchBox.Focus(); SettingsSearchBox.SelectAll(); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.OemComma && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control) { ShowPage("Settings"); e.Handled = true; }
        };
        if (warning is not null) { PreferencesStatus.Text = warning; Log(warning); }
    }
    private void PutPreferenceControls()
    {
        PutAppearanceControls(); PutSidebarControls(); PutOverlayControls(); PutTrayControls();
        PutStartInTrayChoice();
        CloseToTrayChoice.IsChecked = preferences.CloseToTray;
        MinimizeToTrayChoice.IsChecked = preferences.MinimizeToTray;
        ShowTaskbarButtonChoice.IsChecked = preferences.ShowTaskbarButton; ConfirmExitChoice.IsChecked = preferences.ConfirmExit; RememberWindowChoice.IsChecked = preferences.RememberWindow;
        TrayNotificationsChoice.IsChecked = preferences.TrayNotifications;
        CompletionNotificationsChoice.IsChecked = preferences.CompletionNotifications;
        RestoreBeforeRepairChoice.IsChecked = preferences.RestoreBeforeRepair;
        TechnicalNamesChoice.IsChecked=preferences.ShowTechnicalNames;
        ExpandDetailsChoice.IsChecked=preferences.ExpandTechnicalDetails;
        AutoUpdatesChoice.IsChecked = preferences.CheckUpdatesOnLaunch;
        PreviewUpdatesChoice.IsChecked = preferences.IncludePrereleases;
        RefreshUpdateReadinessCard();
        StartPageChoice.SelectedValue = preferences.StartPage;
        ActivitySizeChoice.SelectedItem = preferences.ActivityFontSize;
        DefaultAgeChoice.SelectedIndex = preferences.CleanupAgeDays switch { 1 => 0, 30 => 2, _ => 1 };
    }
    private void ApplyPreferences()
    {
        RefreshUpdateChannel();
        ThemeManager.Apply(preferences);
        ApplyInformationPreferences();
        Activity.FontSize = preferences.ActivityFontSize;
        if(appliedCleanupAge!=preferences.CleanupAgeDays)Age.SelectedIndex = preferences.CleanupAgeDays switch { 1 => 1, 30 => 3, _ => 2 };
        appliedCleanupAge=preferences.CleanupAgeDays;
        RefreshTrayHint(); ApplyWindowOptions();
        ApplySidebarPreferences();
        ApplyOverlayPreferences();
    }
    private void SavePreferences_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        if(AccentChoice.SelectedItem as string=="Custom"&&!ValidCustomControls()){PreferencesStatus.Text="Custom accent is invalid. Enter a six-digit HEX color or RGB values from 0 to 255 before saving.";return;}
        var next = SidebarChoices(preferences with
        {
            ThemeMode = AppearancePreview().ThemeMode, AccentName = AppearancePreview().AccentName, CustomAccent = AppearancePreview().CustomAccent,
            UiFont = AppearancePreview().UiFont,
            ShowTechnicalNames=TechnicalNamesChoice.IsChecked==true,ExpandTechnicalDetails=ExpandDetailsChoice.IsChecked==true,
            StartInTray = startInTrayEdited ? StartupInTrayChoice.IsChecked == true : preferences.StartInTray,
            CloseToTray = CloseToTrayChoice.IsChecked == true, MinimizeToTray = MinimizeToTrayChoice.IsChecked == true,
            ShowTaskbarButton = ShowTaskbarButtonChoice.IsChecked == true, ConfirmExit = ConfirmExitChoice.IsChecked == true, RememberWindow = RememberWindowChoice.IsChecked == true,
            TrayNotifications = TrayNotificationsChoice.IsChecked == true, CheckUpdatesOnLaunch = AutoUpdatesChoice.IsChecked == true,
            CompletionNotifications = CompletionNotificationsChoice.IsChecked == true,
            RestoreBeforeRepair = RestoreBeforeRepairChoice.IsChecked == true,
            IncludePrereleases = PreviewUpdatesChoice.IsChecked == true, StartPage = StartPageChoice.SelectedValue as string ?? "Health",
            ActivityFontSize = ActivitySizeChoice.SelectedItem is int size ? size : 12,
            CleanupAgeDays = DefaultAgeChoice.SelectedIndex switch { 0 => 1, 2 => 30, _ => 7 },
            TrayMenu = trayDraft
        }).Normalize();
        try
        {
            bool repaired = !TestMode && SettingsStore.Save(next, repairCorrupt: true);
            preferences = next; startInTrayEdited = false; ApplyPreferences();
            RefreshStartupPlanPreview();
            trayDraft = next.TrayMenu; RefreshTrayLists(); TrayMenuStatus.Text = "Tray menu saved.";
            PreferencesStatus.Text = (repaired ? "Corrupt preferences were backed up and replaced. Settings saved." : "Settings saved, including the sidebar and tray menu.") + SaveWindowsStartup() + " Startup page and automatic update checks apply at the next launch.";
        }
        catch { PreferencesStatus.Text = "Preferences could not be saved. Your previous preferences remain active."; }
    }
    private void ResetPreferences_Click(object sender, RoutedEventArgs e)
    {
        if (busy || !Confirm("Reset interface, tray and update preferences to defaults?\n\nThis does not change startup/schedules, installed shortcuts, administrator preference, startup-entry backups or saved logs.", "Reset preferences")) return;
        try
        {
            var defaults = new AppPreferences(); bool repaired = !TestMode && SettingsStore.Save(defaults, repairCorrupt: true);
            ResetOverlaySession(); preferences = defaults; startInTrayEdited = false; PutPreferenceControls(); ApplyPreferences(); RefreshStartupPlanPreview(); PreferencesStatus.Text = (repaired ? "Corrupt preferences were backed up. " : "") + "Interface preferences reset. Overlay and automatic update checks are off.";
        }
        catch { PreferencesStatus.Text = "Preferences could not be reset."; }
    }
    private void RefreshInstallPreference()
    {
        bool installed = TaskSchedulerService.IsInstalled;
        InstallModeLabel.Text = installed ? "Installed edition. Desktop and Start Menu entries are managed by setup." : "Portable/development edition. Administrator access is required at every launch.";
        InstalledAdminChoice.IsChecked = true;
        InstalledAdminChoice.IsEnabled = false;
    }
    internal async void BeginAutomaticUpdateCheck()
    {
        ReportFinishedUpdate();
        if (TestMode || !preferences.CheckUpdatesOnLaunch || !SettingsStore.TryClaimAutomaticCheck()) return;
        await CheckUpdatesAsync(preferences.IncludePrereleases, automatic: true);
    }
    private void RefreshUpdateChannel()
    {
        RefreshUpdateReadinessCard();
        if (!releaseOfferScope.SetChannel(preferences.IncludePrereleases)) return;
        updateOffer = null;
        OpenUpdateButton.IsEnabled = false;
        UpdateNotes.Text = "";
        ResetUpdateDownload(null, false);
        UpdateStatus.Text = "Release channel changed. Check for updates again.";
    }
    private bool OfferIsCurrent(ReleaseOffer offer, long stamp) =>
        releaseOfferScope.Accepts(stamp, offer) && ReferenceEquals(updateOffer, offer);

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await CheckUpdatesAsync(preferences.IncludePrereleases);
    private async Task CheckUpdatesAsync(bool includePreview, bool automatic = false)
    {
        if (checkingUpdates || TestMode) return;
        RefreshUpdateChannel();
        long stamp = releaseOfferScope.Stamp;
        checkingUpdates = true; CheckUpdatesButton.IsEnabled = false; OpenUpdateButton.IsEnabled = false;
        updateOffer = null; ResetUpdateDownload(null, false); UpdateNotes.Text = ""; UpdateStatus.Text = "Checking official GitHub release metadata…";
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        SetUpdateCancellation(operation);
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false };
            using var client = new HttpClient(handler);
            var result = await new UpdateChecker(client).CheckAsync(AppVersion, includePreview, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (!releaseOfferScope.Accepts(stamp, result.Latest)) return;
            RecordSuccessfulUpdateCheck(includePreview, DateTimeOffset.Now);
            updateOfferStamp = stamp;
            UpdateStatus.Text = $"{result.Message}\nChecked {DateTime.Now:g} • {(includePreview ? "Stable + preview" : "Stable only")}";
            updateOffer = result.Latest; OpenUpdateButton.IsEnabled = updateOffer is not null; ResetUpdateDownload(result.Latest, result.Newer);
            UpdateNotes.Text = result.Latest?.Notes ?? "No release notes available for this check.";
            if (result.Newer) Log("A newer RMPCS release is available. Open Settings > Updates to review its notes and install it.");
            if (result.Newer && automatic && result.Latest is { } found) NotifyUpdateFound(found.Tag);
        }
        catch (OperationCanceledException) { if (!windowLifetime.IsCancellationRequested && releaseOfferScope.Accepts(stamp)) UpdateStatus.Text = operation.IsCancellationRequested ? "Update check canceled. Choose Check for updates to retry." : "GitHub metadata check timed out. Try again or open Releases."; }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or System.IO.InvalidDataException or System.IO.IOException)
        { if (releaseOfferScope.Accepts(stamp)) UpdateStatus.Text = "Update checking could not complete. Check your connection or open the official Releases page. No update status was confirmed."; }
        finally { SetUpdateCancellation(null); checkingUpdates = false; CheckUpdatesButton.IsEnabled = true; InstallUpdateButton.IsEnabled = updateNewer && !busy; }
    }
    // v1.0.7: automatic checks announce a newer release in the tray; clicking the notice opens GitHub updates.
    internal string? UpdateNoticeText(string tag) => tray is { Available: true } ? UpdateNotice.Text(tag) : null;
    private void NotifyUpdateFound(string tag)
    {
        if (UpdateNoticeText(tag) is not string text) return;
        tray!.Notify(text, () => { ShowFromTray(); ShowUpdates_Click(this, new RoutedEventArgs()); });
    }
    private void OpenUpdate_Click(object sender, RoutedEventArgs e) { if (updateOffer is { } offer && OfferIsCurrent(offer, updateOfferStamp)) OpenLink(offer.Url); }
    private void Releases_Click(object sender, RoutedEventArgs e) => OpenLink(ProductInfo.Releases);
    private void Project_Click(object sender, RoutedEventArgs e) => OpenLink(ProductInfo.GitHub);
    private void Issues_Click(object sender, RoutedEventArgs e) => OpenLink(ProductInfo.Issues);
    private void LootDrop_Click(object sender, RoutedEventArgs e) => OpenLink(ProductInfo.LootDrop);
    private void Discord_Click(object sender, RoutedEventArgs e) => OpenLink(ProductInfo.Support);
    private void OpenLink(string target)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Port != 443 || uri.UserInfo.Length != 0) return;
        bool allowed = target == ProductInfo.Support || (uri.Host == "github.com" && (uri.AbsolutePath == "/" + ProductInfo.Repository || uri.AbsolutePath.StartsWith("/" + ProductInfo.Repository + "/", StringComparison.Ordinal) || uri.AbsolutePath == "/remicks/LootDrop-Windows"));
        if (!allowed) return;
        // Opened through the desktop shell, so the browser runs as your normal account, not as administrator.
        try { TrayActionRunner.OpenLink(uri); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.IO.IOException) { Log("The browser could not be opened. Official project: " + target); }
    }
    private void ShowUpdates_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("Settings");
        UpdatesSection.IsExpanded = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => UpdatesHeading.BringIntoView()));
    }
    private void HelpSearch_Changed(object sender, TextChangedEventArgs e) => RefreshHelp();
    private void HelpTopic_Click(object sender,RoutedEventArgs e)
    {if(sender is Button{Tag:string topic}){HelpSearch.Text=topic;RefreshHelp();var article=HelpCatalog.Search(topic).FirstOrDefault(a=>a.Title.StartsWith(topic,StringComparison.OrdinalIgnoreCase));if(article is not null)HelpResults.SelectedItem=article;HelpBody.Focus();}}
    private void RefreshHelp()
    {
        if (HelpResults is null || HelpBody is null || HelpSearch is null) return;
        var items = HelpCatalog.Search(HelpSearch.Text); HelpResults.ItemsSource = items;
        if (items.Count > 0) HelpResults.SelectedIndex = 0; else HelpBody.Text = "No matching help topics. Try a shorter search such as cleanup, updates, DNS, tray or administrator.";
    }
    private void HelpSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (HelpBody is not null && HelpResults.SelectedItem is HelpArticle article) HelpBody.Text = article.Body;
        if (HelpOpenSetting is not null) HelpOpenSetting.Visibility = HelpResults.SelectedItem is HelpArticle { Section: not null } ? Visibility.Visible : Visibility.Collapsed;
    }
    private void CopySupport_Click(object sender, RoutedEventArgs e)
    { try { Clipboard.SetText(SupportSummary.Text); Log("Support summary copied. Review it before sharing; health reports, startup commands and logs are excluded."); } catch { Log("Clipboard is unavailable. Select and copy the support summary text manually."); } }
    private void ClearActivity_Click(object sender, RoutedEventArgs e)
    { if (busy) return; Activity.Clear(); RunSummaryText.Clear(); ActivityLastRun.Text=""; SummaryExpander.Visibility = ActivityLastRunCard.Visibility = Visibility.Collapsed; Status.Text = "Activity view cleared. Saved run logs remain in History."; }
}
