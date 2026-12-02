using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RMPCS.Core;

namespace RMPCS.App;

// Right-click menu on the overlay and on each widget. Every choice maps to an existing Settings
// option and is applied and saved through MainWindow, so the menu never adds a second settings model.
internal partial class MonitoringOverlay
{
    private MonitoringOverlay? host;
    private MonitoringOverlay Host => host ?? this;
    /// <summary>Raised on the shared host with the full overlay preferences to apply and save.</summary>
    internal event Action<OverlayPreferences>? ChangeRequested;
    /// <summary>Raised on the shared host to open the overlay section in Settings.</summary>
    internal event Action? SettingsRequested;

    private static readonly (string Label, Func<MetricViewPreferences, bool> Get, Func<MetricViewPreferences, bool, MetricViewPreferences> Set)[] Styles =
    [
        ("Numbers", v => v.Numbers, (v, on) => v with { Numbers = on }),
        ("Circle", v => v.Circle, (v, on) => v with { Circle = on }),
        ("Circle with value", v => v.CircleWithValue, (v, on) => v with { CircleWithValue = on }),
        ("Bar", v => v.Bar, (v, on) => v with { Bar = on }),
        ("Graph", v => v.Graph, (v, on) => v with { Graph = on }),
    ];

    // Live options include unsaved drags and widget locks, so a menu change never snaps windows back.
    private OverlayPreferences LiveOptions() => options.Widgets ? options with { WidgetLayoutJson = CaptureWidgetLayouts() } : options;

    private void Frame_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (options.ClickThrough || e.OriginalSource is Button) return;
        e.Handled = true;
        var menu = BuildMenu();
        menu.PlacementTarget = OverlayFrame; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    internal ContextMenu BuildMenu()
    {
        var o = Host.LiveOptions();
        var menu = new ContextMenu();
        void Request(OverlayPreferences next) => Host.ChangeRequested?.Invoke(next.Normalize());
        MenuItem Item(string header, bool isChecked, Action click, string? tip = null)
        {
            // All items reserve the check column so labels line up; the menu is rebuilt on every open.
            var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked, StaysOpenOnClick = false };
            if (tip is not null) item.ToolTip = tip;
            item.Click += (_, _) => click();
            return item;
        }
        MenuItem Group(string header, IEnumerable<MenuItem> children)
        {
            // Checkable items cannot open submenus in WPF, so headers indent by the check column instead.
            var group = new MenuItem { Header = header, Padding = new Thickness(34, 9, 14, 9) };
            foreach (var child in children) group.Items.Add(child);
            return group;
        }
        MenuItem Choice<T>(string header, IEnumerable<T> values, Func<T, string> label, T current, Func<T, OverlayPreferences> apply) =>
            Group(header, values.Select(v => Item(label(v), EqualityComparer<T>.Default.Equals(v, current), () => Request(apply(v)))));

        bool widget = widgetKey is not null;
        menu.Items.Add(new MenuItem { Header = widget ? HeaderCaption.Text + " widget" : "System overlay", IsEnabled = false, IsCheckable = true });
        if (widget) menu.Items.Add(Item("Lock this widget", options.Locked, () => Lock_Click(this, new RoutedEventArgs())));
        else menu.Items.Add(Item("Lock position", o.Locked, () => Request(o with { Locked = !o.Locked })));
        menu.Items.Add(Item("Always on top", o.Topmost, () => Request(o with { Topmost = !o.Topmost, PinToDesktop = false })));
        menu.Items.Add(Item("Pin to desktop", o.PinToDesktop, () => Request(o with { PinToDesktop = !o.PinToDesktop, Topmost = false }), "Keep behind ordinary application windows."));
        menu.Items.Add(Item("Transparent background", o.TransparentBackground, () => Request(o with { TransparentBackground = !o.TransparentBackground })));
        menu.Items.Add(Item("Separate widgets", o.Widgets, () => Request(o with { Widgets = !o.Widgets }), "Show each metric as its own movable widget."));
        menu.Items.Add(Item("Click-through", o.ClickThrough, () => Request(o with { ClickThrough = true, Locked = true }),
            "Clicks pass through to the window underneath. This menu is unavailable while it is on; turn it off in Settings."));
        menu.Items.Add(new Separator());

