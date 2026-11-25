# Region Zoom 0.2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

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
- [x] Restore pinned capture/graphics packages; write native probe against harmless animated test window.
- [x] Implement WGC source capture, GPU alpha composition and freehand mask; verify first frame, live updates, transparent exterior, source independence and reset/cleanup.
- [x] Measure frame presentation rate on this machine, fix feasibility defects before wiring global gestures; commit.

## Task 2 — Region core and geometric recognition

Files: `ZoomAnywhere.Core/Regions`, app `Detection`, console tests.
Interfaces: ranked `RegionCandidate` rectangles in source client coordinates; `RegionSession` owns preview/lock/cycle/zoom/release; `ShapeCache` owns per-window remembered geometry.
- [x] Write failing region lifecycle, candidate cycle/lock, local crop/pan/clamp and shape lifetime tests.
- [x] Implement minimal core, observe green suite. Add synthetic and representative detector fixtures; implement OpenCV hierarchy/edge/rounded-rectangle detection and no-target handling.
- [x] Verify nested/dark/light/noisy cases and commit.

## Task 3 — Settings v2 and shortcuts

Files: settings model/store, shortcut validation, transaction coordinator, tests.
- [x] Write failing strict v1 migration, v2 roundtrip, required blocklist and rollback tests; implement backup/migration and atomic update coordinator.
- [x] Add recorded bindings with duplicate/OS validation, temporary registration probes and held-key state; test consumed pairs and failed activation.
- [x] Commit verified contracts.

## Task 4 — Integrate region input, policy and drawing

Files: input service, target monitor/window geometry, region coordinator/drawing overlay.
- [x] Gate source capture on approved foreground and actual hit process; evaluate whole region against foreign/blocked child rectangles and occlusion.
- [x] Wire hold → preview → cycle → lock → pan/zoom → release; add rectangle/freehand modal drawing and RAM cache.
- [x] Test stale detection, Esc/click suppression, focus/session/display/device loss and mode transitions; commit.

## Task 5 — WPF settings and delivery

Files: WPF settings/theme controls, tray host, diagnostics, build/launcher/readme.
- [x] Build accessible themed sidebar/grouped settings, binding recorder and applications management; immediate validated autosave with errors/reversion.
- [x] Render/inspect light, dark, system-color contrast, minimum size and available DPI. Exercise native input/capture fixtures and clearly record hands-on acceptance limits.
- [x] Publish versioned self-contained v0.2 output, preserve v0.1, verify extracted package and launcher.
- [x] Request fresh whole-project review; fix important findings with regression tests, run full suite, commit and launch v0.2.


## Acceptance limits recorded during delivery

Only one display at 150% DPI was available during the final run. Physical PDF/YouTube shortcuts, game input pass-through, sleep/lock and mixed-monitor transitions remain hands-on acceptance work; the native coordinator fixture uses controlled foreground/pointer providers without injecting OS input. See docs/validation-0.2.md for evidence and the deferred cache limit.
