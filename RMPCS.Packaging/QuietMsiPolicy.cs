static class QuietMsiPolicy
{
    internal const string PriorProduct = "{71B155E9-51B8-4C5E-A090-2D11A61F4F3F}";
    internal const string RejectUpgrade = "RMPCSQUIETUPDATE AND (RMPCSQUIETUPDATE <> \"1\" OR UILevel <> 2 OR ALLUSERS <> \"1\" OR Installed OR REMOVE OR REINSTALL OR NEWERFOUND OR OLDPRODUCTS <> \"" + PriorProduct + "\")";
    internal const string RejectDesktop = "RMPCSQUIETUPDATE AND (NOT (PREVIOUS_CREATE_DESKTOP = \"0\" OR PREVIOUS_CREATE_DESKTOP = \"1\") OR CREATE_DESKTOP <> PREVIOUS_CREATE_DESKTOP)";
    internal const string RejectMenu = "RMPCSQUIETUPDATE AND (NOT (PREVIOUS_CREATE_STARTMENU = \"0\" OR PREVIOUS_CREATE_STARTMENU = \"1\") OR CREATE_STARTMENU <> PREVIOUS_CREATE_STARTMENU)";
    internal const string RejectAdmin = "RMPCSQUIETUPDATE AND (PREVIOUS_ALWAYS_ADMIN <> \"1\" OR ALWAYS_ADMIN <> \"1\")";
}
