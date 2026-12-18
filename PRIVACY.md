# Privacy

Power Modes runs locally. The app and installer contain no analytics, advertising, automatic update service or account sign-in. Building from source may contact GitHub for the pinned TranslucentTB dependency. Windows can independently check signatures and downloaded files.

The tray registers configured shortcuts with Windows. It does not record a stream of keystrokes. The editor reads combinations while you assign them. The panel reads Windows power settings, display identifiers, brightness, system CPU and memory usage, battery status and a reported thermal zone. Dynamic taskbar styling checks window handles, classes, visibility and monitor positions.

Settings are plain local files under `%LOCALAPPDATA%\LeyzuPowerModes`. These include `Panel.appearance`, `Panel.tab`, `Shortcuts.enabled`, `Shortcuts.keys` and `Taskbar.session`. The session file records taskbar state and the Explorer version for recovery. A previous value may remain in a .bak file. Sign-in uses a per-user Startup shortcut. Brightness, auto-hide and power mode changes can persist in Windows or the display after exit.

The same directory may contain PowerTray-status.txt, Taskbar-status.txt and Shortcuts-status.txt. They may show timestamps, process or window IDs, selected styles, shortcut combinations, mode names and error codes. Review them and redact identifying information before sharing. The built-in preview uses sample values. Removing the application folder removes its local settings and diagnostics.
