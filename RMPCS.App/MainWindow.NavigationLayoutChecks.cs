using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RMPCS.Core;

namespace RMPCS.App;
public partial class MainWindow
{
    internal async Task VerifyNavigationLayoutUiAsync(string output)
    {
        if(!TestMode)throw new InvalidOperationException("Isolated UI checks only.");
        int checks=0;void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);checks++;}
        var initial=preferences;double originalWidth=navigationWidth;bool? paused=carePausedState;int tab=MainTabs.SelectedIndex;
        IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
        {for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T item)yield return item;foreach(var nested in Descendants<T>(child))yield return nested;}}
        try
        {
            preferences=initial with{SidebarEnabled=false};PutPreferenceControls();ApplyPreferences();MainTabs.SelectedIndex=0;UpdateLayout();
            Check(!Descendants<Button>(DesktopHeader).Any(b=>b.Content as string is "Updates" or "Hide to tray"),"desktop header removes Updates and Hide to tray shortcuts");
            var layout=(Grid)MainTabs.Template.FindName("NavigationLayout",MainTabs);
            var divider=(GridSplitter)MainTabs.Template.FindName("NavigationDivider",MainTabs);
            var pause=(Button)MainTabs.Template.FindName("NavCarePause",MainTabs);
            var quit=(Button)MainTabs.Template.FindName("NavQuit",MainTabs);
            Check(divider.Focusable && divider.ResizeDirection==GridResizeDirection.Columns && divider.ResizeBehavior==GridResizeBehavior.PreviousAndNext,"navigation divider supports resizing the adjacent columns and keyboard focus");
            Check(quit.TranslatePoint(new Point(),RootLayout).Y>pause.TranslatePoint(new Point(),RootLayout).Y && FooterVersion.Text=="v"+AppVersion && FooterVersion.HorizontalAlignment==HorizontalAlignment.Right,"Quit is beneath Pause and the version sits at the bottom right");
            foreach(double width in new[]{160d,250d,360d})
            {
                layout.ColumnDefinitions[0].Width=new GridLength(width);UpdateLayout();CaptureNavigationWidth(false);
                Check(Math.Abs(navigationWidth-width)<1 && ResultsPanel.Margin.Left==0 && ResultsPanel.TranslatePoint(new Point(),WorkspaceLayout).X>=MainTabs.ActualWidth,"resizing navigation keeps the activity panel to the right at width "+width);
            }
            layout.ColumnDefinitions[0].Width=new GridLength(250);UpdateLayout();
            divider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(divider),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.KeyDownEvent});
            divider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(divider),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.KeyUpEvent});
            await Task.Delay(60);UpdateLayout();
            Check(Math.Abs(navigationWidth-260)<1 && ResultsPanel.Margin.Left==0,"keyboard resizing updates navigation without adding a bottom log margin");
            SetCareRunning(false);SetBusy(true);RefreshCarePauseControls();
            Check(!pause.IsEnabled,"an unrelated busy check does not enable the scheduled-care navigation switch");SetBusy(false);
            carePausedState=false;SetCareRunning(true);Check(pause.IsEnabled,"a care run enables the known scheduled-care switch");
            bool stopped=stopRequested;NavCarePause_Click(this,new());Check(carePausedState==true && stopRequested==stopped,"navigation pause changes future scheduling without stopping the current run");
            SetCareRunning(false);NavCarePause_Click(this,new());Check(!pause.IsEnabled && carePausedState==true,"idle disabled navigation cannot resume a persisted pause");
            ToggleCarePauseFromTray();Check(carePausedState==false,"the tray can resume scheduled care while the navigation switch is disabled");
            carePausedState=null;SetCareRunning(true);Check(!pause.IsEnabled,"an unknown pause state remains disabled even during care");carePausedState=false;SetCareRunning(false);
            var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(this);encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var file=File.Create(Path.ChangeExtension(output,".png")))encoder.Save(file);
            preferences=preferences with{SidebarEnabled=true};PutPreferenceControls();ApplyPreferences();UpdateLayout();
            Check(SidebarQuitButton.IsVisible && FooterVersion.IsVisible,"sidebar mode retains an accessible Quit action and version label");
        }
        finally
        {
            carePausedState=paused;SetCareRunning(false);SetBusy(false);navigationWidth=originalWidth;preferences=initial;PutPreferenceControls();ApplyPreferences();MainTabs.SelectedIndex=tab;
            if(!sidebarVisual && MainTabs.Template.FindName("NavigationLayout",MainTabs) is Grid grid)grid.ColumnDefinitions[0].Width=new GridLength(originalWidth);
            UpdateActivityLayout();
        }
        File.WriteAllText(output,$"{checks} navigation layout/pause UI checks passed. Synthetic care state only; no maintenance or settings writes.\n");
    }
}
