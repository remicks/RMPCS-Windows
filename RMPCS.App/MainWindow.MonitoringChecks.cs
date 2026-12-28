using System.IO;
using System.Windows;
using RMPCS.Core;

namespace RMPCS.App;

public partial class MainWindow
{
    internal async Task VerifyMonitoringUiAsync(string output)
    {
        if (!TestMode) throw new InvalidOperationException("Monitoring UI checks require an isolated test session.");
        int checks = 0;
        void Check(bool value, string label) { if (!value) throw new InvalidDataException(label); checks++; }
        var initial = preferences;
        // Construct inert ACLs in memory; never touch real ProgramData or a live feed.
        var reader=new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1001");
        var otherReader=new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1002");
        var admins=new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid,null);
        var acl=TemperatureFeedFile.SecurityFor(reader);
        Check(TemperatureFeedFile.ExactFileAcl(acl,reader) && !TemperatureFeedFile.ExactFileAcl(acl,otherReader),
            "temperature file ACL is exact, protected and bound to the selected reader SID");
        acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(otherReader,System.Security.AccessControl.FileSystemRights.Read, System.Security.AccessControl.AccessControlType.Allow));
        Check(!TemperatureFeedFile.ExactFileAcl(acl,reader),"temperature feed rejects an additional cross-account reader");
        acl=TemperatureFeedFile.SecurityFor(reader);
        acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(reader,System.Security.AccessControl.FileSystemRights.Write,System.Security.AccessControl.AccessControlType.Allow));
        Check(!TemperatureFeedFile.ExactFileAcl(acl,reader),"temperature feed rejects an ordinary reader with write rights");
        var anchor=new System.Security.AccessControl.DirectorySecurity();anchor.SetOwner(admins);
        anchor.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(reader,System.Security.AccessControl.FileSystemRights.CreateDirectories,System.Security.AccessControl.AccessControlType.Allow));
        Check(TemperatureFeedFile.ProtectedAnchorAcl(anchor),"ProgramData-like ancestor permits unrelated directory creation, not child replacement");
        anchor.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(reader,System.Security.AccessControl.FileSystemRights.Delete,System.Security.AccessControl.AccessControlType.Allow));
        Check(!TemperatureFeedFile.ProtectedAnchorAcl(anchor)&&TemperatureFeedFile.ProtectedAnchorAcl(anchor,true),"untrusted self-delete on movable ancestor is rejected; volume root itself cannot be renamed");
        anchor.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(reader,System.Security.AccessControl.FileSystemRights.DeleteSubdirectoriesAndFiles,System.Security.AccessControl.AccessControlType.Allow));
        Check(!TemperatureFeedFile.ProtectedAnchorAcl(anchor,true),"untrusted delete-child permission even on volume root rejects publication");
        var nullDacl=new System.Security.AccessControl.RawSecurityDescriptor(System.Security.AccessControl.ControlFlags.DiscretionaryAclPresent,admins,null,null,null);
        var nullBytes=new byte[nullDacl.BinaryLength];nullDacl.GetBinaryForm(nullBytes,0);
        var openAnchor=new System.Security.AccessControl.DirectorySecurity();openAnchor.SetSecurityDescriptorBinaryForm(nullBytes);
        Check(!TemperatureFeedFile.ProtectedAnchorAcl(openAnchor),"null/absent DACL is not a protected temperature feed ancestor");
        await VerifyOverlayLayoutUiAsync(output+".layout.txt");
        await VerifyGamingUiAsync(output+".gaming.txt");
        await VerifyNavigationLayoutUiAsync(output+".navigation.txt");
        try
        {
            var sensorReview=new SensorSetupWindow(this);
            try{sensorReview.Show();await Task.Delay(60);sensorReview.UpdateLayout();sensorReview.VerifyIdleForChecks();Check(sensorReview.ResultCode==2,"shared installer/Settings sensor review starts without downloads, installation or monitoring");
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)sensorReview.ActualWidth,(int)sensorReview.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(sensorReview);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var preview=File.Create(Path.ChangeExtension(output,".sensors.png"));encoder.Save(preview);}
            finally{sensorReview.Close();}
            HelpTopic_Click(new System.Windows.Controls.Button{Tag="Sensor setup troubleshooting"},new RoutedEventArgs());
            Check(HelpResults.SelectedItem is HelpArticle{Title:"Sensor setup troubleshooting"} && HelpBody.Text.Contains("UAC cancelled"),"Help quick link opens the sensor recovery instructions without invoking setup");HelpSearch.Text="";
            Check(monitoringOverlay is null && !overlayHotkeyRegistered && !preferences.Overlay.Enabled, "default/test startup creates no overlay or global shortcut");
            preferences = initial with { Overlay = new() { Enabled = true, TextSize = 18, ClickThrough = true, Locked = true, IntervalSeconds = 5 } };
            PutPreferenceControls(); var retained = preferences.Overlay.Normalize();
            SavePreferences_Click(this, new RoutedEventArgs());
            Check(preferences.Overlay == retained && monitoringOverlay is null, "saving unrelated preferences preserves overlay choices; test mode never launches it");
            preferences = initial; PutPreferenceControls(); ApplyPreferences();
            using (var overlay = new MonitoringOverlay(this, true))
            {
                overlay.Configure(new()); overlay.Show(); await Task.Delay(150);
                overlay.Configure(new() { PinToDesktop = true }); await Task.Delay(100);
                Check(!overlay.Topmost && (overlay.StyleForChecks & 8) == 0, "desktop pin removes the native topmost style");
                var covering = new Window { Left=overlay.Left,Top=overlay.Top,Width=overlay.ActualWidth,Height=overlay.ActualHeight,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,Background=System.Windows.Media.Brushes.Black };
                try { covering.Show();await Task.Delay(80);overlay.Configure(new() { PinToDesktop=true,OpacityPercent=80 });await Task.Delay(80);Check(!overlay.CatchesClicksForChecks(),"an ordinary overlapping window covers a desktop-pinned overlay even after reconfiguration"); }
                finally { covering.Close(); }
                overlay.Render(new(25, 40, 4, 10, 1000, 500, 1000, 10000));
                Check(overlay.FindName("SampleStatus") is System.Windows.Controls.TextBlock { Visibility: Visibility.Collapsed }, "routine overlay footer is hidden");
                OverlayDesktopChoice.IsChecked=true;
                Check(!OverlayTopmostChoice.IsEnabled && !OverlayChoices().Topmost && OverlayChoices().PinToDesktop, "desktop pin is mutually exclusive with always on top in Settings");
                OverlayDesktopChoice.IsChecked=false;PutOverlayControls();overlay.Configure(new());
                Check(overlay.IsVisible && overlay.Error is null && !overlay.Sampling, "synthetic overlay is visible with sampling disabled");
                Check((overlay.StyleForChecks & 0x08000080L) == 0x08000080L && !overlay.ShowActivated && !overlay.ShowInTaskbar, "native tool window does not activate or add a taskbar entry");
                {
                    OverlayPreferences? requested = null; overlay.ChangeRequested += next => requested = next;
                    var menu = overlay.BuildMenu();
                    var pin = menu.Items.OfType<System.Windows.Controls.MenuItem>().Single(m => m.Header as string == "Pin to desktop");
                    pin.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                    Check(requested is { PinToDesktop: true, Topmost: false }, "right-click desktop pin disables topmost through the shared preferences");requested=null;
                    System.Windows.Controls.MenuItem? Find(System.Windows.Controls.ItemsControl parent, string header) => parent.Items.OfType<System.Windows.Controls.MenuItem>().FirstOrDefault(m => m.Header as string == header);
                    void Click(System.Windows.Controls.MenuItem item) => item.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                    var groups = new[] { "Metrics", "Display style", "Update interval", "Text size", "Width", "Opacity", "Font", "Network scale", "Position", "Display" };
                    Check(groups.All(g => Find(menu, g) is { HasItems: true }) && new[] { "Lock position", "Always on top", "Transparent background", "Separate widgets", "Click-through", "Overlay settings…", "Hide overlay" }.All(h => Find(menu, h) is not null), "overlay right-click menu offers every overlay setting group and toggle");
                    var all = menu.Items.OfType<System.Windows.Controls.MenuItem>().SelectMany(m => m.Items.OfType<System.Windows.Controls.MenuItem>().Prepend(m)).ToArray();
                    Check(all.All(m => m.HasItems ? !m.IsCheckable && m.Role == System.Windows.Controls.MenuItemRole.SubmenuHeader && m.Padding.Left == 34 : m.IsCheckable), "overlay menu labels align: rows reserve the check column and group headers stay real submenus");
                    menu.PlacementTarget = overlay; menu.IsOpen = true; await Task.Delay(120);
                    var textSize = Find(menu, "Text size")!; textSize.IsSubmenuOpen = true; await Task.Delay(120);
                    void Shot(FrameworkElement element, string suffix)
                    {
                        element.UpdateLayout();
                        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(element.ActualWidth)), Math.Max(1, (int)Math.Ceiling(element.ActualHeight)), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                        bitmap.Render(element); var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                        using var stream = File.Create(Path.ChangeExtension(output, suffix)); encoder.Save(stream);
                    }
                    Check(menu.ActualHeight > 0 && textSize.Template.FindName("PART_Popup", textSize) is System.Windows.Controls.Primitives.Popup { IsOpen: true, Child: FrameworkElement sub } && sub.ActualHeight > 0, "the themed menu and its submenus open from the overlay");
                    Shot(menu, ".menu.png");
                    if (textSize.Template.FindName("PART_Popup", textSize) is System.Windows.Controls.Primitives.Popup { Child: FrameworkElement subShot }) Shot(subShot, ".submenu.png");
                    textSize.IsSubmenuOpen = false; menu.IsOpen = false;
                    Check(groups.Skip(2).Take(6).All(g => Find(menu, g)!.Items.OfType<System.Windows.Controls.MenuItem>().Count(m => m.IsChecked) == 1), "single-choice submenus mark exactly the current value");
                    Click(Find(Find(menu, "Text size")!, "Large")!);
                    Check(requested is { TextSize: 16 } r && r with { TextSize = 14 } == new OverlayPreferences().Normalize(), "a menu choice changes only that setting");
                    requested = null; Click(Find(Find(menu, "Display style")!, "Graph")!);
                    Check(requested is { } g2 && g2.CpuView!.Graph && g2.MemoryView!.Graph && g2.UptimeView!.Graph && g2.CpuView.Numbers, "a display style applies to every visible metric and keeps the others");
                    requested = null; Click(Find(Find(menu, "Display style")!, "Numbers")!);
                    Check(requested is { } n2 && !n2.CpuView!.Numbers && n2.CpuView.Graph && n2.DiskView!.Numbers, "turning off the only display style never leaves a metric empty");
                    overlay.Configure(new() { Widgets = true });
                    var widgetMenu = overlay.BuildMenu();
                    Check(Find(widgetMenu, "Position") is null && Find(widgetMenu, "Display") is null && Find(widgetMenu, "Separate widgets")!.IsChecked, "widget mode omits single-overlay placement choices");
                    overlay.Configure(new());
                    var before = preferences;
                    ApplyOverlayFromMenu(new OverlayPreferences { TextSize = 18, OpacityPercent = 70 });
                    Check(preferences.Overlay.TextSize == 18 && OverlayTextChoice.SelectedItem is 18 && OverlayOpacityChoice.SelectedItem is 70 && preferences.Overlay.Enabled == before.Overlay.Enabled && preferences.ThemeMode == before.ThemeMode, "menu changes reach Settings controls and keep automatic display and unrelated preferences");
                    preferences = before; PutOverlayControls();
                }
                for (int i = 0; i < 200; i++) overlay.Render(new(i % 100, 40, 4, 10, 1000, 500, 1000, 10000));
                Check(overlay.HistoryCount == 60, "graph history remains bounded after extended sampling fixtures");
                overlay.Hide(); Check(overlay.HistoryCount == 0 && !overlay.Sampling, "hiding clears in-memory history and stops sampling");
                for (int mask = 0; mask < 32; mask++)
                {
                    var views = new MetricViewPreferences { Numbers = (mask & 1) != 0, Circle = (mask & 2) != 0, CircleWithValue = (mask & 4) != 0, Bar = (mask & 8) != 0, Graph = (mask & 16) != 0 };
                    overlay.Configure(new() { CpuView = views, MemoryView = views, NetworkView = views, DiskView = views, UptimeView = views });
                    overlay.Show(); overlay.Render(new(50, 40, 4, 10, 1000, 500, 1000, 10000, 25)); overlay.UpdateLayout();
                    foreach (var display in overlay.DisplaysForChecks)
                        Check(display.VisibleViews.SequenceEqual(new[] { views.Numbers, views.Circle, views.CircleWithValue, views.Bar, views.Graph }), "every metric supports any independent combination of the five displays");
                    await Task.Delay(1); // Render actual gauge geometry without enabling live sampling.
                }
                var valueOnly = new MetricViewPreferences { Numbers = false, CircleWithValue = true };
                overlay.Configure(new() { CpuView = valueOnly });
                Check(!overlay.DisplaysForChecks[0].VisibleViews[0] && overlay.DisplaysForChecks[0].VisibleViews[2], "inside-circle values remain visible with standalone numbers off");
                overlay.Render(new(null, null, null, null, null, null, null, 0));
                Check(overlay.DisplaysForChecks.Take(5).All(d => d.UnknownGauge), "unavailable readings retain unknown gauge state rather than a fake zero");
                overlay.Configure(new() { Cpu = false, CpuView = new() { Numbers = true, Circle = true, CircleWithValue = true, Bar = true, Graph = true } });
                Check(overlay.DisplaysForChecks[0].Visibility == Visibility.Collapsed, "disabling a metric hides its views without changing their saved configuration");
                foreach (string theme in new[] { "Light", "Dark" })
                {
                    ThemeManager.Apply(initial with { ThemeMode = theme });
                    overlay.Configure(new() { ClickThrough = true, Locked = true, OpacityPercent = 50, Font = "Atkinson Hyperlegible" });
                    overlay.Show(); await Task.Delay(80);
                    Check((overlay.StyleForChecks & 0x20) != 0 && overlay.Opacity == (SystemParameters.HighContrast ? 1 : .5), "click-through and High Contrast aware opacity are applied");
                    Check(overlay.FontFamily.Source.Contains("Atkinson Hyperlegible", StringComparison.Ordinal), "overlay font uses the selected bundled family");
                    overlay.Configure(new() { ClickThrough = false });
                    Check((overlay.StyleForChecks & 0x20) == 0, "click-through can be reversed without injecting input");
                }
                foreach (var screen in SidebarDock.Screens())
                {
                    overlay.Configure(new() { Monitor = screen.Device, Position = "Bottom right", Width = 340, TextSize = 18 });
                    await Task.Delay(150); var rect = overlay.BoundsForChecks;
                    Check(rect.Left >= screen.Work.Left - 2 && rect.Top >= screen.Work.Top - 2 && rect.Right <= screen.Work.Right + 2 && rect.Bottom <= screen.Work.Bottom + 2, "overlay stays within selected monitor work area");
                }
                overlay.Configure(new() { Monitor = @"\\.\DISPLAY999999" }); await Task.Delay(100);
                Check(overlay.IsVisible && overlay.Error is null && !overlay.Sampling, "disconnected monitor falls back without starting test sampling");
                overlay.Configure(new(){TransparentBackground=true,Locked=true});
                Check(overlay.TransparentForChecks==!SystemParameters.HighContrast && overlay.HeaderVisibleForChecks==SystemParameters.HighContrast,"fully transparent background hides chrome while High Contrast retains readable surfaces");
                overlay.Configure(new(){TransparentBackground=true,Locked=false});
                Check(overlay.HeaderVisibleForChecks,"unlocked transparent overlay retains drag and lock controls");
                {
                    var source = new TemperatureSource("Windows firmware", "Firmware", TemperaturePolicy.Key("Windows firmware", "restart-check"), "Restart check zone");
                    var temps = new TemperaturePreferences { Enabled = true, SelectionJson = System.Text.Json.JsonSerializer.Serialize(new[] { source }) };
                    overlay.Configure(new() { Temperatures = temps }); int restarts = overlay.SensorRestartsForChecks;
                    overlay.Configure(new() { Temperatures = temps, OpacityPercent = 60, TextSize = 18, TransparentBackground = true, Width = 340, Font = "Sora", Position = "Bottom left", CpuView = new() { Graph = true } });
                    overlay.Configure(new() { Temperatures = temps with { Views = new() { Numbers = true, Bar = true } }, Locked = true, Topmost = false });
                    overlay.Configure(new() { Temperatures = temps with { ShareTemperatures = true } });
                    overlay.Configure(new() { Temperatures = temps });
                    Check(overlay.SensorRestartsForChecks == restarts, "appearance, layout, sharing opt-in and display-style changes keep temperature sensors open (no driver re-probe)");
                    overlay.Configure(new() { Temperatures = temps with { Onboard = true } });
                    overlay.Configure(new() { Temperatures = temps with { SelectionJson = "[]" } });
                    overlay.Configure(new() { Temperatures = temps with { Enabled = false } });
                    Check(overlay.SensorRestartsForChecks == restarts + 3, "changing temperature sources, in-app reads or enablement restarts the sensors");
                    overlay.Configure(new());
                }
                foreach (bool locked in new[] { false, true })
                {
                    overlay.Configure(new(){TransparentBackground=true,Locked=locked,OpacityPercent=50}); await Task.Delay(200);
                    Check(overlay.CatchesClicksForChecks(),"transparent background still receives clicks between metrics (right-click menu and drag stay available)");
                }
                overlay.HideSession();
                var sensor=new TemperatureSource("Windows firmware","Firmware",TemperaturePolicy.Key("Windows firmware","test-zone"),"Test thermal zone");
                var sensors=new TemperaturePreferences{Enabled=true,SelectionJson=System.Text.Json.JsonSerializer.Serialize(new[]{sensor}),Views=new(){CircleWithValue=true}};
                overlay.Configure(new(){Widgets=true,Network=false,DiskSpace=false,Uptime=false,Temperatures=sensors});overlay.ShowSession();await Task.Delay(60);
                Check(overlay.SessionVisible && !overlay.IsVisible && overlay.WidgetCountForChecks==3 && !overlay.Sampling && !overlay.ChildSamplingForChecks,"CPU RAM and synthetic temperature widgets are passive children of one hidden test host");
                Check(overlay.WidgetsForChecks.All(w=>w.DisplaysForChecks.Count(d=>d.Visibility==Visibility.Visible)==1),"each detached widget contains only its own metric");
                overlay.Render(new(50,40,4,10,1000,500,1000,10000));
                Check(overlay.HistoryCount==0 && overlay.WidgetsForChecks.Any(w=>w.HistoryCount==1),"hidden shared host does not duplicate widget graph rendering");
                Check(WidgetLayout.Parse(overlay.CaptureWidgetLayouts()).Length==3,"all widget positions and individual locks can be captured");
                overlay.UnlockWidgets();Check(WidgetLayout.Parse(overlay.CaptureWidgetLayouts()).All(p=>!p.Locked),"recovery control unlocks all widgets");
                foreach(var child in overlay.WidgetsForChecks)child.HideSession();
                Check(!overlay.SessionVisible && !overlay.Sampling,"hiding every widget ends the shared session");
                overlay.Configure(new(){Widgets=true,Network=false,DiskSpace=false,Uptime=false,Cpu=false});overlay.ShowSession();
                Check(overlay.WidgetCountForChecks==1,"changing selected metrics removes obsolete widget windows");overlay.HideSession();
                ThemeManager.Apply(initial with { ThemeMode = "Dark" });
                var previewViews = new MetricViewPreferences { Numbers = true, CircleWithValue = true, Bar = true, Graph = true };
                overlay.Configure(new() { Width = 340, CpuView = previewViews, MemoryView = previewViews, Network = false, DiskSpace = false, Uptime = false });
                overlay.ShowSession();
                for (int i = 0; i < 60; i++)
                {
                    double percent = 38 + i % 12; ulong total = 32UL * 1073741824;
                    overlay.Render(new(20 + i % 35, percent, (ulong)(total * percent / 100), total, null, null, null, 0));
                }
                await Task.Delay(150); overlay.SaveSyntheticPreview(Path.ChangeExtension(output, ".png"));
            }
            using (var liveLifecycle = new MonitoringOverlay(this, false))
            {
                // No dispatcher yield while visible: exercise timer start/stop before a tick can run.
                liveLifecycle.Configure(new()); liveLifecycle.Show(); Check(liveLifecycle.Sampling, "visible non-test overlay starts its bounded timer");
                liveLifecycle.Hide(); Check(!liveLifecycle.Sampling, "hidden non-test overlay stops its timer");
                var none = new MetricViewPreferences { Numbers = false };
                liveLifecycle.Configure(new() { CpuView = none, MemoryView = none, NetworkView = none, DiskView = none, UptimeView = none });
                liveLifecycle.Show(); Check(!liveLifecycle.Sampling, "all view types off pauses sampling while metric switches remain independent"); liveLifecycle.Hide();
                liveLifecycle.Configure(new(){Widgets=true,Network=false,DiskSpace=false,Uptime=false});liveLifecycle.ShowSession();
                Check(liveLifecycle.Sampling && !liveLifecycle.ChildSamplingForChecks && liveLifecycle.WidgetCountForChecks==2,"detached live widgets use exactly one host timer");
                liveLifecycle.HideSession();Check(!liveLifecycle.Sampling && !liveLifecycle.ChildSamplingForChecks,"hide-all stops host and child timers before any sample runs");
            }
            OverlayViewMetricChoice.SelectedIndex = 0;
            OverlayViewNumbers.IsChecked = true; OverlayViewCircle.IsChecked = false; OverlayViewCircleValue.IsChecked = true; OverlayViewBar.IsChecked = true;
            OverlayViewMetricChoice.SelectedIndex = 1; OverlayViewNumbers.IsChecked = false; OverlayViewCircle.IsChecked = true;
            OverlayViewMetricChoice.SelectedIndex = 0;
            var combined = OverlayChoices();
            Check(combined.CpuView is { Numbers: true, CircleWithValue: true, Bar: true } && combined.MemoryView is { Numbers: false, Circle: true } && combined.Cpu && combined.Memory, "view editor preserves combinations across metric selection without changing metric switches");
            PutPreferenceControls();
            var firmware=new TemperatureSource("Windows firmware","Firmware",TemperaturePolicy.Key("Windows firmware","fixture"),"Fixture zone");
            var storage=new TemperatureSource("Windows storage","Storage",TemperaturePolicy.Key("Windows storage","fixture"),"Fixture drive");
            sensorCatalog[firmware.Key]=firmware;sensorCatalog[storage.Key]=storage;
            TemperatureProviderChoice.SelectedItem=firmware.Provider;RefreshSensorRows();TemperatureSourcesList.SelectedItems.Add(firmware);
            TemperatureProviderChoice.SelectedItem=storage.Provider;TemperatureSourcesList.SelectedItems.Add(storage);
            TemperatureCategoryChoice.SelectedItem="CPU";Check(TemperatureSourcesList.Items.Count==0 && selectedSensors.Count==2,"category filters retain cross-provider selections without inventing sensor categories");
            Check(TemperatureEmptyState.Visibility==Visibility.Visible && TemperatureEmptyState.Text.Contains("category"),"an empty category has an actionable visible explanation");
            TemperatureCategoryChoice.SelectedIndex=0;TemperatureEnabledChoice.IsChecked=true;
            OverlayViewMetricChoice.SelectedIndex=5;OverlayViewNumbers.IsChecked=false;OverlayViewCircleValue.IsChecked=true;
            var tempDraft=OverlayChoices().Temperatures;
            Check(tempDraft.Enabled && tempDraft.Selected().Length==2 && tempDraft.Views is{Numbers:false,CircleWithValue:true},"temperature selection and independent styles are captured without installing or querying hardware");
            PutPreferenceControls();
            MainTabs.ApplyTemplate();UpdateLayout();
            var tree=MainTabs.Template.FindName("FunctionNavigation",MainTabs) as System.Windows.Controls.TreeView;
            Check(tree is not null && tree.Items.Count==FunctionTree.Roots.Count,"desktop navigation presents categorized functions");
            foreach(var root in FunctionTree.Roots)
            {
                var group=(System.Windows.Controls.TreeViewItem)tree!.ItemContainerGenerator.ContainerFromItem(root);group.IsExpanded=true;UpdateLayout();
                foreach(var node in root.Children)
                {
                    var item=(System.Windows.Controls.TreeViewItem)group.ItemContainerGenerator.ContainerFromItem(node);item.IsSelected=true;
                    Check(MainTabs.SelectedIndex==Array.IndexOf(AppPreferences.Pages,node.Page),"each tree leaf navigates to the retained page without running an action");
                }
            }
            Back_Click(this,new RoutedEventArgs());
            Check(tree!.SelectedItem is FunctionNode selected && selected.Page==AppPreferences.Pages[MainTabs.SelectedIndex],"dedicated Back navigation synchronizes the categorized tree");
            MainTabs.SelectedIndex=0;
            // Full wizard behavior is covered by --setup-wizard-ui-check; here only navigation is exercised.
            var guide = new SetupWizardWindow(this, preferences, firstRun: false);
            try
            {
                guide.Show();
                for (int i = 1; i < SetupGuide.Steps.Count; i++) { guide.GoNext(); Check(guide.StepIndex == i, "setup wizard Next reaches each step"); }
                for (int i = 1; i < SetupGuide.Steps.Count; i++) guide.GoBack();
                Check(guide.StepIndex == 0, "setup wizard Back returns to the first step");
            }
            finally { guide.Close(); }
            Check(preferences == initial && monitoringOverlay is null && !overlayHotkeyRegistered, "guide and synthetic overlay do not persist preferences or register shortcuts");
        }
        finally { preferences = initial; PutPreferenceControls(); ApplyPreferences(); }
        File.WriteAllText(output, $"{checks} overlay/guide UI and native window checks passed. Synthetic metrics only. No preferences saved, global shortcuts registered, maintenance, network requests or live monitoring performed.\n");
    }
}
