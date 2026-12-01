RMPCS v0.14.15 - Installer message hotfix

- Fixed informational Windows Installer log messages being displayed as error dialogs during installation, upgrade and repair, including Logging started and Action ended / Return value 1.
- Replaced raw message-type comparisons with named native constants. Actual errors, warnings, user requests and insufficient-space messages retain their correct handling; informational messages cannot overwrite the recorded failure cause.
- Preserved message-box buttons, icon and default-button flags, and subscribed explicitly to Restart Manager file-in-use messages.
- Added callback regression checks for a 2,000-message informational stream, real failure categories, user-response return values and source-resolution delegation.
- Existing installations of 0.14.14 can upgrade normally. No uninstall, version-registry editing or automatic cleanup is required by this fix. An interrupted transaction may still require Windows Installer recovery; use setup's Cancel action and allow rollback to finish.

Live upgrade/repair completion remains to be verified on an administrator test system. Synthetic checks do not install or repair RMPCS.
