# RMPCS project instructions

- Unless the user explicitly requests otherwise, release updates change only the third version component: `0.14.9` -> `0.14.10` -> `0.14.11`. Do not increment the first or second component automatically.
- Keep maintenance conservative, reviewable and opt-in. Do not launch arbitrary registry commands or third-party uninstallers from the administrator session.

## Local coding assistant

- Use the user's local LLM only when the current prompt ends with +local. Without +local, do not offload anything or prompt to launch it. This replaces earlier automatic local-model checks.
- With +local, offload as much suitable work as efficient without sacrificing quality, and review its output. If unavailable, ask the user to launch it.
- Discover the current loopback endpoint from RustyLlama's connection file; do not assume a fixed port or use the historical launcher configuration. Keep credentials private and never copy them into this repository.
