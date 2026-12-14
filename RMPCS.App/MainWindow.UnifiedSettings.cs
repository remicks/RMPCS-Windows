using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private void JumpSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && FindName(name) is FrameworkElement element)
        {
            if (name == "SettingsAppearance") AppearanceSection.IsExpanded = true;
            if (name == "SettingsUpdates") UpdatesSection.IsExpanded = true;
            element.BringIntoView();
            element.Focus();
        }
    }

    private void DiscardSettings_Click(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        startInTrayEdited = false;
        PutPreferenceControls();
        if (loadedStartup is { } startup)
        {
            WindowsStartupChoice.IsChecked = startup.Enabled;
            WindowsStartupScope.SelectedIndex = startup.Scope == AppStartupScope.AllUsers ? 1 : 0;
            PutStartInTrayChoice();
            StartupOptions_Changed(this, e);
        }
        ThemeManager.Apply(preferences);
        ThemeStatus.Text = "Saved appearance restored. Windows High Contrast takes priority.";
        PreferencesStatus.Text = "Pending changes discarded. Previously saved settings were not changed.";
    }

    private void SetPreviewAccent(string accent)
    {
        bool wasLoading = loadingAppearance;
        loadingAppearance = true;
        try
        {
            AccentChoice.SelectedItem = "Custom";
            CustomAccentHex.Text = accent;
            var (r, g, b) = ThemeCatalog.Components(accent);
            AccentRed.Text = r.ToString(System.Globalization.CultureInfo.InvariantCulture);
            AccentGreen.Text = g.ToString(System.Globalization.CultureInfo.InvariantCulture);
            AccentBlue.Text = b.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        finally { loadingAppearance = wasLoading; }
        PreviewAppearance();
    }

    private void ResetAppearancePreview_Click(object sender, RoutedEventArgs e)
    {
        loadingAppearance = true;
        try
        {
            var defaults = new AppPreferences();
            ThemeModeChoice.SelectedItem = defaults.ThemeMode;
            FontChoice.SelectedItem = defaults.UiFont;
            SetPreviewAccent(defaults.CustomAccent);
            AccentChoice.SelectedItem = defaults.AccentName;
        }
        finally { loadingAppearance = false; }
        PreviewAppearance();
    }

    private static string LocalPalettePath(string file)
    {
        var path = Path.GetFullPath(file);
        SafeFileScope.LocalFile(path);
        return path;
    }

    private static void WithPaletteParents(string path, Action action)
    {
        // Lock and verify each ancestor against rename/delete while opening the leaf.
        var parents = RecycleBinShell.LockParents(path);
        try { action(); }
        finally { for (int i = parents.Count - 1; i >= 0; i--) parents[i].Dispose(); }
    }

    private void ImportPalette_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        var dialog = new OpenFileDialog { Title = "Preview an accent palette", Filter = "Family palette (*.palette.json)|*.palette.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = LocalPalettePath(dialog.FileName);
            WithPaletteParents(path, () =>
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                DiagnosticArchive.ValidateDestination(stream, path);
                SetPreviewAccent(FamilyPalette.Read(stream));
            });
            ThemeStatus.Text = "Accent palette preview. Save changes to keep it, or discard to restore. Windows High Contrast takes priority.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        { ThemeStatus.Text = "Could not import palette: " + ex.Message; }
    }

    private void ExportPalette_Click(object sender, RoutedEventArgs e)
    {
        if (TestMode) return;
        if (AccentChoice.SelectedItem as string == "Custom" && !ValidCustomControls())
        { ThemeStatus.Text = "Enter a valid accent before exporting."; return; }
        var preview = AppearancePreview();
        var dialog = new SaveFileDialog { Title = "Export the current accent to a new file", Filter = "Family palette (*.palette.json)|*.palette.json", FileName = "RMPCS.palette.json", DefaultExt = ".palette.json", AddExtension = true, OverwritePrompt = false };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = LocalPalettePath(dialog.FileName);
            WithPaletteParents(path, () =>
            {
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                DiagnosticArchive.ValidateDestination(stream, path);
                stream.Write(FamilyPalette.Export(ThemeCatalog.Accent(preview.AccentName, preview.CustomAccent)));
            });
            ThemeStatus.Text = "Accent exported. Pending settings were not saved.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        { ThemeStatus.Text = "Could not export palette: " + ex.Message; }
    }
}
