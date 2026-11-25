# ZoomAnywhere 0.2 — approved design

Approved by the user through “Please implement the plan.”

## Experience

Integrated, local geometric box recognition in approved applications. Hold a configurable activation chord to preview a candidate with gray tint, Tab/Shift+Tab cycle nested candidates, and wheel magnifies live source content only inside the fixed selected boundary. First wheel locks the target. Release, Esc, or first click ends inspection; consume the complete exit click and block rearming until the held chord is released.

Manual drawing supports rectangles and closed freehand outlines. One shape per window is retained in RAM until cleared, resized or closed; moves follow the window. Drawing another replaces it. Saved shape takes priority under the pointer, with automatic candidates still available through Tab. Invalid drawing leaves the previous selection intact.

Keep explicit whole-screen mode, never an automatic fallback. Inspection only: no click forwarding or injected input. Preserve executable approval/block/game rules. Reject candidate shapes overlapping blocked/unknown embedded child processes. Browser games still require manual pause. Cancel for foreign occlusion, target loss, session/display changes and capture/device failure.

## Rendering and recognition

Windows.Graphics.Capture captures the approved source HWND, independently of overlays. Direct3D11/Direct2D composition renders live frames through rectangle/freehand masks. Source frames never include the renderer. Respect capture restrictions and the Windows capture border; no recording, upload or cloud model.

OpenCV contours, edges, line boundaries and rectangular/rounded geometry rank generic candidates under the pointer, rejecting glyph noise and duplicate boundaries. Analyze at most 1280 pixels on the long edge and approximately 10 Hz while previewing; stop detection on lock. Confidence failure offers manual selection rather than arbitrary global zoom. Validate source identity/frame geometry before accepting asynchronous results.

Separate `IRegionDetector`, `IRegionRenderer`, and `RegionSession` from legacy global `IMagnifier`. Target and path coordinates are explicit physical pixels, with client-relative logical shape storage across DPI changes.

## Interface

WPF settings with General, Zoom & Regions, Shortcuts and Applications sections. Apple-inspired neutral sidebar/grouped rows, restrained translucency, system typography/native window buttons, immediate validated settings updates, accessible focus/contrast. System theme default, plus light/dark overrides. References are cached under `artifacts/design-references` (macOS Settings and Raycast).

Default activation: Ctrl+Alt+Space held plus wheel. Draw: Ctrl+Alt+Shift+D. Pause: Ctrl+Alt+Z. Record/test all bindings; reject duplicates/reserved/detected global conflicts. Conditional low-level interception for activation/draw preserves unapproved-app input. Temporary registration probes check availability, not a permanent reservation; application-specific collisions cannot be universally enumerated.

Settings v2 backs up/migrates v1, preserving approvals, exclusions, max zoom and startup. Show changed activation binding on first upgrade. Runtime, JSON and startup registration updates roll back together on failure.

## Verification and release

First prove live capture, feedback-free rectangle/freehand clipping, outside-region transparency and mixed-DPI coordinates. Target 60 fps at 1080p with measured 30 fps minimum on the development machine. Exercise detector fixtures, all input transitions, remembered shapes, eligibility/blocked children, device failures, strict settings migration/transaction rollback, themed keyboard-accessible UI, physical PDF/video/application usage and game pass-through where available. Report unperformed hands-on checks explicitly. Preserve v0.1 and deliver a self-contained v0.2 x64 ZIP and launcher.

## Design review

A fresh graphics engineer found no architectural blocker. Resolved findings: reject entire regions overlapping disallowed child HWNDs; use conditional interception and temporary shortcut probes, not permanent activation/drawing registrations. Frame-rate claims must come from a native feasibility measurement.
