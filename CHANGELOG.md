# Changes

## 2.3.6 - Identify displays and panel scaling

- Identify keeps Manage displays open while it shows screen numbers for three seconds. Select Identify again to restart the timer.
- The panel and display numbers use the scale of each monitor. The panel redraws when Windows changes the scale and fits smaller work areas.

## 2.3.5 - Display brightness

- Rescan active displays, show unavailable controls and retry slow responses after a display change.
- Sync adjustable screens on demand. Enabling sync leaves brightness unchanged.
- Optionally dim independent external displays when hardware brightness is unavailable. Clear dimming from the panel. Session changes remove active layers.

## 2.3.4 - Microsoft Store taskbar reliability

- Load the verified taskbar component from the package's local cache. Keep the tray accessible while Explorer applies a style.

## 2.3.3 build 4 - Taskbar style at sign-in

- Save the selected taskbar style when Windows confirms shutdown or sign-out. Resume monitoring if shutdown is cancelled.
- Wait up to 30 tray checks for Explorer to become available at startup. Keep recovery protections after crashes and Explorer version changes.

## 2.3.3 build 3 - Display controls

- Identify connected displays, choose the main screen and select supported refresh rates for independent active displays.
- Match brightness controls to active displays, including external-only setups.
- Preserve existing screen positions when extending the desktop. Restore the original main display after an off/on undo unless another was explicitly selected.
- Detect mirror changes and cancel stale confirmations when the connected displays change.
- Add repeatable display regression and stress tests with `./tests/Test.ps1 -Stress`.

## 2.3.3 build 2 - Update notifications

- Add channel-specific daily checks, a manual check, a 24-hour reminder, opt-out and a one-time upgrade notice. Installation remains user-controlled.

## 2.3.3 - Taskbar recovery and shared MSIX source

- Pause styles after a detected Explorer restart, version change, unexpected exit or failed style operation.
- Restore the default appearance on exit and resume a custom style only after a clean shutdown on the same Explorer version.
- Include the MSIX build, privacy disclosure and isolated style tests. Desktop users upgrading from 2.3.2 should select their preferred style again.

## 2.3.2 — First public release candidate

- Switch Gaming, Creator and Everyday profiles from the tray or custom global shortcuts.
- Adjust supported laptop and external displays independently. Extra displays scroll.
- Set panel appearance, taskbar appearance, auto-hide and sign-in behavior.
- Use the Pulse icon and separate indicators for power connection and active charging.
- Reduce idle memory by closing the panel process after a short grace period.

### Packaging changes since the private 2.3.1 build

- Pin and verify the upstream ZIP and DLL. The public repository contains no prebuilt executable or DLL.
- Preserve preferences on upgrade, clean staged files after a successful rollback and limit the running-process check to the installed path.
- Use fixed preview data and reduce the details written to failure logs.
- Add offline tests, release instructions, dependency notices and a Windows CI workflow.

### Limitations

Windows 11 x64 only. Monitor compatibility depends on hardware. Custom taskbar styling depends on Explorer internals. Setup and the tray executable are unsigned. See the [guide](docs/guide.md).
