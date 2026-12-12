# RMPCS runtime setup

## No separate .NET runtime

RMPCS ships its own .NET 10 runtime. The main app is published self-contained for Windows x64, so its runtime files sit beside `RMPCS.exe` and no shared Microsoft .NET Desktop Runtime is installed, needed or used. Installed apps such as other .NET programs and any runtime you already have are left alone.

- **Installed edition:** open the versioned `RMPCS-Setup-<version>-x64.exe`. Approve the Windows administrator prompt; setup installs the embedded MSI. There is no runtime prerequisite step.
- **Portable edition:** extract every file, then open `Launch-RMPCS.exe`. It verifies the companion app files and launches RMPCS. `--setup` opens the optional sensor setup screen. Keep every EXE, DLL and JSON file together.
- **MSI engine:** embedded inside the Setup EXE for upgrade, repair, rollback and uninstall compatibility.

The launchers run on Windows 11's included .NET Framework.

## Why self-contained

RMPCS runs as administrator, and its optional care schedule starts it elevated without a prompt. A framework-dependent app finds its runtime through environment settings that a standard user can change for their own account, which could let that account load its own code into the elevated app. A self-contained app loads only the runtime that ships in its own protected install folder. RMPCS also turns off .NET startup hooks and refuses to start elevated when loader-related environment variables are set.

The app folder is larger as a result (roughly 150-170 MB unpacked); the downloads grow by about 60-70 MB each.

## Updating the runtime

Runtime security fixes arrive with RMPCS updates, which rebuild against the current .NET 10 patch release. Windows Update does not patch the copy inside RMPCS.

## Offline downloads

The `RMPCS-v<version>-win-x64-offline-portable.zip` and `RMPCS-Offline-Setup-<version>-x64.exe` carry only the optional PawnIO and LibreHardwareMonitor packages; neither needs a runtime installer. Both keep all consent, hash and publisher checks. Windows may need internet for certificate/revocation data; unavailable trust data stops setup. Missing or changed bundled packages do not trigger an automatic download. Sensors remain optional and are not enabled automatically. See Redist/README.md in the offline portable download.