        var temps = o.Temperatures.Selected().Length > 0;
        menu.Items.Add(Group("Metrics",
        [
            Item("CPU", o.Cpu, () => Request(o with { Cpu = !o.Cpu })),
            Item("RAM", o.Memory, () => Request(o with { Memory = !o.Memory })),
            Item("Network", o.Network, () => Request(o with { Network = !o.Network })),
            Item("System drive", o.DiskSpace, () => Request(o with { DiskSpace = !o.DiskSpace })),
            Item("Windows uptime", o.Uptime, () => Request(o with { Uptime = !o.Uptime })),
            Item("Gaming metrics", o.Gaming.Enabled, () => Request(o with { Gaming = o.Gaming with { Enabled = !o.Gaming.Enabled } }), "Capture/probes must be started separately in System overlay."),
            temps ? Item("Temperatures", o.Temperatures.Enabled, () => Request(o with { Temperatures = o.Temperatures with { Enabled = !o.Temperatures.Enabled } }))
                  : new MenuItem { Header = "Temperatures (choose sensors in Settings)", IsEnabled = false, IsCheckable = true },
        ]));
        menu.Items.Add(Group("Display style", Styles.Select(s =>
        {
            bool all = Views(o).All(s.Get);
            return Item(s.Label, all, () => Request(SetStyle(o, s.Get, s.Set, !all)));
        })));
        menu.Items.Add(new Separator());
        menu.Items.Add(Choice("Update interval", new[] { 1, 2, 5 }, v => v == 1 ? "Every second" : $"Every {v} seconds", o.IntervalSeconds, v => o with { IntervalSeconds = v }));
        menu.Items.Add(Choice("Text size", new[] { 12, 14, 16, 18 }, v => v switch { 12 => "Small", 14 => "Standard", 16 => "Large", _ => "Extra large" }, o.TextSize, v => o with { TextSize = v }));
        menu.Items.Add(Choice("Width", new[] { 220, 280, 340,640,960,1280 }.Append(o.Width).Distinct(), v => v switch { 220 => "Narrow", 280 => "Standard", 340=>"Wide",_=>v+" px" }, o.Width, v => o.WithDimensions(v,o.Height)));
        menu.Items.Add(Choice("Height", new[] { 0,200,400,640,960 }.Append(o.Height).Distinct(), v => v==0?"Fit content":v+" px", o.Height, v => o.WithDimensions(o.Width,v)));
        menu.Items.Add(Choice("Metric layout", new[]{"Vertical","Horizontal"},v=>v,o.Layout,v=>o with{Layout=v}));
        menu.Items.Add(Choice("Alignment", new[]{"Left","Center","Right"},v=>v,o.Alignment,v=>o with{Alignment=v}));
        menu.Items.Add(Choice("Opacity", new[] { 50, 60, 70, 80, 90, 100 }, v => v + "%", o.OpacityPercent, v => o with { OpacityPercent = v }));
        menu.Items.Add(Choice("Font", new[] { "App font" }.Concat(FontCatalog.Names), v => v, o.Font, v => o with { Font = v }));
        menu.Items.Add(Choice("Network scale", new[] { 1, 10, 100, 1000 }, v => $"{v} MiB/s", o.NetworkScaleMiB, v => o with { NetworkScaleMiB = v }));
        if (!o.Widgets)
        {
            var corners = OverlayPreferences.Positions.Where(p => p != "Custom");
            var position = Choice("Position", corners, v => v, o.Position, v => o with { Position = v });
            if (o.Position == "Custom") position.Items.Add(new MenuItem { Header = "Custom (dragged)", IsCheckable = true, IsChecked = true, IsEnabled = false });
            menu.Items.Add(position);
            IReadOnlyList<MonitorChoice> displays;
            try { displays = SidebarDock.Choices().ToList(); } catch { displays = [new("Current", "Current monitor")]; }
            menu.Items.Add(Choice("Display", displays.Select(d => d.Key), k => displays.First(d => d.Key == k).Label, o.Monitor, k => o with { Monitor = k }));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Overlay settings…", false, () => Host.SettingsRequested?.Invoke()));
        if (widget)
        {
            menu.Items.Add(Item("Hide this widget", false, () => Hide()));
            menu.Items.Add(Item("Hide all widgets", false, () => Host.HideSession()));
        }
        else menu.Items.Add(Item("Hide overlay", false, () => HideSession()));
        return menu;
    }

    private static IEnumerable<MetricViewPreferences> Views(OverlayPreferences o)
    {
        if (o.Cpu) yield return o.CpuView!;
        if (o.Memory) yield return o.MemoryView!;
        if (o.Network) yield return o.NetworkView!;
        if (o.DiskSpace) yield return o.DiskView!;
        if (o.Uptime) yield return o.UptimeView!;
        if (o.Gaming.Keys().Any()) yield return o.Gaming.Views;
        if (o.Temperatures.Enabled && o.Temperatures.Selected().Length > 0) yield return o.Temperatures.Views;
    }

    // Applies one display style to every visible metric. A view is never left empty: Numbers stays on instead.
    private static OverlayPreferences SetStyle(OverlayPreferences o, Func<MetricViewPreferences, bool> get, Func<MetricViewPreferences, bool, MetricViewPreferences> set, bool on)
    {
        MetricViewPreferences Next(MetricViewPreferences v) { var n = set(v, on); return n.Any() ? n : n with { Numbers = true }; }
        return o with
        {
            CpuView = o.Cpu ? Next(o.CpuView!) : o.CpuView, MemoryView = o.Memory ? Next(o.MemoryView!) : o.MemoryView,
            NetworkView = o.Network ? Next(o.NetworkView!) : o.NetworkView, DiskView = o.DiskSpace ? Next(o.DiskView!) : o.DiskView,
            UptimeView = o.Uptime ? Next(o.UptimeView!) : o.UptimeView,
            Gaming = o.Gaming.Enabled ? o.Gaming with { Views = Next(o.Gaming.Views) } : o.Gaming,
            Temperatures = o.Temperatures.Enabled ? o.Temperatures with { Views = Next(o.Temperatures.Views) } : o.Temperatures,
        };
    }
}
