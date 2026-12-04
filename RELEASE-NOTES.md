RMPCS v1.0.3 - One-step updates

- **Settings > GitHub updates > Install update** replaces the old two buttons (Download and verify setup, Run verified setup). Once you confirm, RMPCS:
  - downloads the release's setup and checks it against the release's published SHA-256 list (a mismatch is deleted and never run);
  - closes, and setup installs the update with your current desktop and Start Menu choices, skipping its welcome and options pages;
  - opens again and shows "Updated from" the old version.
- If the update can't finish, setup stays open with the error and a Retry button, and RMPCS says so the next time it opens.
- Updating to v1.0.3 from v1.0.2 or earlier still opens the full setup wizard once, because those versions start setup the old way. Updates from v1.0.3 onwards are one step.
- The GitHub updates section no longer says releases are previews.
