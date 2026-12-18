# Using Power Modes

## Common issues

| Symptom | What to check |
| --- | --- |
| No icon after launch | Open the notification area overflow menu. The tray normally starts quietly. Press the configured Panel shortcut. |
| Profile reports Custom | Windows is using a combination outside the three presets. Check the Windows power settings and any OEM management tool. |
| A display is missing or marked Check DDC/CI | Enable DDC/CI in its physical menu. Try a direct cable without a dock or KVM. Reopen the panel. Some displays do not support brightness commands. |
| Brightness responds slowly | External monitors can process commands slowly. Writes are rate limited and the latest value is retained. |
| Taskbar style fails | Select Windows, close other taskbar modifiers and retry. A shell update may break compatibility. Auto-hide follows Windows. |
| A shortcut shows ! | Another application or Windows owns the keys. Select a different combination. Bare letters and F12 are excluded. |
| Two PowerTray processes | The tray and flyout are separate. The flyout normally exits about five seconds after dismissal, after pending brightness writes. |
| Temperature is unavailable | Windows may not expose a thermal zone. This readout should not be used as a CPU safety monitor. |
| Setup asks to close the app | Exit it from Settings and wait for the panel process to end. If Explorer holds a library, sign out and sign back in. |

## Keyboard controls

Use Tab and Shift+Tab to navigate, Enter or Space to activate a control, arrow keys on a brightness slider and Esc to cancel recording or go back. Some assistive technologies cannot identify individual controls on the custom surface.

## Manual testing before a release

Use a test account or a spare device. Record original profile, brightness, startup and taskbar settings and restore them afterward. These checks are separate from the offline tests.

- Start through the menu and at sign-in. Alternate tray clicks and the Panel shortcut during opening, closing and the five-second timeout.
- Check both AC and battery presets against Windows settings. Test a disabled or unavailable power-mode API.
- Test one internal display, an external DDC/CI display, four displays, mixed scale factors and an unsupported adapter. Unplug a monitor while the panel is open.
- Try all five themes with animations off and on. Confirm shortcut conflicts preserve the previous setting.
- Check native taskbar styling first, then optional effects. Test auto-hide and Windows mode restoration. Exit and sign back in.
- Confirm a new installation, upgrade, uninstall and restart on a clean Windows 11 x64 device.
