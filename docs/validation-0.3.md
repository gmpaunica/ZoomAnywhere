# Universal shape zoom 0.3 validation

The correction is generic Windows capture plus local contour recognition. There are no website selectors, browser extension or image-object model. Circles/ellipses, rectangles/rounded cards and coherent irregular outlines retain their actual paths. Image detail inside circular frames is excluded, text clusters are suppressed, and whole-client fallback is removed. Ambiguous visual boundaries can still require Tab or manual drawing.

## Verification before final review

- **139/139** console tests pass. New regressions were observed failing before their fixes: circular avatar/detail, rotated ellipse, rounded corners/label, concave notch, whole-client exclusion, parent-to-child hover, different masks with identical bounds, text glyph clusters, accepted no-target/post-capture wheel isolation, and same-schema startup upgrade/rollback.
- Native low-level input probe passes using real foreground, physical cursor position, keyboard/mouse hooks and WGC. It covers no-target feedback, circle hover/exterior hit, 1.44× locked zoom, desktop transform identity, Esc, release, capture/resize cancellation and unapproved key/wheel pass-through.
- The same real input pipeline passes in **isolated Chrome HTML and Chrome PDF viewer**. Both select a 32-point circle and zoom within it, with original circle/document scale unchanged and Windows desktop transform still at 1×. HTML additionally verifies that a no-target held gesture cannot become browser page zoom.
- Input probes use guarded synthetic OS input against controlled HWNDs. Before sending each down/wheel event they verify the expected foreground/pointer context; only generated key presses are released. The product uses native foreground/pointer providers and never generates synthetic input in normal operation. Diagnostic activation acceptance is restricted to its own test HWND.
- Browser fixtures use a separate temporary Chrome profile and local HTML/vector PDF. The rendered HTML and PDF source images were inspected; the user's browser profile is separate.
- GPU/compositor probe passes source independence, exact concave and circular clipping, transparent mask exterior, visible composed pixels and cross-thread hit testing. Measured **186 frames / 3.52 seconds = 52.8 fps** at a 1920×1080 source; preview/zoom masks were 400×280 (concave) and 200×200 (circle).
- Existing native region coordinator checks pass static-source hold over 2.6 seconds, distinct-executable foreign-child notch exclusion and moving-child cancellation, freehand drawing/reuse and resize cancellation.
- All settings sections render in light/dark and system-color contrast, fit minimum size and the available 150% DPI monitor. Host startup, recovery readiness, pause/resume, settings update, hotkey cleanup and restart pass.

## Decisions and remaining acceptance

- Work uses `feat/universal-shape-zoom` in the designated project folder; isolation is by branch. Version 0.2 files and commits remain available for rollback.
- OS-input acceptance is automated, not a physical human keyboard test on the exact supplied YouTube page. Standalone PDF readers, actual games/anti-cheat, sleep/lock, other GPUs, touchpad drivers and mixed-monitor DPI transitions remain hands-on acceptance. Only one 1920×1080 display at 150% DPI was available.
- Existing shape memory limit remains 32 windows; this correction does not change that behavior.
- Native capture's outer indicator is independent of the cyan selection outline. The indicator is retained. No recognized target means no enlargement, with manual drawing offered.
- This remains an unsigned portable preview. Clear visible boundaries are required for automatic recognition; it is not semantic recognition of objects inside pictures.

Final review, package checksum, extracted-package verification and normal-app launch will be recorded below.

## Recovered final review and fixes, 26 November 2026

The interrupted session's fresh read-only review covered `5b107ec..d30d21e`. It found seven Important issues. Commit `dd7190e` addresses them:

- Nested concave controls remain selectable inside ordinary panels. Multicolor picture detail prefers its enclosing frame while remaining available through Tab; flat panels prefer smaller controls. Three regressions failed before the fix and pass afterward.
- Hover reaches distinct children close to their parent's size. Leaving a selection group clears its Tab preference. Both regressions failed before the fix and pass afterward.
- Symmetric boundary-distance checks supplement area overlap, preventing deep narrow notches from inheriting an older mask or being deduplicated. Both regressions failed before the fix and pass afterward.
- The first wheel refreshes geometry and selects using the wheel event's coordinates. An outside-outline unit regression and a native coordinator A-to-B fixture failed before the fix and pass afterward.
- The input timer and mouse hook release wheel ownership on pointer approval loss, including after capture ends. The expanded native fixture reproduced both event orders failing before the fix. An uninterrupted passing rerun is still required.
- Large ellipses are distinguished from the client perimeter. The new ellipse regression failed before the fix and passes, alongside the existing client-border rejection.
- Color-channel edges preserve boundaries between equal-luminance colors. The new red/green circle regression failed before the fix and passes afterward.

The full release build passes **149/149** console tests. The extracted self-contained package passes host startup/cleanup, exact circular/concave GPU clipping, transparent exterior, composed output, cross-thread hit testing, source independence, and native region coordination including the immediate first-wheel case. The GPU fixture measured **152 frames / 3.52 seconds = 43.2 fps** at 1920×1080.

Foreground input reruns encountered cursor/context changes outside their controlled windows, so the new pointer-loss checks and the final HTML/PDF rerun are **pending**, not reported as passing. The browser diagnostic now uses real Tab input when its two-color fixture is ambiguous; the native avatar includes visible eyes, matching the three-color unit fixture. No physical keyboard/hardware acceptance claim is added.

To finish that acceptance, close the normal app, leave mouse/keyboard idle and run the published executable with `--shape-input-probe artifacts/v3-final-input.txt`, then `--browser-shape-probe artifacts/v3-final-browser.txt`. Each command needs an absolute report path when launched from another directory. Diagnostics stop sending input if focus/pointer leaves their controlled window.

Decisions retained: work stays on the local `feat/universal-shape-zoom` branch in the designated project folder, with 0.2 retained for rollback; multicolor recognition remains an ambiguity heuristic and may require Tab/manual drawing; semantic object segmentation and the previously listed hardware scenarios remain outside the verified result. No merge or remote publication is requested. Deferred minor: the README launch step says grey although the selection outline is cyan. Ordinary wheel lookup short-circuiting was addressed as part of the context-loss control-flow fix.

## Current portable delivery

The rebuilt ZIP contains application revision `0.3.0+720065d7d6300541d6ef1d43876b480dc98a21c3`. SHA-256: `0490d23181a4cf888f014f94e10aaca6a9a254622d2de4b03e57677680481d98`. Its checksum file matches. A fresh extraction passes host smoke and region integration, including first-wheel event-coordinate selection.

The published executable under `artifacts/ZoomAnywhere-0.3.0-win-x64` was launched normally; its ZoomAnywhere settings window has a native handle and responds. The real settings file is unchanged. Enabled start-at-login now points to this published 0.3 executable with `--background`. The app and its recovery helper remain running. Version 0.2 remains available.

The native input/HTML/PDF checks above remain pending. Task 4 is deliberately open for that acceptance; implementations and the exact next steps are saved, so another session can continue without repeating the completed work.
