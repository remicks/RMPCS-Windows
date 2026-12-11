# Code signing policy

**Status: programs are not code-signed; update checksums are signed.**

RMPCS's programs (`RMPCS.exe`, the setup files and the MSI) don't carry a Windows code signing certificate, so Windows shows "Unknown publisher" in the administrator prompt. A certificate costs money every year, and the free SignPath Foundation program declined the project, so there are no plans to code-sign for now.

## Signed update checksums (since v1.0.9)

- Every release publishes `SHA256SUMS.txt`, the SHA-256 of each release file, and `SHA256SUMS.txt.sig`, an ECDSA P-256 signature of that list.
- The private signing key is kept offline on the maintainer's PC, encrypted for the maintainer's Windows account. It is never uploaded to GitHub, its secrets or its workflows.
- The signed text names this repository and the release tag, so a signature can't be reused for another release.
- RMPCS's Install update checks the signature with the public key built into the app (`RMPCS.Core/UpdateSignature.cs`) before downloading the setup, then checks the setup against the signed list. A release with a missing or wrong signature is never downloaded or run.
- So someone who took over the GitHub account or the release workflow could publish files, but couldn't get them installed through RMPCS's updater.

## Checking a download yourself

1. Download the file and `SHA256SUMS.txt` from the same release.
2. In PowerShell, run `Get-FileHash .\RMPCS-Setup-<version>-x64.exe` and compare the hash with the file's line in `SHA256SUMS.txt`.
3. To check the list itself, download `SHA256SUMS.txt.sig` too and, from a copy of this repository, run `dotnet run --project RMPCS.Tests -c Release -- --verify-signature v<version> SHA256SUMS.txt SHA256SUMS.txt.sig`. It uses the same check as Install update.

## How releases are built

- The source is public, licensed under [GPL-3.0](LICENSE).
- Every release is built by GitHub Actions ([release.yml](.github/workflows/release.yml)) from a commit on `main`, on a GitHub-hosted Windows runner, and runs the automated checks. It refuses to replace a release that already exists.
- The workflow creates the release as a draft. The maintainer then runs [Sign-Release.ps1](Sign-Release.ps1) on their own PC. It checks that the draft was built from the current `main` commit, that every file matches `SHA256SUMS.txt` and that the setup reports the right version. Then it signs the list, uploads the signature, publishes the release and checks the public signature again. Publishing sends the Discord announcement.
- Third-party files keep their own vendors' signatures. The .NET runtime, LibreHardwareMonitor, PawnIO and PresentMon are downloaded only from their official sources.

## Team roles

| Role | Members |
|---|---|
| Committers and reviewers | [remicks](https://github.com/remicks) |
| Approvers | [remicks](https://github.com/remicks) |

Everyone with one of these roles uses two-factor authentication on GitHub.

## Privacy policy

RMPCS has no telemetry, analytics or advertising, and it does not send your files, logs or settings anywhere. It connects to other systems only in these cases:

- **Update checks:** when you choose Check for updates, or once a day at launch if you turn that option on (it is off by default). This reads the public release list from GitHub's API.
- **Downloads you start:** RMPCS updates from this repository's GitHub releases; the Microsoft .NET runtime from Microsoft, when setup finds it missing and you agree; and the optional LibreHardwareMonitor, PawnIO and PresentMon packages from their official GitHub releases.
- **Available app updates:** when you run this report, Windows Package Manager (WinGet) checks its own sources.

Diagnostic archives and logs are saved on your PC and are shared only if you send them yourself.

## Reporting a problem

If you think an RMPCS file or release was tampered with or is malicious, open an issue at [github.com/remicks/RMPCS-Windows/issues](https://github.com/remicks/RMPCS-Windows/issues). Don't attach the suspicious file itself; give its name, version and SHA-256 hash.
