# Third-party software

Power Modes includes the unmodified **ExplorerTAP.dll** from [TranslucentTB 2026.4](https://github.com/TranslucentTB/TranslucentTB/releases/tag/2026.4), copyright Charles Milette and TranslucentTB contributors. License [GNU GPL version 3](LICENSE). Power Modes is an independent project.

The signed component is used only for custom taskbar styles. It runs inside Windows Explorer. The Power Modes tray and installer have separate builds and are unsigned. A fresh installation defaults to Windows styling.

- [Full source and build files at commit 05bbdf57c8a185bfbb44e5f11457e45365994e82](https://github.com/TranslucentTB/TranslucentTB/tree/05bbdf57c8a185bfbb44e5f11457e45365994e82)
- [Download upstream source ZIP](https://codeload.github.com/TranslucentTB/TranslucentTB/zip/05bbdf57c8a185bfbb44e5f11457e45365994e82)
- [Official portable x64 ZIP](https://github.com/TranslucentTB/TranslucentTB/releases/download/2026.4/TranslucentTB-portable-x64.zip)

The Power Modes release provides both source archives next to the installer. Keep them available together when mirroring the release. The upstream project includes the ExplorerTAP Visual C++ project and solution. Rebuilding upstream will not reproduce the publisher's digital signature. Power Modes builds use the signed upstream DLL.

| Input | SHA-256 |
| --- | --- |
| Portable x64 ZIP | 7c0007cc1a1a1f6a3124fee3551fc3653a301d3162aeba78ed9ecf4cdd16aea3 |
| ExplorerTAP.dll | ee4051d9e1805dc9b940caa77816423f9cba31a9f9b5ea51db840405d365d19c |

For offline builds, download the official ZIP on another computer. Run `./tools/Restore.ps1 -Archive 'D:\Downloads\TranslucentTB-portable-x64.zip'` in PowerShell with your file path. Then run `./Build.ps1 -Offline`. The restore step checks both hashes and extracts only the DLL.
