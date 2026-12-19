# Release process

Prepare on Windows x64 from a clean checkout. Update assembly versions, setup label, status strings and changelog together. Review installer file names and third-party notices. Run the manual checklist in [guide.md](guide.md).

1. Run `./Build.ps1` and `./tests/Test.ps1`. Keep the exact tested installer. The framework compiler does not guarantee byte-identical builds.
2. Make a source ZIP from the release commit with `git archive --format=zip --prefix=PowerModes-2.3.3-build.3/ -o ../PowerModes-2.3.3-build.3-source.zip HEAD`.
3. Download the [matching TranslucentTB source](../THIRD-PARTY.md). Keep this archive available alongside the installer and Power Modes source. Check for ExplorerTAP/ExplorerTAP.vcxproj and LICENSE.md.
4. If signing, sign before computing final hashes, verify signatures, then retest that exact installer. Update the unsigned notice only when appropriate.
5. Generate SHA256SUMS.txt for the installer and both archives. Verify the source ZIP in another directory, including the pinned dependency restore.
6. Review the repository owner, license, public issue settings and private vulnerability reporting. The image [social.png](images/social.png) is intended for the repository social preview.
7. After approval, push the reviewed commit, check CI and create a matching version tag. Create a draft release and attach the three files and checksum manifest. Set prerelease status until live hardware validation is complete. Confirm the public download links and source availability.

The included CI performs build and test only. It never publishes a release.
