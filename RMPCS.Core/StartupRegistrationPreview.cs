namespace RMPCS.Core;

public static class StartupRegistrationPreview
{
    public static string Describe(bool currentUser, bool allUsers, bool legacy, bool legacyEnabled,
        bool targetEnabled, AppStartupScope targetScope, bool? targetTray, bool legacyTray, bool registrationChanged,
        bool canRegisterAllUsers, bool reviewingRepair = false)
    {
        bool changesRegistration = registrationChanged || (reviewingRepair && (legacy || (currentUser && allUsers)));
        var current = new List<string>();
        if (currentUser) current.Add("this Windows user");
        if (allUsers) current.Add("all Windows users");
        if (legacy) current.Add(legacyEnabled ? "legacy sign-in task (enabled)" : "legacy sign-in task (disabled)");
        string before = current.Count == 0 ? "off" : string.Join(", ", current);
        string after = changesRegistration
            ? (!targetEnabled ? "off" : targetScope == AppStartupScope.AllUsers ? "all Windows users" : "this Windows user")
            : before;
        bool coversOthers = changesRegistration ? targetEnabled && targetScope == AppStartupScope.AllUsers : allUsers;
        bool willLaunch = changesRegistration ? targetEnabled : currentUser || allUsers || legacyEnabled;
        bool tray = targetTray ?? legacyTray;
        string nextSignIn = willLaunch
            ? $"At your next sign-in, RMPCS requests administrator approval and opens {(tray ? "in the tray if the icon is available (otherwise as a window)" : "as a window")}. If Windows blocks startup or permission is declined, it does not open."
            : "RMPCS will not start automatically at your next sign-in.";
        string affected = changesRegistration && allUsers && !coversOthers
            ? "Other Windows users lose this PC-wide startup entry."
            : coversOthers ? "The registration applies to all Windows users; their own saved appearance and tray preferences are not changed."
            : "No new startup registration is made for other Windows users.";
        if (!changesRegistration && (legacy || (currentUser && allUsers)))
            affected += " Existing legacy or duplicate registration stays as-is until reviewed separately.";
        if (changesRegistration && targetEnabled && targetScope == AppStartupScope.AllUsers && !canRegisterAllUsers)
            return $"Current registration: {before}.\nProposed: {after} (not available from this copy).\nAll-user startup requires the protected installed edition; no new registration will be applied.";
        if (reviewingRepair && changesRegistration) affected += " Redundant RMPCS startup entries will be removed.";
        string afterLabel = reviewingRepair ? "After repair" : "After saving";
        string manual = targetTray == true ? "Fresh manual launches start in the tray when available." : "Fresh manual launches open a window.";
        return $"Current registration: {before}.\n{afterLabel}: {after}. {affected}\n{nextSignIn} {manual}";
    }
}
