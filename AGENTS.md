# RMPCS project instructions

- Releases are signed offline. Pushing a bumped `release-version.txt` makes the release workflow build a **draft**; then run `./Sign-Release.ps1` on the maintainer's PC. It checks the draft against the pushed commit and its checksums, signs `SHA256SUMS.txt` with the key in `%USERPROFILE%\.release-signing`, uploads `SHA256SUMS.txt.sig` and publishes (which sends the Discord announcement). Never copy the private key into the repository, GitHub secrets, logs or chat, and never replace the key: every installed copy trusts the public key in `RMPCS.Core/UpdateSignature.cs`.
- Unless the user explicitly requests otherwise, release updates change only the third version component: `0.14.9` -> `0.14.10` -> `0.14.11`. Do not increment the first or second component automatically.
- Keep maintenance conservative, reviewable and opt-in. Do not launch arbitrary registry commands from the administrator session.
- Third-party uninstallers and installers, including WinGet updates, must never run with RMPCS's administrator token. They may run only unelevated through the desktop shell, after the user confirms the exact command, one app at a time. If they need administrator rights they request them through their own UAC prompt. Never pass quiet/silent uninstall commands or agreement-accepting flags, never fall back to an elevated launch, and never run them from scheduled or automatic care.

## Local coding assistant

- Use the user's local LLM only when the current prompt ends with +local. Without +local, do not offload anything or prompt to launch it. This replaces earlier automatic local-model checks.
- With +local, offload as much suitable work as efficient without sacrificing quality, and review its output. If unavailable, ask the user to launch it.
- Discover the current loopback endpoint from RustyLlama's connection file; do not assume a fixed port or use the historical launcher configuration. Keep credentials private and never copy them into this repository.
