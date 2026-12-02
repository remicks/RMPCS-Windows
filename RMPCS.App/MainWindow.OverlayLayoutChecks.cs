using System.IO;
using System.Windows;
using System.Windows.Controls;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    internal async Task VerifyOverlayLayoutUiAsync(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Synthetic checks only.");
        int checks=0;void Check(bool ok,string text){if(!ok)throw new InvalidDataException(text);checks++;}
        var initial=preferences;int tab=MainTabs.SelectedIndex;
        double beforeWidth=Width,beforeHeight=Height;
        try
        {
            MainTabs.SelectedIndex=Array.IndexOf(AppPreferences.Pages,"Overlay");ActivityLogSection.IsExpanded=false;
            var view=new MetricViewPreferences{CircleWithValue=true,Numbers=true,Graph=true};
            var options=new OverlayPreferences{Width=900,Height=420,Layout="Horizontal",Topmost=false,Position="Top left",CpuView=view,MemoryView=view,NetworkView=view,DiskView=view,UptimeView=view};
            using var overlay=new MonitoringOverlay(this,true);overlay.Configure(options);overlay.ShowSession();await Task.Delay(150);
            overlay.Render(new(45,67,(ulong)(21.3*1073741824),(ulong)(31.7*1073741824),8000,3000,1499UL*1073741824,10000,79));overlay.UpdateLayout();
            var visible=overlay.DisplaysForChecks.Take(6).ToArray();
            Point Position(FrameworkElement element)=>element.TranslatePoint(new Point(),overlay);
            Check(Position(visible[1]).X>Position(visible[0]).X+100&&Math.Abs(Position(visible[1]).Y-Position(visible[0]).Y)<2,"horizontal metrics share a row");
            Check(Math.Abs(Position(visible[3]).Y-Position(visible[0]).Y)<2,"four metric cells fit a wide row without a rounding-induced wrap");
            Check(Position(visible[5]).Y>Position(visible[0]).Y,"horizontal layout wraps complete cells to additional rows");
            overlay.SaveSyntheticPreview(Path.ChangeExtension(output,".horizontal.png"));
            foreach(string alignment in new[]{"Left","Center","Right"})
            {
                overlay.Configure(options with{Alignment=alignment});overlay.Render(new(45,67,(ulong)(21.3*1073741824),(ulong)(31.7*1073741824),8000,3000,1499UL*1073741824,10000,79));await Task.Delay(60);overlay.UpdateLayout();
                Check(visible.All(d=>d.TextAlignmentForChecks.ToString()==alignment&&d.GaugeAlignmentForChecks.ToString()==alignment),"text and gauge alignment applies to every metric: "+alignment);
                if(alignment=="Right")Check(visible[0].GaugePositionForChecks.X>visible[0].ActualWidth/2,"right alignment moves the gauge geometry to the right");
            }
            overlay.Configure(options with{Layout="Vertical",Width=320,Height=520,Alignment="Center"});await Task.Delay(80);
            Check(Math.Abs(Position(visible[0]).X-Position(visible[1]).X)<2&&Position(visible[1]).Y>Position(visible[0]).Y,"vertical mode remains a single column");
            overlay.Render(new(45,67,(ulong)(21.3*1073741824),(ulong)(31.7*1073741824),8000,3000,1499UL*1073741824,10000,79));overlay.SaveSyntheticPreview(Path.ChangeExtension(output,".vertical.png"));
            var menu=overlay.BuildMenu();
            MenuItem Find(ItemsControl parent,string header)=>parent.Items.OfType<MenuItem>().Single(i=>i.Header as string==header);
            OverlayPreferences? requested=null;overlay.ChangeRequested+=p=>requested=p;
            Find(Find(menu,"Metric layout"),"Horizontal").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(requested?.Layout=="Horizontal","right-click layout choices reach the shared save path");
            Find(Find(menu,"Alignment"),"Right").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Check(requested?.Alignment=="Right","right-click alignment choices reach the shared save path");
            var screen=SidebarDock.Screens().First(s=>s.Work.Width>=600&&s.Work.Height>=500);
            overlay.Configure(options with{Width=320,Height=300,Monitor=screen.Device,Layout="Vertical"});await Task.Delay(80);
            overlay.Render(new(45,67,(ulong)(21.3*1073741824),(ulong)(31.7*1073741824),8000,3000,1499UL*1073741824,10000,79));int history=overlay.HistoryCount,starts=overlay.SensorRestartsForChecks,saves=0;
            overlay.GeometryChangeRequested+=p=>{requested=p;saves++;};
            overlay.SyntheticResize(100,80);await Task.Delay(80);
            Check(saves==1&&requested is{Width:420,Height:380,Position:"Custom"},"one resize commit saves custom geometry once");
            Check(overlay.HistoryCount==history&&overlay.SensorRestartsForChecks==starts,"resizing preserves graph history and does not re-probe sensors");
            overlay.SyntheticResize(20,20,true);await Task.Delay(50);Check(saves==1&&Math.Abs(overlay.Width-420)<2,"cancelled resizing restores geometry without saving");
            overlay.Configure(options with{Locked=true});Check(!overlay.ResizeVisibleForChecks,"locked overlays hide resize handles");overlay.SyntheticResize(100,100);Check(saves==1,"locked resize requests are ignored");
            overlay.Configure(options with{ClickThrough=true});Check(!overlay.ResizeVisibleForChecks,"click-through overlays hide resize handles");overlay.SyntheticResize(100,100);Check(saves==1,"click-through resize requests are ignored");
            overlay.Configure(options with{PinToDesktop=true,Monitor=screen.Device,Width=320,Height=300});await Task.Delay(60);overlay.SyntheticResize(10000,10000);await Task.Delay(80);
            var bounds=overlay.BoundsForChecks;Check(bounds.Left>=screen.Work.Left-2&&bounds.Top>=screen.Work.Top-2&&bounds.Right<=screen.Work.Right+2&&bounds.Bottom<=screen.Work.Bottom+2&&!overlay.Topmost,"large pinned resizes remain within the monitor work area");
            Check((overlay.StyleForChecks&0x08000080)==0x08000080&&!overlay.ShowInTaskbar,"resizing preserves non-activating tool-window behavior");
            overlay.Configure(options with{Widgets=true,Cpu=true,Memory=true,Network=false,DiskSpace=false,Uptime=false,Width=280,Height=220,PinToDesktop=false});overlay.ShowSession();await Task.Delay(70);
            var widgets=overlay.WidgetsForChecks;widgets[1].HideSession();widgets[0].SyntheticResize(50,20);await Task.Delay(60);
            var placements=WidgetLayout.Parse(overlay.CaptureWidgetLayouts());
            Check(placements.Single(p=>p.Key=="CPU") is{Width:330,Height:240}&&!widgets[1].IsVisible,"widget resizing saves independent dimensions without reopening hidden widgets");
            overlay.HideSession();
            preferences=initial;PutOverlayControls();Height=620;Width=960;UpdateLayout();
            Check(OverlaySaveFooter.Parent==OverlayPageLayout&&OverlayPageScroll.Parent==OverlayPageLayout&&Grid.GetRow(OverlaySaveFooter)==1,"overlay save bar is outside the scrolling region");
            double y=SaveOverlayButton.TranslatePoint(new Point(),this).Y;OverlayPageScroll.ScrollToEnd();UpdateLayout();
            Check(SaveOverlayButton.IsVisible&&Math.Abs(SaveOverlayButton.TranslatePoint(new Point(),this).Y-y)<1&&y+SaveOverlayButton.ActualHeight<ActualHeight,"overlay save action remains visible while scrolling at minimum desktop size");
            OverlayLayoutChoice.SelectedItem="Horizontal";OverlayAlignmentChoice.SelectedItem="Right";OverlayWidthChoice.Text="731";OverlayHeightChoice.Text="383";
            SaveOverlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(preferences.Overlay is{Width:731,Height:383,Layout:"Horizontal",Alignment:"Right"}&&monitoringOverlay is null,"fixed overlay save applies the controls without starting monitoring in test mode");
            var saved=preferences;OverlayWidthChoice.Text="invalid";SaveOverlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(preferences==saved&&OverlayStatus.Text.Contains("180"),"invalid dimensions preserve saved preferences and show an actionable message");
            OverlayLayoutChoice.SelectedItem="Vertical";OverlayAlignmentChoice.SelectedItem="Left";
            ApplyOverlayGeometry(new OverlayPreferences{Width=742,Height=396,Layout="Vertical",Alignment="Left",Cpu=false,Enabled=!saved.Overlay.Enabled});
            Check(preferences.Overlay.Width==742&&preferences.Overlay.Height==396&&preferences.Overlay.Layout==saved.Overlay.Layout&&preferences.Overlay.Enabled==saved.Overlay.Enabled&&preferences.Overlay.Cpu==saved.Overlay.Cpu&&OverlayLayoutChoice.SelectedItem as string=="Vertical"&&monitoringOverlay is null,"geometry saves preserve monitoring choices and unrelated unsaved form edits");
            PutOverlayControls();SetBusy(true);Check(!SaveOverlayButton.IsEnabled,"busy state disables the fixed overlay save action");SetBusy(false);
            VerifyOverlayLabelUi(Check);
        }
        finally{SetBusy(false);Height=beforeHeight;Width=beforeWidth;preferences=initial;PutOverlayControls();MainTabs.SelectedIndex=tab;}
        File.WriteAllText(output,$"{checks} overlay resize/layout/alignment and fixed-save UI checks passed. Synthetic metrics only; no monitoring, sensor reads, capture, preferences writes or system changes.\n");
    }
    private void VerifyOverlayLabelUi(Action<bool,string> check)
    {
        var source=new TemperatureSource("In-app hardware","CPU",TemperaturePolicy.Key("In-app hardware","label-check"),"CPU Package (Tctl/Tdie)");
        string key="Temp:"+source.Key;
        var sensors=new TemperaturePreferences{Enabled=true,SelectionJson=System.Text.Json.JsonSerializer.Serialize(new[]{source})};
        preferences=preferences with{Overlay=preferences.Overlay with{Temperatures=sensors}};PutOverlayControls();
        OverlayLabelMetricChoice.SelectedValue="CPU";OverlayLabelText.Text="AMD 9800X3D";
        OverlayLabelMetricChoice.SelectedValue=key;OverlayLabelText.Text="CPU temperature";
        OverlayLabelMetricChoice.SelectedValue="GameFPS";OverlayLabelText.Text="Game FPS";
        RefreshOverlayLabels();
        OverlayLabelMetricChoice.SelectedValue="CPU";
        check(OverlayLabelText.Text=="AMD 9800X3D","changing metrics and refreshing discovery preserves label drafts");
        SaveOverlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var named=preferences.Overlay;
        check(named.Label("CPU","CPU")=="AMD 9800X3D"&&named.Label(key,"raw")=="CPU temperature"&&named.Label("GameFPS","fps")=="Game FPS","fixed apply bar saves multiple system, sensor and gaming renames together");
        check(named.Temperatures.Selected().Single()==source,"renaming a sensor preserves the provider source and identifier");
        PutOverlayControls();OverlayLabelMetricChoice.SelectedValue=key;
        check(OverlayLabelText.Text=="CPU temperature","saved sensor labels reload into the editor");
        using var overlay=new MonitoringOverlay(this,true);overlay.Configure(named);int starts=overlay.SensorRestartsForChecks;
        check(overlay.DisplaysForChecks.Any(d=>d.LabelForChecks=="AMD 9800X3D")&&overlay.DisplaysForChecks.Any(d=>d.LabelForChecks=="CPU temperature"),"custom system and sensor labels reach the displayed metrics");
        overlay.Configure(named with{LabelsJson=OverlayLabels.Save(new Dictionary<string,string>{{"CPU","Another name"},{key,"Simple temperature"}})});
        check(overlay.SensorRestartsForChecks==starts&&overlay.DisplaysForChecks.Any(d=>d.LabelForChecks=="Simple temperature"),"editing labels does not reopen sensor providers");
        overlay.Configure(named with{Widgets=true});overlay.ShowSession();
        check(overlay.WidgetsForChecks.Any(w=>w.DisplaysForChecks.Any(d=>d.IsVisible&&d.LabelForChecks=="CPU temperature")),"temperature widgets display the same custom sensor name");
        overlay.HideSession();
        OverlayLabelReset_Click(this,new RoutedEventArgs());SaveOverlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(preferences.Overlay.Label(key,"original")=="original"&&preferences.Overlay.Label("CPU","CPU")=="AMD 9800X3D","reset restores one original name while preserving other custom names");
        OverlayLabelMetricChoice.SelectedValue="CPU";OverlayLabelText.Text="Unsaved CPU name";
        ApplyOverlayGeometry(preferences.Overlay with{Width=700});
        check(OverlayLabelText.Text=="Unsaved CPU name"&&preferences.Overlay.Label("CPU","CPU")=="AMD 9800X3D","drag size saves preserve unsaved label drafts and saved labels independently");
        sensorCatalog.Remove(source.Key);
    }
}
