# RMPCS unified settings verification

- General, Window & tray, Appearance and Updates follow the shared app order. RMPCS-specific maintenance, custom tray actions, docking/overlay, backup and repair remain under advanced settings.
- Save changes and Discard changes use one pinned footer. Previewing appearance does not save it, and palette export only writes a separate new file. Settings backup still uses the existing separate review/confirmation flow.
- A local family palette is UTF-8 JSON with exactly format, version and accent. Version 1 exports only #RRGGBB accent in a .palette.json file. No other settings are transferred. The reader caps input at 4096 bytes and rejects duplicates, unsupported fields or formats, and invalid colors.
- Update checks use the saved channel. Update package verification is signed release checksums, not Windows executable Authenticode. Installation remains a separate explicit action.
- Hidden WPF checks can call MainWindow.VerifyUnifiedSettingsUi on a never-shown test instance; core checks run in RMPCS.Tests. Hidden checks exercise compact bounds and accessibility metadata, not actual Narrator or a physical high-DPI configuration.
