using RMPCS.Core;
internal static class OverlayLayoutChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var old=AppPreferences.Parse("{\"Overlay\":{\"Width\":340}}").Overlay;
        check(old.Width==340&&old.Height==0&&old.Layout=="Vertical"&&old.Alignment=="Left"&&!old.Enabled,"older overlay preferences keep automatic height and vertical left alignment");
        var bad=new OverlayPreferences{Width=int.MaxValue,Height=int.MaxValue,Layout="file://bad",Alignment="wrong"}.Normalize();
        check(bad.Width==1600&&bad.Height==1600&&bad.Layout=="Vertical"&&bad.Alignment=="Left","invalid layout values and extreme geometry are bounded");
        check(new OverlayPreferences{Width=-2,Height=1}.Normalize() is{Width:180,Height:120}&&new OverlayPreferences{Height=-1}.Normalize().Height==0,"small dimensions and automatic height normalize safely");
        var item=new WidgetPlacement("CPU","Current",.2,.3,true,531,247);
        check(WidgetLayout.Parse(WidgetLayout.Save([item])).Single()==item,"individual widget sizes round trip with position and locks");
        check(WidgetLayout.Parse("[{\"Key\":\"CPU\",\"Monitor\":\"Current\",\"X\":0.2,\"Y\":0.3,\"Locked\":true}]").Single() is{Width:0,Height:0},"legacy widget layouts inherit global dimensions");
        check(WidgetLayout.Parse(WidgetLayout.Save([item with{Width=int.MaxValue,Height=1}])).Single() is{Width:1600,Height:120},"widget dimensions are independently bounded");
        foreach(string layout in new[]{"Vertical","Horizontal"})foreach(string alignment in new[]{"Left","Center","Right"})
        {
            var options=new OverlayPreferences{Width=731,Height=383,Layout=layout,Alignment=alignment,WidgetLayoutJson=WidgetLayout.Save([item])}.Normalize();
            var prefs=new AppPreferences{Overlay=options};
            check(AppPreferences.Parse(prefs.ToJson()).Overlay==options,"layout, alignment and custom dimensions survive saving: "+layout+"/"+alignment);
            var resized=options.WithDimensions(900,0);var placement=WidgetLayout.Parse(resized.WidgetLayoutJson).Single();
            check(resized.Width==900&&resized.Height==0&&placement==item with{Width=0,Height=0},"global size choices reset size overrides and preserve widget position/lock");
        }
    }
}
