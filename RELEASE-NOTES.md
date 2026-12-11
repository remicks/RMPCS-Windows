RMPCS v1.0.9 - Signed updates

- **Signed update checksums.** Every release's checksum list (SHA256SUMS.txt) is now signed with an RMPCS release key that's kept offline on the maintainer's PC and is never stored on GitHub. The signature is published next to it as SHA256SUMS.txt.sig.
- **Install update checks the signature first.** Before downloading the setup, RMPCS checks the signature with the public key built into the app. If a release isn't signed, or its signature doesn't match, Install update won't download or run anything, and Settings says so.
- **Why it matters.** Before, the in-app updater trusted whatever checksum list was published with the release. Now, even someone who took over the GitHub account or the release workflow couldn't push a fake update through RMPCS.
- **What hasn't changed.** RMPCS's programs still aren't code-signed, so Windows still shows "Unknown publisher" when you install or open RMPCS.
- **Updating to 1.0.9** works the same as before. From 1.0.9 on, Install update only accepts signed releases.
