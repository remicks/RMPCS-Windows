RMPCS v0.14.1 - Offline distribution hotfix

- Add an offline-portable ZIP to every release, with Redist beside the launcher containing the pinned Microsoft .NET Desktop Runtime, optional PawnIO setup and LibreHardwareMonitor package.
- Add a separate offline setup EXE embedding the same packages plus the normal RMPCS MSI, preserving installation/upgrade progress, shortcut/admin choices, run-after-install and optional sensor consent.
- Prefer bundled install files in offline mode, with unchanged checksum/publisher verification and no automatic package-download fallback for missing or damaged files.

Also fix an existing runtime publisher-name mismatch: the pinned Microsoft runtime is signed with the .NET certificate. Verification now checks the exact certificate from the Windows-verified signer chain alongside the pinned SHA-512, rather than expecting a different display name. Trust/revocation checks remain mandatory.

Standard setup EXE, MSI, portable ZIP, source bundle, icons, runtime links and checksums continue to build. Both offline downloads are required before the release announcement is sent. All download hashes are included in SHA256SUMS.txt. Redist contains package provenance, upstream license notices and corresponding sensor sources; offline setup embeds source/license materials too. See Bootstrap/OFFLINE-README.md and the extracted Redist/README.md.

Offline means install files are bundled. Windows certificate-chain and revocation checks may still need internet on a machine without cached trust data. Verification remains mandatory and fails closed; no Windows protection is weakened. Runtime installation is a system change, sensors remain optional, and monitoring stays off. Installed RMPCS does not retain the bundled installers: rerun offline setup's optional review or use offline-portable when installing sensors later without package downloads.

Validation covers real pinned package checksums, runtime/driver publisher verification, embedded/local payloads, missing/corrupt/oversized isolated files, progress UI, normal installer regressions and existing app self-checks. No runtime/driver installation, real cleanup or maintenance is performed by those checks. Clean-machine offline installation/upgrade/reboot testing remains a supervised follow-up. Unsigned development prerelease.
