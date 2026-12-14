# Development checks for 1.0.13

- Release WPF build: zero warnings and errors before the version-only bump.
- Core suite: 1,448 checks, including cancellation during an active estimate, totals matching the ordinary preview, junction exclusion, and a fixed blank issue URL.
- Isolated WPF fixture: 41 feature checks. Exercised the actual draft button with an injected browser callback; no window was shown and no real log, browser, clipboard, or system cleanup was used.
- No in-place installation or upgrade on the maintainer PC.
