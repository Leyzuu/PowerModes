# Power Modes desktop releases

This procedure applies to GitHub downloads only. It does not publish a release or submit a Microsoft Store package.

## Review and build

1. Review the commit on main, including installer changes, taskbar integration, [dependency hashes](../THIRD-PARTY.md), build scripts and workflow pins. Confirm that the version and [privacy notice](../PRIVACY.md) match the code. Start with a fresh checkout and empty output directory.
2. Run the following commands from the repository root in Windows PowerShell 5.1. Stop on any error.

```powershell
.\Build.ps1
.\tests\Test.ps1
.\tests\Release.ps1
```

3. Check the Windows job and provenance job for that commit. Download the unsigned candidate within 14 days. In its extracted directory compare the installer SHA-256 with SHA256SUMS.txt and verify the attestation using [SECURITY.md](../SECURITY.md). Check the verified commit against the reviewed commit. Never execute an unverified download.
4. For an unsigned release, use the exact verified CI bytes and clearly disclose the missing Windows signature. Rebuilding locally can produce different bytes.

## Prepare for signing

Review the [SignPath Foundation terms](https://signpath.org/terms) and [application](https://signpath.org/apply) before applying. The owner should confirm eligibility, MFA, release approvers and access controls. Provide the [source](https://github.com/Leyzuu/PowerModes), [license](../LICENSE), [releases](https://github.com/Leyzuu/PowerModes/releases), privacy notice and signing policy. Disclose the bundled ExplorerTAP and its interaction with Explorer. Keep personal details and signing credentials out of source control. Add provider attribution only after approval.

## Signed release path

Use a trusted build environment approved by the signing provider. Require the owner to approve the reviewed commit and both signing operations. Obtain the expected SHA-256 fingerprint of the DER signing certificate independently through the approved provider. Do not derive the expected fingerprint from the file being checked.

1. In a fresh checkout run `.\Build.ps1 -Stage App`. Have the provider Authenticode-sign and timestamp the resulting `out\PowerTray.exe`. Place the returned file at the same path.
2. Run the following to verify the inner signature and package the signed app.

```powershell
$pin = Read-Host 'Approved certificate SHA-256 in 64 hexadecimal digits'
.\Build.ps1 -Offline -Stage Installer -SignerSha256 $pin
```

3. Have the provider sign and timestamp `out\PowerModes-Setup-x64.exe` with the same approved certificate. Place the signed result at the same path. Run these checks in a fresh Windows PowerShell session with the same approved fingerprint.

```powershell
$pin = Read-Host 'Approved certificate SHA-256 in 64 hexadecimal digits'
.\tools\CheckRelease.ps1 -Mode Signed -SignerSha256 $pin
.\tests\Test.ps1
Get-FileHash .\out\PowerModes-Setup-x64.exe -Algorithm SHA256
```

4. Test install, update and uninstall as a standard user on a clean Windows machine. Confirm that the installed PowerTray signature matches. Regenerate the checksum for the final installer. The current workflow attests only unsigned candidates. Before claiming provenance for signed files, attest the final bytes in the trusted signing workflow and verify them independently.

## Publish deliberately

Use a new tag tied to the reviewed commit. Include the corresponding source, license, third-party notices, checksum, signing status and any verified provenance instructions. Never silently replace an existing release. Recheck the downloaded bytes. If Windows reports a detection, pause distribution, investigate the exact file and use [Microsoft's submission portal](https://www.microsoft.com/en-us/wdsi/filesubmission) for a confirmed false positive. Never instruct users to disable protection.
