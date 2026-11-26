# ZoomAnywhere

Zoom into a video, PDF panel or other visible area while keeping the surrounding interface at its original size.

**Version 0.3.0 · Windows 11 x64 · portable preview.** No administrator access, account or separate .NET installation is needed. Capture and boundary detection run locally. The app has no uploads, telemetry or recording feature.

## Launch

1. Extract **all files** from `ZoomAnywhere-0.3.0-win-x64.zip` and open `ZoomAnywhere.exe`. In this source checkout, double-click **Run ZoomAnywhere.cmd** after building.
2. Open **Applications → Approve app** and choose your browser, PDF reader or another desktop app. Changes save immediately.
3. Focus that app and point at a video or panel. Hold **Ctrl + Alt + Space** to preview a grey boundary, then scroll to zoom inside it.
4. Release the shortcut to restore the view.

Nothing is approved initially. Closing settings leaves the app in the tray. Double-click the tray icon or launch the executable again to reopen settings. Use **Quit** in the tray menu to exit completely. Start at sign-in is optional and off by default.

## Controls

| Action | Default control |
| --- | --- |
| Preview, then zoom | Hold **Ctrl + Alt + Space**, then vertical scroll |
| Choose nested area | **Tab / Shift + Tab** while previewing |
| Pan enlarged content | Move toward the selected area's edges |
| Restore | Release the held shortcut, **Esc**, or the first click |
| Draw an area | **Ctrl + Alt + Shift + D**, then drag |
| Choose drawing shape | **R** rectangle / **F** freehand, or toolbar buttons |
| Clear remembered shape | Open drawing mode and click **Clear** |
| Pause / resume everywhere | **Ctrl + Alt + Z**, settings or tray |

The first wheel event locks the boundary. Zoom ranges from 1× to the chosen maximum, up to 8×. It enlarges existing pixels; it cannot add image or video detail. This is an inspection tool: the click that exits zoom, including its release, is consumed. Click again to operate the app. Typing exits inspection before passing the key through. No clicks are mapped into the enlarged image.

Shortcuts are customizable in **Shortcuts**. Reserved keys, duplicate commands and currently registered global conflicts are checked before saving. Activation and drawing chords are intercepted only in approved contexts; the pause shortcut is registered globally. App-specific conflicts cannot all be detected, so test the keys you choose in your apps.

## Regions and custom shapes

**Shapes** recognizes visible circles, ellipses, rectangles, rounded cards and coherent irregular closed outlines locally in any approved, capturable Windows app. Hold the activation shortcut and hover to preview a cyan outline and subtle tint. Move into another shape to change the target before scrolling; Tab cycles recognized candidates. The first scroll locks the exact outline. The surrounding interface stays at its original size. There are no website-specific selectors or semantic object recognition.

For a borderless video or another difficult area, draw a rectangle or freehand outline. One shape is remembered per window in memory, follows window moves, and clears on resize, close, Clear or app exit. Up to 32 windows are remembered; the oldest selection may be evicted beyond that limit. Draw again to replace it. Manual outlines clip the live zoom, including concave shapes.

When nothing is recognized, the hint says **No shape selected** and scrolling during the accepted held gesture leaves the original page unchanged. Draw an area for unclear boundaries. The window/client is never inserted as a fallback target. Visual ambiguity may require Tab or a manual selection.

Capture is per window and the overlay is excluded from its source, preventing feedback. Windows displays its capture indicator around the captured window; that outer border is independent of the cyan shape-selection outline. Focus changes, leaving the source, resizing, capture loss, pause, display/session changes and quit cancel inspection. Unapproved child-process content and foreign windows covering a proposed region are rejected conservatively.

**Screen** mode is an explicit alternative in **Zoom & Regions**. It uses Windows desktop magnification and enlarges every display together. It is never activated automatically when detection fails. A recovery helper attempts to restore an owned desktop transform after a crash.

## App restrictions and games

