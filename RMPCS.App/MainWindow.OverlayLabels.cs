using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    private sealed record OverlayLabelChoice(string Key, string Name);
    private Dictionary<string, string> overlayLabelDraft = new(StringComparer.Ordinal);
    private string? overlayLabelKey;
    private bool loadingOverlayLabels;

    private void RefreshOverlayLabels(bool reload = false)
    {
        if (OverlayLabelMetricChoice is null || OverlayLabelText is null) return;
        if (reload) { overlayLabelDraft = OverlayLabels.Parse(preferences.Overlay.LabelsJson); overlayLabelKey = null; }
        else CaptureOverlayLabel();
        loadingOverlayLabels = true;
        try
        {
            var choices = WidgetLayout.Metrics.Select(key => new OverlayLabelChoice(key, key switch
            {
                "CPU" => "CPU", "RAM" => "RAM", "Download" => "Network download", "Upload" => "Network upload",
                "Drive" => "System drive available", "Uptime" => "Windows uptime", _ => MonitoringOverlay.GamingLabel(key)
            })).ToList();
            choices.AddRange(sensorCatalog.Values.OrderBy(s => s.Category).ThenBy(s => s.Name)
                .Select(s => new OverlayLabelChoice("Temp:" + s.Key, s.Category + " · " + s.Name + " [" + s.Provider + "]")));
            foreach (string key in overlayLabelDraft.Keys.Where(k => !choices.Any(c => c.Key == k)))
                choices.Add(new(key, "Saved temperature sensor (" + key[5..13] + ")"));
            OverlayLabelMetricChoice.ItemsSource = choices;
            OverlayLabelMetricChoice.SelectedValue = choices.Any(c => c.Key == overlayLabelKey) ? overlayLabelKey : "CPU";
            overlayLabelKey = OverlayLabelMetricChoice.SelectedValue as string;
            LoadOverlayLabel();
        }
        finally { loadingOverlayLabels = false; }
    }
    private void CaptureOverlayLabel()
    {
        if (loadingOverlayLabels || overlayLabelKey is null || OverlayLabelText is null) return;
        string label = OverlayLabels.Clean(OverlayLabelText.Text);
        if (label.Length == 0) overlayLabelDraft.Remove(overlayLabelKey);
        else overlayLabelDraft[overlayLabelKey] = label;
    }
    private string CaptureOverlayLabels()
    {
        CaptureOverlayLabel();
        return OverlayLabels.Save(overlayLabelDraft);
    }
    private void LoadOverlayLabel() => OverlayLabelText.Text = overlayLabelKey is not null && overlayLabelDraft.TryGetValue(overlayLabelKey, out var label) ? label : "";
    private void OverlayLabelMetric_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loadingOverlayLabels || OverlayLabelText is null) return;
        CaptureOverlayLabel();
        overlayLabelKey = OverlayLabelMetricChoice.SelectedValue as string;
        LoadOverlayLabel();
    }
    private void OverlayLabelReset_Click(object sender, RoutedEventArgs e) => OverlayLabelText.Clear();
}
