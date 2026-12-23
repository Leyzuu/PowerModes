# Power Modes for Windows | Privacy

Brightness.software and Brightness.sync hold optional local preferences. Active dimming levels and target paths are exchanged locally between the tray and panel for the session. Software dimming uses a transparent overlay. It does not read or record screen content.

Power Modes saves recent extended layouts in Extended.layout on this device. The file contains display identifiers, positions, resolutions and refresh rates. Display changes can persist in Windows after the app closes. Layout data is not sent to the developer.

The Microsoft Store edition runs on your device. Power Modes has no accounts, advertising, analytics or network service. Update checks use the Microsoft Store service on demand and once daily while running. You can disable daily app checks under Settings > Check for updates. The app stores check time, version and opt-out preference locally. Windows and Microsoft Store manage installation, signing and updates independently.

The app reads power settings, battery status, display identifiers, brightness, CPU and memory usage, a system thermal zone and taskbar auto-hide state. Windows registers your selected keyboard shortcuts. The shortcut editor reads key combinations during assignment. The app does not log general typing.

Choosing a custom taskbar style enables a bundled TranslucentTB component that runs inside Windows Explorer. Power Modes checks the bundled file and its copy in the app's private LocalCache against the expected SHA-256 digest before use. Dynamic mode checks window visibility, classes, process IDs and monitor assignments locally. Selecting Windows restores the default appearance. Styles may pause after Explorer restarts or updates.

Taskbar session state, Explorer file version, panel preferences, shortcuts, backups and diagnostic text files are stored in the package's LocalState folder for your Windows account. Diagnostics can include timestamps, Explorer process IDs, taskbar window handles, selected effects, assigned shortcuts, mode names and error codes. Review them before sharing. Windows manages the optional sign-in task. Changes to brightness, power mode and taskbar auto-hide can remain after exit or uninstall.

Contact the maintainer through https://github.com/Leyzuu/PowerModes/issues without including personal information.
