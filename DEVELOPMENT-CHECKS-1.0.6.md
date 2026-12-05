# RMPCS 1.0.6 release workflow check

Scope
- Only .github/workflows/release.yml changed, plus version, README, ROADMAP and release notes. App, installer and test source are unchanged from v1.0.5.

Problem
- Runs 47241182357 (v1.0.3) and 47242281727 (v1.0.4) failed at "Publish immutable set of release files" with "Release already exists". Each version had already been published by an earlier run (a manual dispatch, then the push of the same version bump). The releases and Discord posts were correct; only the duplicate run was red.

Change
- New first step "Skip if this version is already published" runs gh release view for v<release-version.txt>. If the release exists it writes a notice and sets published=true; build, live update-feed check and publish are skipped, and the discord job only runs when package returned a tag.
- The publish step keeps its own existing-release guard as a backstop against a race between two runs.

Validation
- Workflow YAML parses. The v1.0.6 run is the first real run of the normal path (new version: build, full checks in Build-Release.ps1, publish, announce). A later re-run or dispatch of v1.0.6 exercises the skip path.

Version: 1.0.6.
