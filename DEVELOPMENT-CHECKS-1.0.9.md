# Development checks for 1.0.9

v1.0.9 adds signed update checksums: `SHA256SUMS.txt` is signed offline with an ECDSA P-256 release key, and Install update refuses releases whose `SHA256SUMS.txt.sig` is missing or doesn't verify. The release workflow now builds a draft that `Sign-Release.ps1` signs and publishes on the maintainer's PC.

## Signing key

- Created with `Sign-Release.ps1 -NewKey` in `%USERPROFILE%\.release-signing`. The folder doesn't inherit permissions and grants access only to the maintainer's account and SYSTEM. The key file is DPAPI-encrypted (CurrentUser) with app-specific entropy. A one-time PEM backup was written there to be moved offline.
- The public key is built into `RMPCS.Core/UpdateSignature.cs`. No private key material is in the repository, GitHub secrets, logs or chat.
- Cross-check: a sample signed in PowerShell with the real key verified with RMPCS's code (`RMPCS.Tests --verify-signature`, exit 0). The same signature under another tag was refused (exit 1).

## Automated checks

- Core tests: 1,408 checks passed (18 new in `Version109Checks`):
  - a valid signature verifies;
  - a changed list, another tag or another key fails;
  - throwaway keys fail against the real key;
  - empty, malformed, wrong-length and oversized signatures are refused without errors;
  - an oversized list is refused;
  - the built-in key is a complete P-256 key;
  - the signed text names the repository and tag;
  - the signing script uses the same text and format, and holds no key material;
  - a release without `SHA256SUMS.txt.sig` can't be selected for Install update.
- Administrator UI suites:
  - All passed: monitor, presentation, sidebar, theme, tray menu, setup wizard, file tools (124) and health scan, plus the light and dark previews.
  - Presentation (83) now also checks that a newer release without a signature keeps Install update off and explains why.
- `Build-Release.ps1`: passed, with 0 warnings, 0 errors and 80 installer checks.

## Real upgrade

- Installed 1.0.8 → local `RMPCS-Setup-1.0.9-x64.exe --update` (elevated).
- 1.0.9 is registered, `RMPCS.Core.dll` is 2.0.9.0, and RMPCS reopened and is responding. The user confirmed it's installed and running.
- Updates from 1.0.8 don't check signatures. The first in-app update that checks a signature will be 1.0.9 → 1.0.10.

## Release

- The workflow builds the v1.0.9 draft.
- `Sign-Release.ps1` checks the draft's commit, its file hashes and the setup's version, signs the list, uploads `SHA256SUMS.txt.sig`, publishes it as Latest and verifies the public signature without credentials.
- Publishing sends the Discord announcement through `discord-release.yml` (`release: published`).
