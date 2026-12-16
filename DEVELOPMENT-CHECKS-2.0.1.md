# Development checks: RMPCS 2.0.1

- The `Build and test` workflow on PR #15 (commit `413e616`, hosted Windows runner) passed: Release builds of Core, App, Packaging and Tests with zero warnings and errors, and the core suite with 1,491 checks, including WinGet report completeness and reconcile, the wider problem-report redaction and the uninstall setup-cache cleanup script.
- The same run's `Build-Release.ps1` passed the isolated UI self-checks, including `--file-tools-ui-check` (tray switch dash and label, the estimate's accessible name and live region, Copy draft, empty-history text, catalog entries against section headers), and 83 installer version, upgrade, native-condition and corruption-regression checks.
- The hosted upgrade test installed the pinned v1.0.17 MSI built from source, then the candidate MSI, and preserved the protected app path, shortcut option, shared-folder peer, sample preference and sample local data.
- This release changes only the version. Its own build is checked by the same workflow before merging. No manual check, in-place installation or upgrade on the maintainer PC.
