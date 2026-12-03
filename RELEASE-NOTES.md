RMPCS v1.0.2 - Fix for updates that wouldn't start

- **Fixed:** updating to v1.0.0 or v1.0.1 with the installer could leave out RMPCS.Core.dll, so RMPCS showed an error and wouldn't start.
  - RMPCS.Core.dll's version number had gone down at v1.0.0. Windows Installer then kept the old copy of the file, and removed it along with the previous version.
  - Installing v1.0.2 puts the file back. Your settings are not affected.
- RMPCS.Core.dll now has a version number above every earlier release. The installer build now refuses to create an installer that would downgrade it.
- Everything from v1.0.1 is included: plain-language repair results, the previous Windows installation check and the old installer review in Downloads.
