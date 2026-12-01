# Release announcements

The release build calls `discord-release.yml` after every asset has uploaded. Its preflight validates the exact release tag, trusted GitHub download links, nonempty uploaded files, and webhook format before sending a compact changelog.

From v0.14.14 onward, preflight requires the unified normal/offline Setup EXEs and portable downloads; a standalone MSI is required only for historical releases that published one. Boundary coverage is in `scripts/prepare-discord-release.test.cjs`.

To retry an announcement that failed before delivery, run `discord-release.yml` manually with the exact tag and `announce=true`. When workflow dispatch is unavailable, commit an explicit change to `release-announcement.json` on main: set `tag` to the published release and give `request` a new identifier. `request-release-announcement.yml` sends through the same preflight and reusable workflow. Ordinary source changes do not send recovery announcements. Changing the request again or re-running a delivered job intentionally sends another message; check the prior job's delivery status first.

This recovery mechanism neither rebuilds nor replaces release assets. Webhook secrets stay in GitHub Actions.
