# Security

Report security concerns through **Security → Report a vulnerability** if available. If private reporting is unavailable, open an issue requesting a private contact channel without posting technical details. Do not include passwords, exploit code, logs or identifiable screenshots in public issues. Please include the affected version, Windows build, impact and minimal steps in a private report. Fixes target the latest release.

## Trust boundaries

- Use a standard user account. The installer writes to the current user's local application directory and creates a Start menu shortcut. Sign-in is opt-in. Neither the app nor the installer is code-signed.
- The optional custom taskbar styles load ExplorerTAP into Windows Explorer. Before activation the app checks the taskbar owner, expected Explorer path and the component's pinned SHA-256. A fresh install defaults to Windows styling. Choose **Windows** on the Taskbar tab to restore standard styling. A signed component does not confer a signature on the rest of the app.
- The first source build uses the network to fetch the official portable release if the DLL is absent. [Dependency pins](THIRD-PARTY.md) are part of the reviewed source. Never substitute a DLL from another distribution.
- The tray uses local session objects for coordination. Run builds only from folders you trust. The app is not designed to protect against malicious software running as the same Windows user.
- Verify release hashes before installation. Checksums detect mismatches but do not independently authenticate a publisher. No independent audit or certification is claimed.

See [Privacy](PRIVACY.md) for the local diagnostic files.
