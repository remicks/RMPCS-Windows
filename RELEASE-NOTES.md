RMPCS v1.0.1 - Repair explanations, previous Windows files and old installers

- **Clean up & repair** now explains repair results in plain language. After **Repair Windows components (DISM)** or **Check Windows system files (SFC)**, the run summary has a **Repair results** section that says, for example, that nothing needed repairing, that damaged files were repaired and a restart is needed, or that DISM couldn't get repair files from Windows Update. It also names the Windows log with the details.
- **Clean up & repair > Previous Windows installation**: **Check for previous Windows files** measures Windows.old and Windows upgrade leftovers without changing anything.
  - It tells you if you can still go back to your previous Windows version.
  - **Open Windows Storage settings** takes you to Windows' own safe cleanup for these files. RMPCS doesn't delete them itself.
- **Disk cleanup > Old installers in Downloads** lists setup files (.exe, .msi, .msix, .appx) over 30 days old whose app is already installed, and says how each one was matched.
  - Only the top level of Downloads is searched, and nothing is selected for you.
  - Installers you pick are checked again and moved to the Recycle Bin.
- New Help article: **Repair results, previous Windows files and old installers**.
