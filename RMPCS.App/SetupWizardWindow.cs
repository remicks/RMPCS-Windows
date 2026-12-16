using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

// First-run setup wizard. Choices stay in a draft until "Save and finish"; this window never
// writes preferences itself. Appearance previews live and is reverted unless the draft is saved.
internal sealed class SetupWizardWindow : Window
{
    private readonly AppPreferences original;
    private readonly SetupGuide guide = new();
    private readonly TextBlock progress = new() { FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 6) };
    private readonly ProgressBar bar = new() { Height = 4, Minimum = 0, Maximum = SetupGuide.Steps.Count, Margin = new(0, 0, 0, 18), IsHitTestVisible = false };
    private readonly TextBlock title = new() { FontSize = 22, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock body = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new(0, 12, 0, 16) };
    private readonly Dictionary<string, FrameworkElement> pages = new(StringComparer.Ordinal);
    private readonly ComboBox theme = new(), accent = new(), font = new(), startPage = new();
    private readonly CheckBox closeToTray = Switch("Close the window to the system tray"), minimizeToTray = Switch("Minimize to the system tray"),
        checkUpdates = Switch("Check for updates when RMPCS starts"), previews = Switch("Include preview / prerelease builds"),
        technical = Switch("Show technical names, such as DISM and SFC"), notify = Switch("Notify when maintenance finishes or needs review"),
        restorePoint = Switch("Request a restore point before manual Windows repairs");
    private readonly StackPanel reviewList = new();
    private readonly Button skip = new() { Content = "Skip setup" }, later = new() { Content = "Later", IsCancel = true },
        back = new() { Content = "Back" }, next = new() { Content = "Next", IsDefault = true, MinWidth = 110 };
    private bool loading;
    internal SetupOutcome Outcome { get; private set; } = SetupOutcome.Later;
    internal SetupDraft Draft { get; private set; }
    internal int StepIndex => guide.Index;
    internal IReadOnlyList<string> ReviewLines => SetupDraft.Review(original, Draft.ApplyTo(original));

    internal SetupWizardWindow(Window owner, AppPreferences current, bool firstRun)
    {
        original = current.Normalize(); Draft = SetupDraft.From(original);
        Title = firstRun ? "Welcome to RMPCS · Setup" : "RMPCS · Setup wizard";
        Width = 640; Height = 640; MinWidth = 500; MinHeight = 480;
        MaxWidth = SystemParameters.WorkArea.Width; MaxHeight = SystemParameters.WorkArea.Height;
        if (owner.IsVisible) { Owner = owner; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = owner.Icon;
        SetResourceReference(BackgroundProperty, "WindowBrush"); SetResourceReference(ForegroundProperty, "TextBrush"); SetResourceReference(FontFamilyProperty, "UiFontFamily");
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
        bar.SetResourceReference(ForegroundProperty, "AccentBrush"); bar.SetResourceReference(BackgroundProperty, "RaisedBrush"); bar.BorderThickness = new(0);
        progress.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
        body.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        next.SetResourceReference(StyleProperty, "PrimaryButton");

        theme.ItemsSource = ThemeCatalog.Modes;
        accent.ItemsSource = ThemeCatalog.Presets.Select(p => p.Name).Concat(original.AccentName == "Custom" ? ["Custom"] : Array.Empty<string>()).ToArray();
        font.ItemsSource = FontCatalog.Names;
        startPage.ItemsSource = PageCatalog.All; startPage.DisplayMemberPath = "Label"; startPage.SelectedValuePath = "Key";
        var overview = new StackPanel(); overview.Children.Add(new TextBlock { Text = "You'll choose:", FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new(0, 0, 0, 6) });
        foreach (string item in new[] { "Theme, accent color and font", "Tray behavior and the page RMPCS opens on", "Update checks and technical names", "An optional restore point before repairs" })
            overview.Children.Add(new TextBlock { Text = "• " + item, FontSize = 14, Margin = new(0, 2, 0, 2) });
        overview.Children.Add(Note("Takes about a minute. Every choice can be changed later in Settings."));
        var welcomeBorder = new Border { CornerRadius = new(8), Padding = new(16), Child = overview }; welcomeBorder.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
        pages["Welcome"] = welcomeBorder;
        pages["Appearance"] = Panel(Labeled("App theme", theme), Labeled("Accent color", accent), Labeled("Font", font), Note("More palettes, custom HEX/RGB colors and the sidebar layout are in Settings."));
        pages["Window"] = Panel(closeToTray, minimizeToTray, Labeled("Open the app on", startPage), Note("Starting RMPCS when you sign in is a separate, opt-in choice in Settings > Window & tray > Windows startup. Windows asks for administrator approval before startup; cancelling leaves RMPCS closed. Startup is not enabled here."));
        pages["Updates"] = Panel(checkUpdates, previews, technical, notify, Note("Update checks contact api.github.com without credentials. No PC information or logs are sent."));
        pages["Safety"] = Panel(restorePoint, Note("Applies only to manual DISM, SFC and Search resets. If Windows can't confirm a new restore point, RMPCS asks before continuing."));
        var reviewBorder = new Border { CornerRadius = new(8), Padding = new(16), Child = reviewList }; reviewBorder.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
        pages["Finish"] = reviewBorder;
        var stepHost = new Grid(); foreach (var page in pages.Values) stepHost.Children.Add(page);

        var content = new StackPanel { Margin = new(28, 24, 28, 12) };
        content.Children.Add(progress); content.Children.Add(bar); content.Children.Add(title); content.Children.Add(body); content.Children.Add(stepHost);
        var buttons = new DockPanel { Margin = new(28, 10, 20, 20), LastChildFill = false };
        DockPanel.SetDock(skip, Dock.Left); buttons.Children.Add(skip);
        var right = new StackPanel { Orientation = Orientation.Horizontal }; right.Children.Add(later); right.Children.Add(back); right.Children.Add(next);
        DockPanel.SetDock(right, Dock.Right); buttons.Children.Add(right);
        var root = new Grid(); root.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; root.Children.Add(scroll);
        var divider = new Border { BorderThickness = new(0, 1, 0, 0), Child = buttons }; divider.SetResourceReference(Border.BorderBrushProperty, "SubtleBorderBrush");
        Grid.SetRow(divider, 1); root.Children.Add(divider); Content = root;

        Put();
        foreach (var box in new[] { theme, accent, font }) box.SelectionChanged += (_, _) => { if (!loading) { Read(); ThemeManager.Apply(Draft.ApplyTo(original)); } };
        startPage.SelectionChanged += (_, _) => { if (!loading) Read(); };
        foreach (var choice in new[] { closeToTray, minimizeToTray, checkUpdates, previews, technical, notify, restorePoint }) choice.Click += (_, _) => Read();
        back.Click += (_, _) => GoBack(); next.Click += (_, _) => GoNext();
        later.Click += (_, _) => Finish(SetupOutcome.Later);
        skip.Click += (_, _) => Finish(SetupOutcome.Skipped);
        Closed += (_, _) => { if (Outcome != SetupOutcome.Completed) ThemeManager.Apply(original); };
        ContentRendered += (_, _) => next.Focus();
        Refresh();
    }
    internal void GoNext() { if (guide.CanNext) { guide.Next(); Refresh(); } else Finish(SetupOutcome.Completed); }
    internal void GoBack() { guide.Back(); Refresh(); }
    internal void Finish(SetupOutcome outcome) { Read(); Outcome = outcome; Close(); }
    // Test hook: simulates a user editing the visible controls.
    internal void ChooseForChecks(string themeMode, string accentName, bool closeTray, bool updates)
    { theme.SelectedItem = themeMode; accent.SelectedItem = accentName; closeToTray.IsChecked = closeTray; checkUpdates.IsChecked = updates; Read(); }
    internal bool PreviewIsDraftForChecks => Application.Current.Resources["AccentBrush"] is System.Windows.Media.SolidColorBrush brush &&
        brush.Color == (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(ThemeCatalog.Accent(Draft.AccentName, original.CustomAccent));
    internal string FooterForChecks => $"{skip.IsEnabled}|{later.IsCancel}|{back.IsEnabled}|{next.Content}|{next.IsDefault}";

    private void Put()
    {
        loading = true;
        try
        {
            theme.SelectedItem = Draft.ThemeMode; accent.SelectedItem = Draft.AccentName; font.SelectedItem = Draft.UiFont; startPage.SelectedValue = Draft.StartPage;
            closeToTray.IsChecked = Draft.CloseToTray; minimizeToTray.IsChecked = Draft.MinimizeToTray; checkUpdates.IsChecked = Draft.CheckUpdatesOnLaunch;
            previews.IsChecked = Draft.IncludePrereleases; technical.IsChecked = Draft.ShowTechnicalNames; notify.IsChecked = Draft.CompletionNotifications; restorePoint.IsChecked = Draft.RestoreBeforeRepair;
        }
        finally { loading = false; }
    }
    private void Read()
    {
        if (loading) return;
        Draft = Draft with
        {
            ThemeMode = theme.SelectedItem as string ?? Draft.ThemeMode, AccentName = accent.SelectedItem as string ?? Draft.AccentName, UiFont = font.SelectedItem as string ?? Draft.UiFont,
            StartPage = startPage.SelectedValue as string ?? Draft.StartPage, CloseToTray = closeToTray.IsChecked == true, MinimizeToTray = minimizeToTray.IsChecked == true,
            CheckUpdatesOnLaunch = checkUpdates.IsChecked == true, IncludePrereleases = previews.IsChecked == true, ShowTechnicalNames = technical.IsChecked == true,
            CompletionNotifications = notify.IsChecked == true, RestoreBeforeRepair = restorePoint.IsChecked == true
        };
    }
    private void Refresh()
    {
        var step = guide.Current;
        progress.Text = $"STEP {guide.Index + 1} OF {SetupGuide.Steps.Count}"; bar.Value = guide.Index + 1;
        title.Text = step.Title; body.Text = step.Body;
        foreach (var (key, page) in pages) page.Visibility = key == step.Key ? Visibility.Visible : Visibility.Collapsed;
        if (step.Key == "Finish") RenderReview();
        back.IsEnabled = guide.CanBack;
        next.Content = guide.CanNext ? guide.Index == 0 ? "Start setup" : "Next" : "Save and finish";
    }
    private void RenderReview()
    {
        reviewList.Children.Clear();
        var lines = ReviewLines;
        var heading = new TextBlock { Text = lines.Count == 0 ? "No changes" : $"{lines.Count} change{(lines.Count == 1 ? "" : "s")} to save", FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new(0, 0, 0, 8) };
        reviewList.Children.Add(heading);
        if (lines.Count == 0) reviewList.Children.Add(Note("Your current settings stay as they are. Save and finish just marks setup as done."));
        foreach (string line in lines) reviewList.Children.Add(new TextBlock { Text = "• " + line, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new(0, 2, 0, 2) });
    }
    private static CheckBox Switch(string text) { var box = new CheckBox { Content = text }; box.SetResourceReference(StyleProperty, "SettingSwitch"); return box; }
    private static StackPanel Panel(params UIElement[] children) { var panel = new StackPanel(); foreach (var child in children) panel.Children.Add(child); return panel; }
    private static StackPanel Labeled(string label, ComboBox box) { box.SetValue(AutomationProperties.NameProperty, label); var panel = new StackPanel(); panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(box); return panel; }
    private static TextBlock Note(string text) { var note = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new(0, 6, 0, 4) }; note.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush"); return note; }
}
