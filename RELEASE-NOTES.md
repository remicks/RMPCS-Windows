RMPCS v1.0.6 - Release workflow fix

- No app changes. Same features and files as v1.0.5, rebuilt and republished as v1.0.6.
- The release workflow now checks first whether the version in release-version.txt is already published. A duplicate run (for example a manual run followed by the push of the same version bump) now skips the build, publish and Discord announcement with a notice and finishes successfully, instead of failing at the publish step.
- The publish step keeps its existing guard against replacing an already published release.

See DEVELOPMENT-CHECKS-1.0.6.md for scope and validation.
