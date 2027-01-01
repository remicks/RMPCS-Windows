# Strict quiet update policy (RMPCS 2.0.10)

The Windows Setup EXEs accept the same opt-in contract:

```text
--quiet-update-only --expected-install-dir <fully qualified path> --expected-installed-version <numeric stable version>
```

This capability applies to the exact official, machine-wide **2.0.9 → 2.0.10** pair at the protected Program Files install path. A later version pair requires its own audit and metadata. A rejected quiet request never falls through to the wizard, installation, repair, or removal. Normal Setup and RMPCS's existing `--update` handoff are unchanged.

- Setup requires the published 2.0.9 machine ProductCode and the registered executable component at the canonical path. It checks ownership and write permissions, refuses reparse points, and rehashes the installed runtime against the 2.0.9 inventory whose digest was independently verified against the signed public release. The auxiliary cleanup script is also hashed against the exact embedded MSI authenticated by the signed public Setup digest.
- Admin approval remains Windows' explicit UAC prompt from a non-elevated process. No approval bypass; Setup does not force-close RMPCS. The installed identity and running state are rechecked immediately before passing a held, rehashed MSI from admin-only staging to Windows Installer.
- Windows Installer runs its own related-product detection in the serialized execute sequence. After transaction initialization and before old product removal, guarded quiet MSI execution rejects a missing, different, multiple, same, or newer product and any unsafe change to saved choices. Reboot is suppressed; optional sensors, registry startup changes and reopening the app are not called.
- Exit codes: 0 success; 1603 refused or failed; 1618 app/installation busy; 3010 success with manual restart required; 1223 UAC approval declined. 1641 is not a supported result; the MSI has no reboot action and is invoked with explicit reboot suppression.
- Verification divides synthetic bootstrap parsing, restricted native MSI conditions, and a hosted-only real old-product upgrade. The latter must run only in an ephemeral Windows runner; it never runs on a user's machine.

Primary Windows Installer references:
[Execute-sequence mutex](https://learn.microsoft.com/windows/win32/msi/-msiexecute-mutex),
[Related product detection](https://learn.microsoft.com/windows/win32/msi/findrelatedproducts-action),
[Transaction ordering](https://learn.microsoft.com/windows/win32/msi/removeexistingproducts-action),
[Machine-scope registration API](https://learn.microsoft.com/windows/win32/api/msi/nf-msi-msigetproductinfoexw).
