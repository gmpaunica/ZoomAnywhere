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
