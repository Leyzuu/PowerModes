<h1 align="center">Power Modes</h1>
<p align="center"><a href="https://leyzuu.github.io/PowerModes/">Official website and interactive demo</a> · <a href="https://leyzuu.github.io/PowerModes/#guides">Windows 11 guides</a></p>

![Power Modes on Windows 11 with the power and taskbar panels side by side](docs/images/power-modes.png)

<p align="center">
  <a href="https://github.com/Leyzuu/PowerModes/releases/tag/v2.3.6"><img src="docs/images/download.png" width="252" alt="Download for Windows — Windows 11 · x64 · Free"></a>
  <a href="https://apps.microsoft.com/detail/9NJZ099HBR0C"><img src="docs/images/store.png" width="252" alt="Microsoft Store status"></a>
</p>
<p align="center"><strong>Desktop preview 2.3.6</strong> · GPL-3.0-only</p>

Switch from a plugged-in gaming setup to a battery-saving profile, dim an external display or extend your desktop without leaving the notification area. Click the Power Modes icon or press **Ctrl + Alt + Shift + Space**.

**New in 2.3.6** · Identify shows screen numbers for three seconds while the panel stays open. The panel now renders at the Windows scale for each monitor. [Release history](CHANGELOG.md)

[Install](#install-on-windows-11) · [Display controls](#display-controls) · [Memory use](#memory-use) · [Privacy](PRIVACY.md) · [Code signing policy](SECURITY.md#code-signing-policy) · [Roadmap](#roadmap)

## Take a tour

<table>
<tr>
<td width="49%" align="center"><img src="docs/images/demo.gif" width="365" alt="Switching power profiles, adjusting brightness and opening the taskbar tab"></td>
<td width="51%" align="center"><img src="docs/images/display-tour.gif" width="365" alt="Project, three connected displays and refresh rate selection in Build 4"></td>
</tr>
<tr><td align="center"><strong>Power, brightness and taskbar</strong></td><td align="center"><strong>Project and manage displays</strong></td></tr>
</table>

The demos use rendered app previews with sample readings. The display tour uses Build 4's offline preview screens. The thermal zone reported by Windows can differ from CPU temperature.

## Install on Windows 11

**This preview is unsigned.** Download it only from the [official GitHub release](https://github.com/Leyzuu/PowerModes/releases/tag/v2.3.6). [Security and signing](SECURITY.md)

1. Under **Assets**, download **PowerModes-Setup-x64.exe**. This is the only file you need to install Power Modes.
2. If upgrading, choose **… → Exit tray** first. Run the installer as a regular user. Leave **Open Power Modes after setup** checked to launch immediately. Enable **Start at sign-in** if you want it to start with Windows.
3. Look for the icon beside the clock or under **Show hidden icons**. Click once to open the panel and again to close it. You can also launch **Leyzu Power Modes** from Start.

<details>
<summary>Advanced — Verify download integrity with SHA-256 (optional)</summary>

Before running the installer, download **SHA256SUMS.txt** from the same release. Open PowerShell in the folder containing the installer and run

```powershell
Get-FileHash .\PowerModes-Setup-x64.exe -Algorithm SHA256
```

Compare the full hash with the entry for **PowerModes-Setup-x64.exe** in **SHA256SUMS.txt**. **If they differ, do not run the installer.** A matching hash confirms that the file matches the checksum, but it cannot verify the publisher's identity.

</details>

Upgrades preserve panel and shortcut preferences. If an earlier version lost your taskbar style, choose it once more after upgrading. A fresh install starts with the Windows taskbar style.

### Microsoft Store

[Get Power Modes on the Microsoft Store](https://apps.microsoft.com/detail/9NJZ099HBR0C). Store updates roll out separately from the GitHub preview. The [packaged edition](store/README.md) has separate preferences and uses Windows Startup apps. Run one edition at a time.

## Power profiles

| Profile | Plugged in | On battery | Default shortcut |
| --- | --- | --- | --- |
| Gaming | Best performance | Best performance | Ctrl + Alt + Shift + 1 |
| Creator | Best performance | Balanced | Ctrl + Alt + Shift + 2 |
| Everyday | Balanced | Best power efficiency | Ctrl + Alt + Shift + 3 |

Open **… → Keyboard shortcuts → Customize keys** to record a different combination. Press **Esc** to cancel. You can restore defaults or disable shortcuts. [Shortcut editor](docs/images/shortcuts.png)

The presets use Windows power modes. Gaming on battery can reduce runtime. Firmware and administrator policies may restrict changes.

## Display controls

| Project | Manage displays | Refresh rate |
| :---: | :---: | :---: |
| ![PC screen only, Duplicate, Extend and Second screen only](docs/images/DarkProject.png) | ![Three displays with individual controls](docs/images/DarkManage3.png) | ![Supported refresh rates for a selected display](docs/images/DarkRates.png) |

- **Brightness** shows active displays. The laptop panel uses WMI. Supported external monitors use DDC/CI. Enable it in the monitor menu if needed. Some cables, docks and monitors do not support brightness commands. [Four-display preview](docs/images/displays.png)
- **Rescan** checks hardware again after docking or waking. A display can be detected even if brightness is unavailable. Allow a few seconds for retries.
- **Sync all displays** appears with multiple screens. Turning it on leaves current levels alone. Move the shared slider to set the same percentage on adjustable displays. Equal percentages can look different on different monitors.
- **Settings → Software dimming** is off by default. On an independent external display without working hardware controls, use its slider to darken the picture. The backlight stays unchanged. At 100% the layer disappears. At 0% opacity is capped at 80%. Click **Clear** to remove all layers and recheck hardware. Changing displays, sleep or exiting the tray clears dimming. The toggle persists.
- Mirrored desktops cannot be dimmed independently. Check HDR, screen sharing and exclusive fullscreen apps separately, since overlays may appear in captures or be bypassed by other content.
- **Project** switches layouts. Choose **Extend** for independent refresh rates. Power Modes tries to keep existing screen positions when extending your desktop.
- **Manage displays** lets you identify screens, enable or disable them, set the main display and choose a supported refresh rate. Select **Keep** within 15 seconds to confirm. If you connect or remove a display during confirmation, review the layout again.

## Taskbar and appearance

Choose **Dynamic**, **Clear**, **Acrylic**, **Blur** or **Windows**. Auto-hide changes the Windows setting. Custom styles use the bundled [ExplorerTAP library](THIRD-PARTY.md) inside Windows Explorer. Close other taskbar styling tools before enabling a custom style.

If Explorer restarts, its version changes or a previous session ends unexpectedly, Power Modes can pause custom styling for recovery. Choose a style again when the desktop is stable.

The panel supports System, Light, Dark, Transparent and Blur. Windows accessibility preferences can limit visual effects. Keyboard navigation is available, with limited screen-reader support. [Settings preview](docs/images/settings.png) · [Troubleshooting](docs/guide.md)

## Memory use

| Desktop 2.3.3 Build 3 on one laptop | Processes | Median combined working set |
| --- | ---: | ---: |
| Tray only | 1 | 28.5 MiB |
| Panel visible | 2 | 74.1 MiB |

Each row uses five samples taken about 350 ms apart on the same machine. The resident tray and temporary panel run in separate processes. Summing working sets can count shared pages twice. These readings describe **Build 3** on one setup. Build 4 memory usage has yet to be measured.

To compare on your PC, run the command below with the panel closed, then again with it open. Wait for the panel process to exit before taking an idle reading.

```powershell
[math]::Round((Get-Process PowerTray | Measure-Object WorkingSet64 -Sum).Sum / 1MB, 1)
```

## Privacy and updates

Settings and display layouts stay on the device. The desktop app checks GitHub Releases daily while running. GitHub receives your IP address and app version. Disable automatic checks in **Settings → Check for updates**. [Privacy details](PRIVACY.md)

The desktop app considers the latest 20 public releases, including previews. Update notifications open the corresponding release for manual installation. **Remind me later** defers checks for 24 hours. The packaged app uses Microsoft Store updates.

## Roadmap

- [x] Manage individual displays and supported refresh rates.
- [x] Restore taskbar styling after a normal shutdown or sign-out.
- [x] Verify installer contents and generate provenance for new main-branch builds.
- [x] Add a Microsoft Store download link and optional software dimming.
- [ ] Obtain desktop code signing approval and verify both signed executables.
- [ ] Repeat memory measurements on the current desktop build.

## Build and test

Use Windows 11 x64, the .NET Framework 4.x compiler and 64-bit Windows PowerShell 5.1. Run these commands from the repository root.

```powershell
.\Build.ps1
.\tests\Test.ps1
.\tests\Release.ps1
```

The first build fetches the official TranslucentTB 2026.4 portable archive if needed and verifies archive and DLL hashes. No NuGet restore is required. [Offline builds](THIRD-PARTY.md) · [Desktop release checks](docs/desktop-release.md) · [GitHub Actions](https://github.com/Leyzuu/PowerModes/actions/workflows/build.yml)

After closing the installed copy, run `out\PowerTray.exe show` to try a local build. Live controls change real Windows settings. For additional display simulations use `.\tests\Test.ps1 -Stress`.

## Remove the desktop app

1. Select **Taskbar → Windows**, set auto-hide as desired, turn off **Start at sign-in**, then choose **Exit tray**.
2. Remove the **Leyzu Power Modes** Start menu shortcut. Back up settings you want to keep before removing `%LOCALAPPDATA%\LeyzuPowerModes`.
3. If Explorer holds the taskbar library, sign out and back in before retrying. Power, brightness and display settings can remain at their last values.

## Project

[Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Third-party notices](THIRD-PARTY.md) · [License](LICENSE)

Power Modes is distributed under GPL-3.0-only, without warranty. ExplorerTAP is by Charles Milette and TranslucentTB contributors.
