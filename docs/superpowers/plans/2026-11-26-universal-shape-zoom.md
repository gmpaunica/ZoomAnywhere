# Universal shape zoom correction

Approved by the user through “Please implement the plan.” Execute inline with executing-plans, TDD and one fresh final review.

Goal: the same local recognizer across approved capturable Windows apps highlights a visible enclosing circle, ellipse, rounded rectangle or coherent irregular closed boundary and zooms inside its fixed outline, keeping everything outside at its original scale. YouTube is a regression example, not an integration target. No semantic object segmentation or website selectors.

Architecture: retain IRegionDetector/RegionShape, GPU source/destination masking and window policy. Replace rectangular-only contour filtering with shape classification and real outline candidates. Make preview selection contour-aware and responsive to new nested targets. Separate accepted shape gesture wheel ownership from renderer lifetime, preserving ordinary input outside its approved context.

## Tasks

- [x] 1. Write failing generic circle/ellipse/rounded/concave/noise fixtures and hover/hit identity regressions; implement contour detection and selection. Preserve manual priority, first-scroll lock and exact masks. Commit after a green suite.
- [x] 2. Write failed/no-target gesture wheel tests; wire accepted gesture ownership, native input trace and clear target/no-target HUD. Remove whole-window fallback from Auto region, retain explicit Screen mode. Commit after verification.
- [x] 3. Exercise real input hooks with a controlled native input harness and real app-owned visual sources. Check exact outline clipping, static frames, cancellation and child-process safety; test available browser/PDF/native-app scenarios honestly. Refresh enabled startup registrations transactionally across app versions; preserve all settings. Publish 0.3.0, update launcher, keep 0.2 rollback.
- [ ] 4. Fresh whole-branch read-only review, fix important findings with regressions, verify extracted self-contained package, relaunch and record evidence/limits.

## Review focus

- Photo detail or text inside a frame must not win over its enclosing frame; ambiguous/no boundaries should select nothing.
- Hover from parent to child must change selection; only same-outline jitter is stabilized. Identical bounding boxes do not imply identical masks.
- No target or asynchronous capture failure must not cause an accepted chord's wheel to zoom the original browser page. Release/focus/approval loss restores ordinary input; consumed down/up pairs remain paired.
- Capture indicator is distinct from selection; whole window/client bounds are excluded from automatic fallback.
- Source and destination masks and filter footprint remain safe for curved/concave shapes, embedded unapproved children, geometry changes and mixed DPI.

## Defaults and acceptance

Keep existing shortcuts, settings schema v2, 1–8x bounds, explicit Screen mode, manual rectangle/freehand selection, game/executable exclusions and local-only capture. Recognition targets visible UI boundaries, not objects in images. Recreate the supplied avatar layout generically in tests. Target >=30fps at 1080p. Controlled-provider tests alone do not prove real shortcut flow; label physical/hardware scenarios not performed. New version: 0.3.0, source and ZIP retained locally with checksum and startup/launcher pointing to the new executable.

## Resume status, 26 November 2026

Final review was recovered and its seven Important findings addressed in `dd7190e`. The full suite now passes 149/149, including ten new regressions. Extracted-package startup, exact GPU masks and native region coordination pass. Final foreground input acceptance remains pending: reruns were interrupted by cursor/context changes outside the controlled fixture. See `docs/validation-0.3.md` for commands and evidence. Keep task 4 open until those checks finish; do not redo tasks 1–3.
