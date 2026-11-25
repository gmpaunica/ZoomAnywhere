# Region Zoom 0.2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship the approved bounded zoom/detection/drawing experience and modern settings UI.
**Architecture:** Testable region state/geometry and settings contracts; Windows capture/GPU overlay; worker detector; gated input service; WPF settings with WinForms tray/input adapters.
**Tech Stack:** .NET 10 x64, WPF/WinForms, Windows SDK 26100, Vortice 3.8.3, OpenCvSharp 4.13.0.20261107.
**Spec:** `docs/superpowers/specs/2026-11-25-region-zoom-design.md`.

## Constraints and review focus

- Generic local recognition, no browser extension/cloud/injection; existing app/game policy remains.
- Never silently zoom the desktop on failed detection. Restore on release; no capture feedback.
- Check region-wide child-process boundaries, stale frames, negative origins/mixed DPI, input key/button pairs, and device failures.
- Preserve v0.1 artifacts. Settings migration must not drop exclusions. Autosave is transactional with startup changes.

## Task 1 — Native bounded renderer

Files: project references, `Capture/WindowCapture.cs`, `Rendering/RegionRenderer.cs`, native interop, diagnostic probe.
Interfaces: `IRegionRenderer` starts source window, presents source crop through a destination mask, and stops; no desktop transform.
- [ ] Restore pinned capture/graphics packages; write native probe against harmless animated test window.
- [ ] Implement WGC source capture, GPU alpha composition and freehand mask; verify first frame, live updates, transparent exterior, source independence and reset/cleanup.
- [ ] Measure frame presentation rate on this machine, fix feasibility defects before wiring global gestures; commit.

## Task 2 — Region core and geometric recognition

Files: `ZoomAnywhere.Core/Regions`, app `Detection`, console tests.
Interfaces: ranked `RegionCandidate` rectangles in source client coordinates; `RegionSession` owns preview/lock/cycle/zoom/release; `ShapeCache` owns per-window remembered geometry.
- [ ] Write failing region lifecycle, candidate cycle/lock, local crop/pan/clamp and shape lifetime tests.
- [ ] Implement minimal core, observe green suite. Add synthetic and representative detector fixtures; implement OpenCV hierarchy/edge/rounded-rectangle detection and no-target handling.
- [ ] Verify nested/dark/light/noisy cases and commit.

## Task 3 — Settings v2 and shortcuts

Files: settings model/store, shortcut validation, transaction coordinator, tests.
- [ ] Write failing strict v1 migration, v2 roundtrip, required blocklist and rollback tests; implement backup/migration and atomic update coordinator.
- [ ] Add recorded bindings with duplicate/OS validation, temporary registration probes and held-key state; test consumed pairs and failed activation.
- [ ] Commit verified contracts.

## Task 4 — Integrate region input, policy and drawing

Files: input service, target monitor/window geometry, region coordinator/drawing overlay.
- [ ] Gate source capture on approved foreground and actual hit process; evaluate whole region against foreign/blocked child rectangles and occlusion.
- [ ] Wire hold → preview → cycle → lock → pan/zoom → release; add rectangle/freehand modal drawing and RAM cache.
- [ ] Test stale detection, Esc/click suppression, focus/session/display/device loss and mode transitions; commit.

## Task 5 — WPF settings and delivery

Files: WPF settings/theme controls, tray host, diagnostics, build/launcher/readme.
- [ ] Build accessible themed sidebar/grouped settings, binding recorder and applications management; immediate validated autosave with errors/reversion.
- [ ] Render/inspect light, dark, high contrast, minimum size and mixed DPI. Exercise actual input/capture and clearly record acceptance limits.
- [ ] Publish versioned self-contained v0.2 output, preserve v0.1, verify extracted package and launcher.
- [ ] Request fresh whole-project review; fix important findings with regression tests, run full suite, commit and launch v0.2.
