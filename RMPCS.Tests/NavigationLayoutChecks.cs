using RMPCS.Core;
internal static class NavigationLayoutChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var pinned=new OverlayPreferences{PinToDesktop=true,Topmost=true,Widgets=true}.Normalize();
        check(pinned.PinToDesktop&&!pinned.Topmost&&pinned.Widgets,"desktop pin excludes topmost and supports detached widgets");
        var restored=System.Text.Json.JsonSerializer.Deserialize<OverlayPreferences>(System.Text.Json.JsonSerializer.Serialize(pinned))!.Normalize();
        check(restored==pinned,"desktop pin survives the preference serialization round trip");
        check(NavigationLayout.Width(double.NaN)==190 && NavigationLayout.Width(double.PositiveInfinity)==190,"invalid navigation widths return to the default");
        check(NavigationLayout.Width(20)==160 && NavigationLayout.Width(9999)==360 && NavigationLayout.Width(250)==250,"navigation resize limits protect the page and preserve valid widths");
        check(!NavigationLayout.CanPauseScheduledCare(false,false) && !NavigationLayout.CanPauseScheduledCare(false,true),"idle navigation cannot pause or resume scheduled care");
        check(NavigationLayout.CanPauseScheduledCare(true,false) && NavigationLayout.CanPauseScheduledCare(true,true) && !NavigationLayout.CanPauseScheduledCare(true,null),"care-running pause navigation still rejects an unknown stored state");
    }
}
