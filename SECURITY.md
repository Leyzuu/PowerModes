# Security

Report security concerns through **Security → Report a vulnerability** if available. If private reporting is unavailable, open an issue requesting a private contact channel without posting technical details. Do not include passwords, exploit code, logs or identifiable screenshots in public issues. Please include the affected version, Windows build, impact and minimal steps in a private report. Fixes target the latest release.

## Code signing policy

The GitHub desktop installer and PowerTray in v2.3.3-build.4 are unsigned. No signing provider has approved this project yet. A signature on the bundled ExplorerTAP library covers that library alone. See [Privacy](PRIVACY.md) for update checks and local data.

The repository owner [Leyzuu](https://github.com/Leyzuu) maintains the code, reviews external contributions and is responsible for approving desktop releases. Release approval must cover the exact commit, the dependency pins and the final installer. Never sign files supplied through an issue or an untrusted fork.

For a release advertising GitHub build provenance, use GitHub CLI in the download directory:

```powershell
gh attestation verify .\PowerModes-Setup-x64.exe --repo Leyzuu/PowerModes --signer-workflow Leyzuu/PowerModes/.github/workflows/build.yml --source-ref refs/heads/main
Get-AuthenticodeSignature .\PowerModes-Setup-x64.exe | Format-List Status,SignerCertificate,TimeStamperCertificate
```

Compare the verified source commit with the release. If verification fails or the release claims a signature that is missing or unexpected, stop and report the discrepancy. GitHub provenance identifies a build workflow. It cannot establish a Windows publisher identity or guarantee that a file is safe. Older releases have no retroactive attestations.

See [Desktop release procedure](docs/desktop-release.md) for required build checks and signing order.

## Trust boundaries

- Use a standard user account. The installer writes to the current user's local application directory and creates a Start menu shortcut. Sign-in is opt-in. Neither the app nor the installer is code-signed.
- The optional custom taskbar styles load ExplorerTAP into Windows Explorer. Before activation the app checks the taskbar owner, expected Explorer path and the component's pinned SHA-256. A fresh install defaults to Windows styling. Choose **Windows** on the Taskbar tab to restore standard styling. A signed component does not confer a signature on the rest of the app.
- The first source build uses the network to fetch the official portable release if the DLL is absent. [Dependency pins](THIRD-PARTY.md) are part of the reviewed source. Never substitute a DLL from another distribution.
- The tray uses local session objects for coordination. Run builds only from folders you trust. The app is not designed to protect against malicious software running as the same Windows user.
- Verify release hashes before installation. Checksums detect mismatches but do not independently authenticate a publisher. No independent audit or certification is claimed.

See [Privacy](PRIVACY.md) for the local diagnostic files.
