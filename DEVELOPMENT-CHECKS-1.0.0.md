# RMPCS 1.0.0 stable release verification

RMPCS 1.0.0 is the first stable release, with the same features as v0.15.7.
- Release workflow renamed to "Build Windows release"; releases are created with --latest instead of --prerelease. The immutable-release guard, asset list, checksums and the Discord announcement job are unchanged (the announcement workflow is called by tag and does not depend on the prerelease flag).
- AppPreferences.IncludePrereleases now defaults to false, so new installs and preference files without the value are offered stable releases only; a saved choice is kept. The update checker already excluded GitHub prereleases and SemVer pre-release tags from the stable channel, so existing preview-channel users are offered 1.0.0 as well.
- Help, README, release notes and roadmap describe the stable channel; the README notes that setup files are not yet code-signed and can be verified with SHA256SUMS.txt.
- Versioning continues with patch-only bumps (1.0.0 -> 1.0.1) unless requested otherwise.

Validation:
- Release build succeeded with zero warnings and errors for Core, App and Tests.
- Core suite: 1,340 checks passed (the defaults check now expects preview releases off).
- Administrator UI suites: file tools 98, monitoring/native windows 271, presentation 82, sidebar 195 across 3 displays, theme 161, tray menu 37, setup wizard 17; light and dark previews rendered; elevated read-only health scan exit 0.
