# Power Modes for Microsoft Store

Build from the repository root on Windows 11 x64 with .NET Framework 4.8 and the Windows SDK x64 MakeAppx folder intact. Use an SDK developer shell or pass -MakeAppx with the full path to makeappx.exe. Run `tools\Restore.ps1` once to obtain the pinned ExplorerTAP dependency, or use the verified local copy in vendor. See THIRD-PARTY.md for attribution, provenance and distribution obligations.

```powershell
.\store\Build.ps1
.\store\TestStyles.ps1
powershell.exe -NoProfile -File .\store\Check.ps1 -ExtractedFolder '<verified payload directory printed by Build.ps1>'
```

The preview uses a **temporary identity**. It is unsigned. Do not publish it or add trust for it. MakeAppx validates the package and the build compares extracted files with the originals. Check.ps1 reads the live auto-hide state and AC/DC power modes and renders five screens with sample values. Run it only against your own extracted build. It does not install the package or test Windows activation. TestStyles.ps1 builds an isolated copy with a recording service replacing the Explorer connection. It reads actual taskbar handles and simulates style operations, faults and restarts. It does not test native rendering or packaged DLL loading.

## Prepare a submission

For the 2.3.4 taskbar fix, test on a fresh Explorer session without starting another taskbar utility or the desktop edition first. A service left in Explorer by an earlier test can conceal a Store-only failure. Check that the package LocalCache contains the pinned taskbar component only after choosing a custom style. The Store tray uses a single background STA for the service. Keep that worker for the lifetime of the tray, including across panel closes and Windows resets. Run three cycles through Clear, Acrylic, Blur, Dynamic and Windows, then repeat across complete tray restarts. Check the taskbar visually and verify that the panel reopens during a slow connection. The isolated test simulates timeouts and does not replace testing an installed package.

Reserve a name in Partner Center. Copy the exact three public identity fields from Product identity. Supply the reserved display name too. For a later submission increment the manifest version and leave the last component at zero.

```powershell
.\store\Build.ps1 -IdentityName '<Package/Identity/Name>' -Publisher '<Package/Identity/Publisher>' -PublisherDisplayName '<Package/Properties/PublisherDisplayName>' -DisplayName 'Power Modes'
```

Upload only the matching package after testing. Publish store/PRIVACY.md at a stable public URL and make the matching GPL-3.0 source including build scripts available alongside the release. Check that the public source contains this edition before release.

**Suggested full-trust justification**

Power Modes is a Windows Forms desktop utility. It uses the Windows notification area, global hotkeys, power profile APIs, WMI and DDC/CI to control supported displays. A second process draws the panel on demand. The optional Windows startup task launches the tray without opening the panel. The app runs as the current user and requires no administrator elevation. The default Windows style does not load the optional taskbar styling component. Selecting Dynamic, Clear, Acrylic or Blur opts into using the bundled TranslucentTB ExplorerTAP.dll inside Windows Explorer to change taskbar backgrounds and borders. Acrylic uses tinted blur. Dynamic checks visible windows per monitor. This integration depends on Windows shell internals and may be incompatible with Windows updates. Windows mode and normal exit request restoration. The component also registers restoration on process death. A detected shell restart, abnormal session, different Explorer file version or application error pauses automatic styling until the user selects a style. Auto-hide is a separate Windows preference and persists.

## Packaged acceptance tests still required

Use an isolated Windows 11 test machine with a properly signed test copy or a private Store flight. Exit any desktop copy first. Both editions share a single-instance signal and global shortcuts. Settings are separate.

1. Launch from Start twice. Confirm one tray icon and one panel. Close the panel and reopen with the shortcut.
2. Change a shortcut and panel appearance. Exit and relaunch. Confirm persistence in package LocalState. Confirm no writes to the install directory.
3. Confirm Windows is the initial style. Verify the delivered DLL still matches the pinned hash after signing. If it differs, stop and investigate signing before release. Test Clear, Acrylic, Blur and Dynamic on each monitor, then Windows reset. Check restoration on exit, relaunch, abnormal exit and shell restart. Confirm the app pauses after errors without repeated attempts. Toggle auto-hide on and off on a test machine with multiple displays. Restore the original state. Check placement and Explorer restart.
4. Test brightness on a laptop and a DDC/CI monitor. Change each power profile on AC and battery, verify in Windows and restore the original settings.
5. Check that startup defaults to off. Enable it in Windows Startup apps, sign out and back in, verify one tray icon with the panel hidden, then disable it again.
6. Test update, uninstall and clean reinstall. Run the Windows App Certification Kit and review Partner Center validation before public distribution.

The desktop build still uses the root Build.ps1. Panel appearance choices are available in both builds. Both builds expose taskbar styles. Both builds use the same conservative recovery behavior with independent session files.
