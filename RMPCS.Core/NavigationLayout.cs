namespace RMPCS.Core;

public static class NavigationLayout
{
    public const double DefaultWidth = 190, MinimumWidth = 160, MaximumWidth = 360, DividerWidth = 8;
    public static double Width(double value) => double.IsFinite(value) ? Math.Clamp(value,MinimumWidth,MaximumWidth) : DefaultWidth;
    public static bool CanPauseScheduledCare(bool careRunning, bool? pauseState) => careRunning && pauseState is not null;
}
