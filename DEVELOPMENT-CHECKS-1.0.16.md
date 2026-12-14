# Development checks for 1.0.16

- Isolated Release development build: zero warnings and errors. 1,472 core checks, 13 never-shown WPF checks, and local synthetic guarded-palette and held-file hash checks passed.
- Space Grotesk Regular, Bold and OFL match their pinned family-library source blobs. The catalog test preserves the existing default and checks that the new font is allowlisted.
- CI runs the unified Settings fixture without showing its window. No live update execution, installer, startup registration, protected cache or desktop focus was exercised locally.
