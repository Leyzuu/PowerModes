<p align="center"><img src="assets/Pulse128.png" alt="Power Modes icon" width="84"></p>

<h1 align="center">Power Modes</h1>
<p align="center"><strong>Less clicking. More control.</strong><br>Power profiles, display brightness and taskbar controls in one Windows 11 tray panel.</p>
<p align="center">Windows 11 x64 &nbsp; · &nbsp; C# / .NET Framework &nbsp; · &nbsp; GPL-3.0-only</p>

![Power Modes showing the power presets, two display sliders and taskbar settings](docs/images/overview.png)

## Install

**[Code signing policy](SECURITY.md#code-signing-policy)** · [Privacy](PRIVACY.md)

1. Open **Releases** on the repository page. Download **PowerModes-Setup-x64.exe** and **SHA256SUMS.txt** from the same release.
2. Check the installer hash with `Get-FileHash .\PowerModes-Setup-x64.exe -Algorithm SHA256`. Compare every digit with the manifest. Stop if the hash differs. Desktop build 2.3.3 build 4 is unsigned. For future releases with a GitHub provenance attestation, follow the verification steps in the code signing policy.
3. Close any running copy using **… → Exit tray**. Run setup as a regular user. **Start at sign-in** is optional.
4. Click the Pulse icon in the notification area. Check hidden icons if needed. Click again or press Esc to dismiss.

Updates preserve panel and shortcut preferences. When upgrading the desktop app from 2.3.2, select your taskbar style again once. Open **Leyzu Power Modes** from Start to launch it again. The first launch uses the standard Windows taskbar.

## Desktop and Store builds

Both builds share the same taskbar recovery logic. A detected Explorer restart, version change, unclean exit or style failure pauses custom styling until you choose a style again. The Store build keeps separate preferences and uses Windows Startup apps. See the [MSIX build guide](store/README.md). Run one edition at a time.

## Updates

Open **Settings > Check for updates** to see what changed, check again or turn daily checks off. The tray requests a Windows notification when an update is found. The desktop app checks the latest 20 public GitHub releases, including pre-releases, and opens the matching release page for manual installation. The packaged app checks Microsoft Store and opens its product page. **Remind me later** defers background checks for 24 hours. Windows notification settings and Store update schedules still apply.

## Pick a profile

| Profile | Plugged in | On battery | Default shortcut |
| --- | --- | --- | --- |
| Gaming | Best performance | Best performance | Ctrl + Alt + Shift + 1 |
| Creator | Best performance | Balanced | Ctrl + Alt + Shift + 2 |
| Everyday | Balanced | Best power efficiency | Ctrl + Alt + Shift + 3 |

Press **Ctrl + Alt + Shift + Space** to toggle the panel. In **… → Keyboard shortcuts → Customize keys**, select an action and press a new combination. Esc cancels. You can reset the defaults or disable all shortcuts.

These presets change Windows power modes. They do not overclock your hardware. Gaming on battery may reduce runtime. Windows, firmware or administrator policies may restrict changes.

## See it in action

<p align="center"><img src="docs/images/demo.gif" width="410" alt="Demo of profile selection, brightness adjustment and switching to the taskbar tab"></p>

The demo uses rendered UI and sample readings. The footer shows system usage and a Windows thermal zone, which may differ from CPU temperature.

- **Brightness** controls the built-in panel through WMI and compatible external monitors through DDC/CI. Scroll for additional displays. Enable DDC/CI in the monitor menu if needed. Some docks, cables and panels do not support it.
- **Project → Manage displays** lets you identify screens, enable or disable them, choose a main screen and select supported refresh rates. Use Extend to adjust rates independently. Select **Keep** within 15 seconds to confirm. If the connected displays change during confirmation, review the new layout before applying again.
- **Taskbar** offers Dynamic, Clear, Acrylic (tinted blur), Blur and Windows. Auto-hide changes the Windows setting. Custom styles use [ExplorerTAP](THIRD-PARTY.md) inside Explorer. Avoid running another taskbar styling tool at the same time.
- **Appearance** offers System, Light, Dark, Transparent and Blur. Windows accessibility settings can limit effects. The custom-drawn panel supports keyboard navigation but has limited screen-reader support.

[Four displays](docs/images/displays.png) · [Settings](docs/images/settings.png) · [Shortcut editor](docs/images/shortcuts.png) · [Troubleshooting](docs/guide.md)

## Build locally

Use Windows 11 x64 with the built-in .NET Framework 4.x compiler and 64-bit Windows PowerShell 5.1 or PowerShell 7. From a checkout, run

```powershell
.\Build.ps1
.\tests\Test.ps1
```

The first build downloads the official TranslucentTB 2026.4 x64 ZIP from GitHub. Both archive and DLL hashes are checked. [Offline build instructions](THIRD-PARTY.md) are available. No NuGet restore is needed. Outputs are in `out\`. Run `out\PowerTray.exe show` to try the local build after exiting any installed copy. Testing a local build with live controls changes real Windows settings.

## Remove

1. Select **Taskbar → Windows**, set auto-hide as desired, turn off **Start at sign-in**, then choose **Exit tray**.
2. Remove the **Leyzu Power Modes** shortcut from your Start menu. Back up any files you want to keep before removing the application folder at `%LOCALAPPDATA%\LeyzuPowerModes`.
3. If Explorer is holding the taskbar component, sign out and back in before retrying. Power and brightness settings remain at their last values.

## Project

[Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [Changes](CHANGELOG.md) · [Third-party notices](THIRD-PARTY.md)

Power Modes is distributed under the [GNU General Public License version 3](LICENSE), without warranty. ExplorerTAP is by Charles Milette and TranslucentTB contributors.
