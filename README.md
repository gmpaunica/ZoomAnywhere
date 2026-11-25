# ZoomAnywhere

A small Windows desktop magnifier for inspecting PDFs, videos, and other visible content without relying on an app's zoom controls.

**Version 0.1.0 — Windows 11, x64.** Portable; no administrator access, account, or separate .NET installation needed for the release. No network access, telemetry, or screen recording in the app.

## Start

1. Extract **all** of `ZoomAnywhere-0.1.0-win-x64.zip` into a folder. Keep the files together.
2. Open `ZoomAnywhere.exe`.
3. Under **Approved apps**, choose an open browser/PDF reader or browse to its `.exe`. Click **Save changes**, then close settings.
4. Focus that app, point inside it, and hold **Ctrl** while scrolling the mouse wheel.

The first launch approves nothing. Closing settings keeps the app in the tray. Double-click the tray icon or open the executable again to return to settings. Use the tray's **Quit** to stop it completely. Start at sign-in is optional and off initially.

## Controls

| Action | Control |
| --- | --- |
| Zoom in/out | Ctrl + vertical mouse wheel |
| Move around the enlarged view | Move the mouse toward an edge |
| Return to normal | Esc, or the first mouse click |
| Pause/resume | Ctrl + Alt + Z, or the tray menu |
| Change the zoom gesture | Choose Ctrl + Alt + scroll in settings |

Zoom stays active after you release Ctrl. The maximum is 8×; settings can lower it to 2×–8×. This enlarges existing pixels and does not add video/image detail.

This first version is **for inspection**. The click that exits zoom is consumed: click again to operate the app. Ordinary scrolling also exits and consumes that first wheel event. Typing returns to normal before sending the key. Switching apps, opening settings, pausing, session/power changes, display changes, and quitting reset zoom. A helper also attempts recovery if the main process crashes.

All connected displays zoom together. Independent zoom per monitor is not included. Mouse and keyboard are supported; touch, pen, and pinch gestures are not. High-resolution mouse-wheel deltas are supported; touchpad behavior depends on whether its driver supplies wheel events.

## Games and app restrictions

- Only explicitly approved executable paths can start zoom, with both the active window and pointer inside the approved app. Unapproved apps keep their ordinary input behavior.
- The blocked-app list overrides approvals. Known game-install folders under Steam `steamapps/common`, Epic Games, GOG Games, XboxGames, and Riot Games cannot be approved. Executable paths are resolved through filesystem links where accessible.
- This is **not universal game detection or an anti-cheat guarantee**. Games installed elsewhere can be mistakenly approved. Do not approve a game.
- An approved browser can contain a browser game; this desktop-only version cannot tell websites apart. **Pause before playing browser games.**
- Full-screen magnification also enlarges other visible windows behind or beside the approved app. Close or minimize games before zooming; foreground restrictions do not filter screen content.
- Do not run this alongside Windows Magnifier or another magnifier. Ownership checks and crash recovery are conservative best effort because Windows provides no transform ownership token.

The app does not read game memory, inject into games, or hook a game's renderer. It observes desktop input with standard Windows hooks. No guarantee about a particular game's rules or anti-cheat behavior is made.

## Troubleshooting

- **Nothing happens:** approve the actual app executable, save, close settings, focus the app and point inside it. Check the tray status. App identity may take a moment to resolve after a window switch.
- **Paused at startup:** another app may own Ctrl + Alt + Z, settings may be invalid, or the recovery helper may have failed to start. The status explains the problem; resolve it and restart. Tray controls remain available.
- **Another magnifier is active:** close it, then resume ZoomAnywhere. The app avoids overwriting transforms it does not recognize.
- **Settings appear larger on another screen:** the window adapts to that display's DPI. Scroll the settings panel if the screen is too small to show everything.
- **Settings location:** `%LOCALAPPDATA%\ZoomAnywhere\settings.json`. Invalid files load with empty approvals and leave the app paused. Saving replaces the settings file atomically.
- **Unsigned development build:** the release is not code signed. Public distribution with a trusted signature and installer is future work. This version does not request elevation or install certificates.

## Build and test

From this project directory in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
powershell -ExecutionPolicy Bypass -File scripts/test.ps1 -Native
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
```

The scripts download the official .NET 10.0.404 SDK to ignored `.tools/` and verify its published SHA-512. They do not install a system SDK or change machine-wide PATH. `build.ps1` produces a self-contained folder and ZIP under `artifacts/` plus a SHA-256 file. The runtime makes the package larger than the executable alone.

Native probes briefly show a harmless landmark window and change the display transform, then reset it; run them with other magnifiers closed and keep the mouse still during the coordinate check. Additional diagnostic commands accept a report file path: `--native-probe`, `--smoke-test`, `--recovery-probe`, and `--render-settings`. The layout diagnostic briefly opens the app's own settings window and exercises both displays when available.

## Validation limits

Automated tests cover app policy, zoom bounds/geometry, modifier and click handling, settings, and recovery ownership. Native integration checks cover transform read-back/reset, service startup/cleanup, pause hotkey registration, singleton signaling, settings layout/DPI changes, and a controlled process-kill recovery.

Real mouse/keyboard usage in a PDF reader, YouTube playback, game input pass-through, sleep/lock, and driver-specific touchpad behavior still need hands-on acceptance testing. The native checks do not substitute for those checks. See the approved design under `docs/superpowers/specs/` for the intended behavior and limitations.

Known preview issue: if saving settings fails after changing **Start at sign-in**, the Windows startup choice may already have changed even though the app reports that settings were not saved. Start at sign-in is off by default; this transaction edge case is deferred.
