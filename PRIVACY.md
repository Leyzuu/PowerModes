# Privacy

Brightness.software and Brightness.sync hold optional local preferences. Active dimming levels and target paths are exchanged locally between the tray and panel for the session. Software dimming uses a transparent overlay. It does not read or record screen content.

Desktop update requests are handled by GitHub under the [GitHub General Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

Power Modes saves recent extended layouts in Extended.layout on this device. The file contains display identifiers, positions, resolutions and refresh rates. Display changes can persist in Windows after the app closes. Layout data is not sent to the developer.

Power Modes runs locally. The app and installer contain no analytics, advertising, automatic update service or account sign-in. The desktop app checks the public GitHub Releases API once per day while running and when requested. GitHub receives the network request, IP address and Power Modes version. No settings or hardware readings are sent. Disable daily checks in Settings > Check for updates. Update now opens the official release page in your browser. Building from source may contact GitHub for the pinned TranslucentTB dependency. Windows can independently check signatures and downloaded files.

The tray registers configured shortcuts with Windows. It does not record a stream of keystrokes. The editor reads combinations while you assign them. The panel reads Windows power settings, display identifiers, brightness, system CPU and memory usage, battery status and a reported thermal zone. Dynamic taskbar styling checks window handles, classes, visibility and monitor positions.

Settings are plain local files under `%LOCALAPPDATA%\LeyzuPowerModes`. These include `Panel.appearance`, `Panel.tab`, `Shortcuts.enabled`, `Shortcuts.keys` and `Taskbar.session`. UpdateCheck.utc, Updates.version and Updates.off store check time, version and opt-out status. The session file records taskbar state and the Explorer version for recovery. A previous value may remain in a .bak file. Sign-in uses a per-user Startup shortcut. Brightness, auto-hide and power mode changes can persist in Windows or the display after exit.

The same directory may contain PowerTray-status.txt, Taskbar-status.txt and Shortcuts-status.txt. They may show timestamps, process or window IDs, selected styles, shortcut combinations, mode names and error codes. Review them and redact identifying information before sharing. The built-in preview uses sample values. Removing the application folder removes its local settings and diagnostics.
