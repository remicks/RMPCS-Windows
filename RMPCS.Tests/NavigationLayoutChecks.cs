using RMPCS.Core;
internal static class NavigationLayoutChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(NavigationLayout.Width(double.NaN)==190 && NavigationLayout.Width(double.PositiveInfinity)==190,"invalid navigation widths return to the default");
        check(NavigationLayout.Width(20)==160 && NavigationLayout.Width(9999)==360 && NavigationLayout.Width(250)==250,"navigation resize limits protect the page and preserve valid widths");
        check(!NavigationLayout.CanPauseScheduledCare(false,false) && !NavigationLayout.CanPauseScheduledCare(false,true),"idle navigation cannot pause or resume scheduled care");
        check(NavigationLayout.CanPauseScheduledCare(true,false) && NavigationLayout.CanPauseScheduledCare(true,true) && !NavigationLayout.CanPauseScheduledCare(true,null),"care-running pause navigation still rejects an unknown stored state");
    }
}
