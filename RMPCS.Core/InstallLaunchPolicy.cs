namespace RMPCS.Core;

public static class InstallLaunchPolicy
{
    public static bool CanRun(bool administrator) => administrator;
}
