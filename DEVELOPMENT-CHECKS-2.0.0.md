# Development checks: RMPCS 2.0.0

- Verified native MSI scope, directory and component identity, conditional shortcut ownership, transactional related-product removal, and rejection of a destructive shared-folder cleanup row. Standard and offline Setup embed the same MSI; portable setup is not affected.
- CI provisions a disposable Windows runner, builds the pinned v1.0.17 MSI source, and performs a quiet baseline install followed by the candidate's quiet major upgrade, with no app launch. It checks the installed version and shortcut target, removal of the old link, preservation of the desktop-shortcut opt-out, and byte-for-byte preservation of a sibling shortcut and sample maintenance record plus a sample HKCU preference.
- The fixture does not exercise every historical version, manual bootstrap UI, real user data, task execution, interruption or every Windows configuration. Existing application and protected storage locations are unchanged.
