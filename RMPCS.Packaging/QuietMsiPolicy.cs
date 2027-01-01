static class QuietMsiPolicy
{
    internal const string PriorProduct = "{A6035764-408E-4490-9D7C-DF469D56DAD5}";
    internal const string TargetVersion = "2.0.10";
    internal const string RejectUpgrade = "RMPCSQUIETUPDATE AND (RMPCSQUIETUPDATE <> \"1\" OR ProductVersion <> \"" + TargetVersion + "\" OR UILevel <> 2 OR ALLUSERS <> \"1\" OR Installed OR REMOVE OR REINSTALL OR NEWERFOUND OR OLDPRODUCTS <> \"" + PriorProduct + "\")";
    internal const string RejectDesktop = "RMPCSQUIETUPDATE AND (NOT (PREVIOUS_CREATE_DESKTOP = \"0\" OR PREVIOUS_CREATE_DESKTOP = \"1\") OR CREATE_DESKTOP <> PREVIOUS_CREATE_DESKTOP)";
    internal const string RejectMenu = "RMPCSQUIETUPDATE AND (NOT (PREVIOUS_CREATE_STARTMENU = \"0\" OR PREVIOUS_CREATE_STARTMENU = \"1\") OR CREATE_STARTMENU <> PREVIOUS_CREATE_STARTMENU)";
    internal const string RejectAdmin = "RMPCSQUIETUPDATE AND (PREVIOUS_ALWAYS_ADMIN <> \"1\" OR ALWAYS_ADMIN <> \"1\")";
}
