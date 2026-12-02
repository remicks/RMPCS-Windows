# Code signing policy

**Status: not signed yet.** RMPCS is applying to the [SignPath Foundation](https://signpath.org) free code signing program for open-source projects. Until signing starts, releases are unsigned and Windows shows "Unknown publisher" in the administrator prompt. When signed releases start, this page will say:

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## What gets signed

Only files built from this repository:

- `RMPCS-Setup-<version>-x64.exe` and `RMPCS-Offline-Setup-<version>-x64.exe`
- the RMPCS MSI inside them
- `RMPCS.exe` and `RMPCS.Startup.exe`, in the installers and the portable ZIPs

Third-party files are never signed with the RMPCS certificate. The .NET runtime, LibreHardwareMonitor, PawnIO and PresentMon keep their own vendors' signatures, and RMPCS downloads them only from their official sources.

## How releases are built

- The source is public, licensed under [GPL-3.0](LICENSE).
- Every release is built by GitHub Actions ([release.yml](.github/workflows/release.yml)) from a commit on `main`, on a GitHub-hosted Windows runner. Nothing is built on a personal computer for release.
- A release runs the automated checks, publishes the files with a `SHA256SUMS.txt` list and refuses to replace a release that already exists.
- Once signing is set up, the signing step will run inside the same workflow, and each signing request will need manual approval before the signed files are published.

## Team roles

| Role | Members |
|---|---|
| Committers and reviewers | [remicks](https://github.com/remicks) |
| Approvers | [remicks](https://github.com/remicks) |

Everyone with one of these roles uses two-factor authentication on GitHub and SignPath.

## Privacy policy

RMPCS has no telemetry, analytics or advertising, and it does not send your files, logs or settings anywhere. It connects to other systems only in these cases:

- **Update checks:** when you choose Check for updates, or once a day at launch if you turn that option on (it is off by default). This reads the public release list from GitHub's API.
- **Downloads you start:** RMPCS updates from this repository's GitHub releases; the Microsoft .NET runtime from Microsoft, when setup finds it missing and you agree; and the optional LibreHardwareMonitor, PawnIO and PresentMon packages from their official GitHub releases.
- **Available app updates:** when you run this report, Windows Package Manager (WinGet) checks its own sources.

Diagnostic archives and logs are saved on your PC and are shared only if you send them yourself.

## Reporting a problem

If you think a signed RMPCS file was misused or is malicious, open an issue at [github.com/remicks/RMPCS-Windows/issues](https://github.com/remicks/RMPCS-Windows/issues). Don't attach the suspicious file itself; give its name, version and SHA-256 hash. Confirmed misuse will be reported to SignPath so the signature can be revoked.