- Only approved executable paths can activate zoom, and the foreground and pointer identities are checked. Blocked apps override approvals. Filesystem links are resolved where accessible.
- Known Steam `steamapps/common`, Epic Games, GOG Games, XboxGames and Riot Games folders cannot be approved. This is not universal game detection or an anti-cheat guarantee. Do not approve games installed elsewhere.
- An approved browser can contain a game. **Pause before playing browser games.** Visual boundary detection cannot identify them.
- Screen mode also enlarges other visible content. Close or minimize games before using it. Do not use ZoomAnywhere alongside another magnifier.

The app does not read game memory, inject into games or hook their renderer. It observes desktop input using standard Windows hooks. A game's own rules and anti-cheat policies still apply.

## Settings and troubleshooting

- **No preview:** approve the actual executable, focus the app, point inside it and allow a moment for identity/boundary detection. If there is no clear box, draw one. Protected video, secure windows and some elevated apps may not provide usable capture.
- **Paused at startup:** check the status for a conflicting pause shortcut, invalid settings or a stopped recovery helper. Choose another shortcut or correct the cause, then resume/restart.
- **Capture unavailable:** automatic region mode cancels; choose Screen mode explicitly if suitable. Restart after a graphics-device failure.
- **Appearance:** System follows Windows, with Light and Dark overrides. Settings adapt to monitor DPI and use a scrollable content panel at smaller sizes. High contrast uses system colors.
- **Storage:** `%LOCALAPPDATA%\ZoomAnywhere\settings.json`. Version 1 settings migrate with approvals/exclusions preserved and an original `settings.json.v1.bak` backup. Invalid settings fail closed with empty approvals and the app paused. Saved changes apply immediately; a failed save rolls back runtime and startup changes.
- **Unsigned preview:** this package is not code signed. A signed public installer and broad hardware acceptance testing remain future distribution work.

## Build and verify

```powershell
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
```

Scripts download and verify the pinned official .NET 10.0.404 SDK under ignored `.tools/`; they do not install it system-wide. The build creates the versioned self-contained folder, ZIP and SHA-256 file under `artifacts/`, preserving earlier packages.

The executable accepts a diagnostic command and report-file path: `--smoke-test`, `--region-probe`, `--region-integration`, `--render-settings`, `--native-probe`, `--recovery-probe`, `--shape-input-probe` and `--browser-shape-probe`. Run diagnostics with the normal app and other magnifiers closed. Region probes briefly show app-owned test windows. The two input probes use guarded synthetic OS input against controlled windows; the browser probe creates an isolated Chrome profile with local HTML and vector PDF fixtures, keeping your browser profile separate. Release all held keys/buttons first; moving focus away stops the diagnostic. Ordinary app operation never generates synthetic input. The test-only activation allowance is restricted to each controlled diagnostic window. Native/recovery probes briefly alter the desktop transform and then restore it. Settings rendering writes app-only layout images, without capturing your desktop.

Automated coverage includes approval/exclusion policy, key/click pairing, hold cancellation, crop/shape geometry, preview locking/stability, synthetic light/dark detection, shape lifetime, strict settings migration, atomic saves, rollback and recovery ownership. Native checks cover live GPU clipping/transparency, capture independence, region detection/drawing/reuse/resize, service cleanup/hotkeys, settings rendering/DPI fit and controlled crash recovery.

The 1080p renderer exceeded the 30 fps minimum on this machine; 60 fps is a target, not a guarantee. Automated OS-input checks exercise the real low-level hooks and native foreground/pointer providers in a Windows app, isolated Chrome HTML and Chrome PDF viewer. They verify circular hover/lock, exterior hit testing, no-target and capture-failure wheel isolation, release, unchanged document scale and desktop transform, and unapproved-context pass-through. Physical keyboard use on your exact YouTube page, standalone PDF readers, actual games, sleep/lock, other GPUs, mixed-monitor transitions and touchpad drivers still need hands-on acceptance.
