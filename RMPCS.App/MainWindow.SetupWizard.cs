using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    // Called once after the main window renders on a normal, visible launch (never for hidden
    // sign-in starts, scheduled runs or test modes). Reading state failures never block startup.
    internal void OfferSetupWizardOnLaunch()
    {
        if (TestMode) return;
        bool offer;
        try { offer = SetupWizardPolicy.OfferOnLaunch(SettingsStore.HasSavedPreferences(), SettingsStore.LoadSetupRecord()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return; }
        if (offer) RunSetupWizard(firstRun: true);
    }
    private void RunSetupWizard_Click(object sender, RoutedEventArgs e) { if (!busy) RunSetupWizard(firstRun: false); }
    private void RunSetupWizard(bool firstRun)
    {
        var wizard = new SetupWizardWindow(this, preferences, firstRun);
        wizard.ShowDialog();
        SaveWizardResult(wizard.Outcome, wizard.Draft, firstRun);
    }
    private void SaveWizardResult(SetupOutcome outcome, SetupDraft draft, bool firstRun)
    {
        var next = outcome == SetupOutcome.Completed ? draft.ApplyTo(preferences) : null;
        var record = new SetupCompletion(SetupCompletion.CurrentVersion, outcome, DateTime.UtcNow, AppVersion);
        try
        {
            // Settings reruns record only completion; Later/Skip there never re-arm the first-run prompt.
            if (!TestMode && (firstRun || outcome == SetupOutcome.Completed)) SettingsStore.SaveSetup(next, record);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ThemeManager.Apply(preferences);
            Dialogs.Show(this, "Setup choices could not be saved. Your previous preferences remain active, and setup will be offered again next time.\n\n" + ex.Message, "RMPCS setup", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (next is not null)
        {
            preferences = next; PutPreferenceControls(); ApplyPreferences();
            Status.Text = "Setup saved. You can change these choices any time in Settings.";
            Log("Setup wizard saved interface preferences. No maintenance, startup, schedule, administrator or monitoring setting was changed.");
        }
        else if (firstRun) Log(outcome == SetupOutcome.Later ? "Setup postponed; it will be offered next time RMPCS opens. Settings > Run setup wizard opens it any time." : "Setup skipped. Settings > Run setup wizard opens it any time.");
    }

#if DEVELOPMENT_CHECKS
    internal void VerifySetupWizardUi(string output)
    {
        if (!TestMode) throw new InvalidOperationException("Setup wizard checks require an isolated test session.");
        int checks = 0; var initial = preferences;
        void Check(bool value, string what) { if (!value) throw new InvalidDataException("Setup wizard check failed: " + what); checks++; }
        var accentBefore = Application.Current.Resources["AccentBrush"] is System.Windows.Media.SolidColorBrush b ? b.Color : default;
        var wizard = new SetupWizardWindow(this, preferences, firstRun: true);
        try
        {
            wizard.Show();
            Check(wizard.StepIndex == 0 && wizard.FooterForChecks == "True|True|False|Start setup|True", "opens on Welcome with Skip, Later as cancel and Start setup as default");
            Snapshot(wizard, 0);
            wizard.GoNext(); Check(wizard.StepIndex == 1, "Start setup moves to Appearance");
            wizard.ChooseForChecks("Dark", "Electric Blue", closeTray: false, updates: true);
            Check(wizard.PreviewIsDraftForChecks, "appearance choices preview immediately");
            Snapshot(wizard, 1);
            for (int i = 2; i < SetupGuide.Steps.Count; i++) { wizard.GoNext(); Check(wizard.StepIndex == i, "Next reaches step " + (i + 1)); Snapshot(wizard, i); }
            Check(wizard.FooterForChecks.EndsWith("|Save and finish|True", StringComparison.Ordinal), "the final step offers Save and finish");
            var lines = wizard.ReviewLines;
            Check(lines.Count == 4 && lines.Any(l => l.StartsWith("Theme:", StringComparison.Ordinal)) && lines.Any(l => l.StartsWith("Accent color:", StringComparison.Ordinal)) && lines.Any(l => l.StartsWith("Close to the system tray:", StringComparison.Ordinal)) && lines.Any(l => l.StartsWith("Check for updates", StringComparison.Ordinal)), "review lists exactly the four edited choices");
            for (int i = 0; i < SetupGuide.Steps.Count; i++) wizard.GoBack();
            Check(wizard.StepIndex == 0 && preferences == initial, "Back returns to Welcome and navigation saves nothing");
            wizard.Finish(SetupOutcome.Later);
            Check(wizard.Outcome == SetupOutcome.Later && preferences == initial, "Later closes without changing preferences");
            Check(Application.Current.Resources["AccentBrush"] is System.Windows.Media.SolidColorBrush after && after.Color == accentBefore, "leaving without saving restores the previous appearance");

            var saving = new SetupWizardWindow(this, preferences, firstRun: false);
            saving.Show(); saving.ChooseForChecks("Dark", "Electric Blue", closeTray: false, updates: true);
            while (saving.StepIndex < SetupGuide.Steps.Count - 1) saving.GoNext();
            saving.GoNext();
            Check(saving.Outcome == SetupOutcome.Completed, "Save and finish completes the wizard");
            MainTabs.SelectedIndex = 5; ActivityLogSection.IsExpanded = false;
            SaveWizardResult(saving.Outcome, saving.Draft, firstRun: false);
            Check(!ActivityLogSection.IsExpanded && Activity.Text.Contains("Setup wizard saved", StringComparison.Ordinal), "saving from Settings logs the result without expanding the log over the page");
            Check(preferences.ThemeMode == "Dark" && preferences.AccentName == "Electric Blue" && !preferences.CloseToTray && preferences.CheckUpdatesOnLaunch, "saved choices are applied to the running app");
            Check(preferences.SidebarEnabled == initial.SidebarEnabled && preferences.Overlay == initial.Overlay && preferences.CleanupAgeDays == initial.CleanupAgeDays, "settings outside the wizard are unchanged");
            Check(CloseToTrayChoice.IsChecked == false && AutoUpdatesChoice.IsChecked == true, "Settings controls reflect the saved wizard choices");
        }
        finally { if (wizard.IsVisible) wizard.Close(); preferences = initial; PutPreferenceControls(); ApplyPreferences(); }
        File.WriteAllText(output, $"{checks} setup wizard UI checks passed. Test session only: no preferences or setup state were written, and no maintenance, elevation, startup, schedule, driver or monitoring change was made.\n");

        void Snapshot(Window window, int step)
        {
            window.UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)window.ActualWidth), Math.Max(1, (int)window.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(window); var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.ChangeExtension(output, $".step{step + 1}.png")); encoder.Save(stream);
        }
    }
#endif
}
