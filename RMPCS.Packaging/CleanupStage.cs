using System.Text;
internal static class CleanupStage
{
    internal const string UninstallOnly = "REMOVE~=\"ALL\" AND NOT UPGRADINGPRODUCTCODE";
    // Type 34 (directory/exe) + in-script + no impersonation + commit + ignore return code.
    internal const int PreflightType = 34 | 1024 | 2048;
    internal const int CommitType = PreflightType | 512 | 64;
    internal static string Command(string trustedPackageScript, bool committed)
    {
        // Fixed machine-derived location; no user-controlled MSI property, shell argument or source file.
        var code = "& {\n" + trustedPackageScript + "\n} -InstallRoot (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Degenerates Inc\\RMPCS')"+ (committed ? " -Committed" : "");
        var cmd = "\"[System64Folder]WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -NonInteractive -EncodedCommand " +
            Convert.ToBase64String(Encoding.Unicode.GetBytes(code));
        if (cmd.Length > 28000) throw new InvalidDataException("Cleanup payload is too large for a bounded Windows process command line.");
        return cmd;
    }
}
