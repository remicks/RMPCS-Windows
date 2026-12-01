# RMPCS v0.14.14 runtime setup

## Easiest path

- **Installed edition:** open the versioned `RMPCS-Setup-<version>-x64.exe` (v0.13.8 and earlier: `RMPCS.Setup.exe`). If the required runtime is missing, leave the clearly labelled prerequisite option enabled and continue. Approve Windows elevation and the prerequisite consent. The verified Microsoft runtime installs in the background; RMPCS installation progress remains in the same themed window.
- **Portable edition:** extract every file, then open `Launch-RMPCS.exe`. It launches the app directly when a compatible runtime exists; otherwise it presents first-run prerequisite setup. `--setup` opens setup explicitly.
- **MSI engine:** embedded inside the Setup EXE for upgrade, repair, rollback and uninstall compatibility. No separate MSI download is published from v0.14.14 onward.

The launchers run on Windows 11's included .NET Framework. The main app needs **Microsoft .NET 10 Desktop Runtime (Windows x64)**, which includes the base .NET Runtime. Running the app does not require an SDK or ASP.NET Core runtime. Installing a shared runtime changes the system even for portable RMPCS.

## Official Microsoft links

- [Pinned 10.0.15 Windows x64 Desktop Runtime installer](https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.15/windowsdesktop-runtime-10.0.15-win-x64.exe)
- [Microsoft .NET 10 download page - latest Desktop Runtime patches](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- [Official 10.0.15 release metadata and hashes](https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.15/release.json)
- [Windows runtime installation guidance](https://learn.microsoft.com/en-us/dotnet/core/install/windows)

The launchers only download/use this exact pinned 10.0.15 installer. Its official SHA-512 is:

```
f838960962172f1a769c49fa600e6f60f56f8d08a28e3cb878890ffc2e3a7a2e1b65697588e23efa767b8b8e8523ec01f55e875120507dde16d9a0869102dab3
```

They also require valid Windows Authenticode trust and a Microsoft Corporation signer before execution. Unknown redirects, unexpected sizes, checksum mismatches, rejected elevation and installer failures stop setup. Files are locked against modification during verification and execution. The exact offline-file option applies identical checks; certificate/revocation validation can require internet access or previously cached trust data.

You can cancel and install a compatible newer .NET 10 Desktop Runtime manually using Microsoft's download page, then reopen the launcher. A compatible installed runtime is reused rather than unnecessarily reinstalling the pinned version. Reported restart requirements are displayed; RMPCS's prerequisite flow does not schedule an automatic restart.

Native Microsoft runtime installation and full elevated install/uninstall have not been exercised in this managed development environment. Treat v0.9 as a development prerelease pending supervised validation on a suitable PC.

## Offline downloads (v0.14.1 and later)

The separate `RMPCS-v<version>-win-x64-offline-portable.zip` includes `Redist` alongside `Launch-RMPCS.exe`. Extract everything and keep that layout. The launcher uses its bundled runtime when needed; optional sensor setup uses the bundled PawnIO and LibreHardwareMonitor packages. `RMPCS-Offline-Setup-<version>-x64.exe` embeds those same installers plus the normal RMPCS MSI. Both retain all consent, hash and publisher checks. Windows may require internet for certificate/revocation data; unavailable trust data stops setup. Missing/corrupt bundled packages do not trigger an automatic download fallback. Runtime installation still changes the system; sensors remain optional and are not enabled automatically. See Redist/README.md in the offline portable download. Corresponding sensor sources and license notices accompany that download; retain them when redistributing. The standard/offline Setup EXEs and portable formats remain available.
The pinned runtime installer uses Microsoft's .NET signing certificate (thumbprint BB793DB742624269BB5F4515BBE9A3DF418F588D). v0.14.1 validates this exact certificate from the Windows-verified signer chain, in addition to the pinned SHA-512. This corrects the earlier display-name mismatch without bypassing trust/revocation verification.
