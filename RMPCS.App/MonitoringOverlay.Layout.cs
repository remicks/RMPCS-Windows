using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using RMPCS.Core;

namespace RMPCS.App;
internal partial class MonitoringOverlay
{
    private bool resizing;
    private OverlayPreferences? resizeBefore;
    internal bool ResizeVisibleForChecks=>ResizeCornerGrip.Visibility==Visibility.Visible;
    internal event Action<OverlayPreferences>? GeometryChangeRequested;
    private void ApplyGeometry()
    {
        Width=Math.Min(options.Width,MaxWidth);
        SizeToContent=options.Height==0?SizeToContent.Height:SizeToContent.Manual;
        Height=options.Height==0?double.NaN:Math.Min(options.Height,MaxHeight);
        ResizeWidthGrip.Visibility=ResizeHeightGrip.Visibility=ResizeCornerGrip.Visibility=options.Locked||options.ClickThrough?Visibility.Collapsed:Visibility.Visible;
        ReflowMetrics();
    }
    private void ReflowMetrics()
    {
        if(MetricsPanel is null)return;
        double available=MetricsScroll.ViewportWidth;
        if(!double.IsFinite(available)||available<1)available=Math.Max(1,(ActualWidth>0?ActualWidth:options.Width)-32);
        bool horizontal=options.Layout=="Horizontal";
        // Vertical mode is one column; horizontal mode wraps complete metric cells into rows.
        MetricsPanel.Orientation=Orientation.Horizontal;
        int count=Math.Max(1,Displays.Count(d=>d.Visibility==Visibility.Visible));
        int columns=horizontal?Math.Clamp((int)(available/200),1,count):1;
        // Leave rounding slack so a full row still fits at fractional monitor DPI.
        double width=Math.Max(1,Math.Floor(available/columns)-14);
        foreach(var display in Displays)
        {display.Width=width;display.Margin=new Thickness(6,0,6,12);display.Align(options.Alignment);}
        HeaderCaption.TextAlignment=options.Alignment switch{"Center"=>TextAlignment.Center,"Right"=>TextAlignment.Right,_=>TextAlignment.Left};
        NoViews.Width=Math.Max(1,available-12);
    }
    private static bool InteractiveChild(object source)
    {
        for(var item=source as DependencyObject;item is not null;item=item is Visual||item is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(item):LogicalTreeHelper.GetParent(item))
            if(item is ButtonBase or Thumb)return true;
        return false;
    }
    private void Resize_Started(object sender,DragStartedEventArgs e)
    {
        if(options.Locked||options.ClickThrough||disposed||!IsVisible)return;
        resizeBefore=options;resizing=true;
        options=CapturePosition() with{Width=(int)Math.Round(ActualWidth),Height=(int)Math.Round(ActualHeight)};
        ApplyGeometry();e.Handled=true;
    }
    private void Resize_Delta(object sender,DragDeltaEventArgs e)
    {
        if(!resizing||options.Locked||options.ClickThrough)return;
        string direction=(sender as FrameworkElement)?.Tag as string??"Both";
        double right=Math.Max(1,MaxWidth),bottom=Math.Max(1,MaxHeight);
        // Keep the existing top-left corner and cap the drag at that monitor's remaining work area.
        var screen=SidebarDock.Screens().FirstOrDefault(s=>s.Device==options.Monitor);
        if(screen.Work.Width>0)
        {
            var rect=Rectangle(this);var dpi=VisualTreeHelper.GetDpi(this);
            right=Math.Max(1,Math.Min(right,(screen.Work.Right-rect.Left)/dpi.DpiScaleX));
            bottom=Math.Max(1,Math.Min(bottom,(screen.Work.Bottom-rect.Top)/dpi.DpiScaleY));
        }
        double width=direction=="Height"?Width:Width+e.HorizontalChange;
        double height=direction=="Width"?Height:Height+e.VerticalChange;
        options=(options with{Width=(int)Math.Round(Math.Clamp(width,Math.Min(180,right),right)),Height=(int)Math.Round(Math.Clamp(height,Math.Min(120,bottom),bottom))}).Normalize();
        ApplyGeometry();Width=Math.Min(Width,right);Height=Math.Min(Height,bottom);e.Handled=true;
    }
    private void Resize_Completed(object sender,DragCompletedEventArgs e)
    {
        if(!resizing)return;
        resizing=false;
        if(e.Canceled&&resizeBefore is not null){options=resizeBefore;resizeBefore=null;ApplyGeometry();QueuePosition();return;}
        options=CapturePosition();
        // A drag changes only geometry; save once on release, never for each mouse movement.
        var next=widgetKey is null?options:Host.LiveOptions();
        Host.options=next.Normalize();resizeBefore=null;
        Host.GeometryChangeRequested?.Invoke(Host.options);QueuePosition();e.Handled=true;
    }
    internal void SyntheticResize(double dx,double dy,bool cancel=false)
    {
        if(!testMode)throw new InvalidOperationException("Synthetic resize requires test mode.");
        Resize_Started(ResizeCornerGrip,new DragStartedEventArgs(0,0));
        Resize_Delta(ResizeCornerGrip,new DragDeltaEventArgs(dx,dy));
        UpdateLayout();
        Resize_Completed(ResizeCornerGrip,new DragCompletedEventArgs(dx,dy,cancel));
    }
}
