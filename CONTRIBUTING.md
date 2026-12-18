# Contributing

Start with a focused issue that describes the Windows build, hardware involved and a reproducible result. Redact local paths, usernames, monitor IDs and unrelated windows.

1. Create a topic branch.
2. Run `./Build.ps1` from a Windows x64 checkout, then run `./tests/Test.ps1` in a separate PowerShell process.
3. Make one logical change. Keep the tray lightweight and run blocking monitor I/O away from the UI thread.
4. Add a regression test where possible. For UI changes include light and dark previews using sample values.
5. Describe what you tested and what still needs hardware testing in the pull request.

## Source map

| File | Responsibility |
| --- | --- |
| src/Resident.cs | Tray icon, registered shortcuts, single instance and session mailbox |
| src/PowerTray.cs | Layered window, drawing, interaction, display refresh and settings |
| src/PanelLight.cs | Internal WMI brightness and external DDC/CI control |
| src/LaptopPower.cs | Read and apply AC/DC profiles with rollback |
| src/TaskbarStyles.cs | Optional ExplorerTAP integration |
| src/Preferences.cs | Settings recovery and shortcut encoding |
| src/Setup.cs | Per-user setup, staging, rollback and shortcuts |
| tools/Pulse.cs | Source artwork generator for the icon sizes |

Do not submit compiled binaries, private recordings, screenshots with personal data, signing keys or per-user settings. Contributions are distributed under GPL-3.0-only. Follow [Security](SECURITY.md) for sensitive reports.
