# RMPCS offline packages

Extract the entire offline-portable ZIP, keeping `Redist` next to `Launch-RMPCS.exe`. Open that launcher. If .NET 10 Desktop Runtime is missing, it offers the bundled Microsoft installer with normal consent, license and UAC prompts. If the runtime is already present, it opens RMPCS normally. `Launch-RMPCS.exe --setup` opens prerequisite setup explicitly. The offline setup EXE embeds the same three prerequisite packages and the RMPCS MSI; installation, upgrade, shortcut, administrator, progress and run-after-install behavior matches the normal setup EXE.

Included install files:

- `windowsdesktop-runtime-10.0.15-win-x64.exe`: Microsoft .NET 10 Desktop Runtime x64, including the base runtime.
- `PawnIO_setup.exe`: optional PawnIO 2.2.0 installer.
- `LibreHardwareMonitor.NET.10.zip`: optional official LibreHardwareMonitor 0.9.6 package, including reviewed managed dependencies.

Optional sensors remain a separate opt-in, never a requirement for basic monitoring. In portable RMPCS, use Settings > Realtime system overlay > Temperature sources > Review / install optional sensor components. In offline EXE setup, select the optional sensor review during installation. The helper uses the bundled packages for that session. Installed RMPCS does not retain these large installers: to install sensors later without package downloads, rerun offline setup and select the optional review, or use the offline-portable copy's review. Standalone MSI and the normal setup/portable downloads remain unchanged.

All executable packages must pass the same fixed checksums and Windows publisher/trust/revocation checks as online setup. No silent driver installation, monitoring enablement or security bypass is introduced. Windows may need internet for certificate-chain or revocation information on a machine without cached trust data. If trust cannot be established, setup stops; offline means bundled install files, not disabled Windows security checks. Missing, changed or oversized bundled files stop their setup; there is no automatic package-download fallback in offline mode. Follow vendor restart requests.

Runtime installation is a shared system change even when RMPCS itself is portable. The setup EXE needs writable local temporary storage for verified files. Update checks, external links and other explicitly network-based tools remain network features of RMPCS; bundling installers does not change them.

`PROVENANCE.json` records fixed official package URLs, embedded hash pins and upstream source revisions. `SHA256SUMS.txt` lists all Redist files. `Sources` contains corresponding LHM, PawnIO, PawnIO.Modules and PawnPP sources, plus the upstream PawnIO.Setup release-repository snapshot (that repository contains release metadata, not installer-wrapper source); PawnPP is the PawnIO source submodule and should be placed at PawnIO/PawnPP for a source build. Preserve all upstream license notices. These original packages retain their own licenses and do not imply endorsement. Source and license materials are also supplied with the companion offline-portable download on the same release page. Never run a substituted installer to work around a verification error.
