# ZoomAnywhere Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver a portable Windows inspection magnifier with app approval and immediate reset.

**Architecture:** A WinForms tray host adapts Windows input and foreground events to a platform-independent zoom/policy controller. A native adapter owns a full-screen transform, while a lightweight recovery process handles unexpected exits. Settings stay local.

**Tech Stack:** C#, .NET 10, WinForms, Windows x64, native Magnification API. A console test runner avoids external test dependencies.

**Spec:** `docs/superpowers/specs/2026-11-25-zoomanywhere-design.md`

## Global Constraints

- Portable, no elevation, UIAccess, input injection, screen recording, telemetry, or game-process inspection.
- Exact Ctrl + vertical wheel by default; optional Ctrl + Alt. Scale 1x–8x, 1.2 per notch.
- Empty approved list initially; canonical executable paths; blocked apps and known game roots always win.
- Mouse/keyboard inspection only. First click or nonmatching wheel exits and is consumed; Esc exits; typing exits before delivery.
- Both displays use one transform; negative coordinates and mixed DPI must be accounted for.
- Ctrl + Alt + Z pauses/resumes; failed hotkey registration leaves the app paused.

## Review Focus

1. A release ZIP must run on a Windows x64 machine with no .NET installation (Task 5 publish).
2. Modifier release and reset must not strand a button/key or allow a click to reach magnified content (Tasks 2/3).
3. Process/window changes between eligibility checks must disable handling (Tasks 2/3).
4. Native failures, another magnifier, and main-process death must not strand owned zoom (Tasks 1/4).
5. Corrupt settings, inaccessible executables, and game-path aliases must fail closed (Tasks 2/4).

## File map

- `src/ZoomAnywhere.Core`: geometry, eligibility, input state, zoom ownership, settings contracts.
- `src/ZoomAnywhere`: WinForms application, native interop/adapters, process identity, settings UI/store, recovery, CLI diagnostics.
- `tests/ZoomAnywhere.Tests`: dependency-free executable suite for real controller/policy/storage behavior.
- `scripts`: workspace SDK bootstrap, build/test/publish entry points. `artifacts`: ignored release output.

### Task 1: Toolchain and native feasibility

**Files:** solution/project files, `scripts/bootstrap.ps1`, native interop and `NativeDiagnostics.cs`.
**Interfaces:** native `IMagnifier` exposes `Read()`, `Apply(ZoomTransform)`, `Dispose()`; immutable `ZoomTransform(double Scale, int X, int Y)`.

- [ ] Bootstrap official .NET SDK 10.0.404 locally, checking its published SHA-512. Initialize a feature branch in the empty project directory; there is no existing branch to isolate.
- [ ] Add a native diagnostic command that checks existing magnification, physical cursor/virtual-desktop bounds, applies a bounded transform, reads it back, and resets in `finally`. Non-neutral existing magnification must skip the probe.
- [ ] Run `scripts/test.ps1 -Native`: expect initialized/readable magnification, exact read-back, and final 1x. Do not connect global input until this passes.
- [ ] Commit the build/native foundation.

### Task 2: Eligibility and zoom state

**Files:** Core policy/controller/geometry, console tests.
**Interfaces:** `AppPolicy.Evaluate(string? foreground, string? underPointer)` returns an eligibility decision; `ZoomSession` receives an `IMagnifier` and bounds, and exposes wheel, pan, reset and ownership-loss operations. `InputGate` tracks consumed mouse/key releases.

- [ ] Write and run failing behavior tests: empty approvals, explicit denial, same name/different path, game-root segments, unknown identities, path normalization, exact modifiers, fractional wheel deltas, 1x/8x bounds, pointer anchor, negative desktop clamping, pan limits, reset, external-transform takeover, and native failure.
- [ ] Implement minimal policy and geometry; inject only the native adapter. Canonicalization rejects malformed/non-executable paths and resolves filesystem links where possible.
- [ ] Write/run failing input tests for full click consumption, Esc release, focus-loss cancellation, typing reset, and alternating wheel/modifier behavior; implement the input gate.
- [ ] Run `scripts/test.ps1`: all tests pass. Commit core behavior.

### Task 3: Windows input and tray host

**Files:** app entry point, native hooks, foreground/identity adapter, tray context, hotkey window.
**Interfaces:** input adapter invokes Core only after a fresh HWND comparison against a cached resolved identity; callbacks never do disk/process-path lookup. Tray host supplies current policy and publishes status.

- [ ] Connect a dedicated-message-loop low-level input hook, out-of-context foreground events, and a fast monitor timer. Resolve process paths outside hook callbacks and match both foreground and visual app-under-pointer windows at gesture time.
- [ ] Handle cursor destination/source conversion, edge panning, global reset, display/session/power changes, exact modifier states, and consumed release events. Disable if identity is stale or unknown.
- [ ] Register pause hotkey and single-instance signal. Add tray reset/pause/settings/quit. A second launch signals the first instance to open settings.
- [ ] Run the core suite and an in-process host smoke command that checks registration, startup, cleanup and one-instance signaling; no user input injection. Commit host.

### Task 4: Settings, onboarding and recovery

**Files:** settings model/store, startup registration, settings form, watchdog transport.
**Interfaces:** `SettingsStore.Load()` returns settings plus an optional error; `Save(AppSettings)` uses atomic replacement. Recovery gets the main PID/start identity and a shared current-owned-transform record.

- [ ] Write/run failing storage tests for round trip, corrupt/unknown-version files, invalid zoom/path data, atomic save, and recovery ownership matching. Implement storage and recovery policy.
- [ ] Build an accessible settings window with controls explanation, current status, approved/blocked app lists (browse/open windows), Ctrl versus Ctrl+Alt, 2x–8x maximum, and opt-in start at login.
- [ ] Explain browser-game, visible-background-game, mouse/keyboard-only, all-displays-together and simultaneous-magnifier limits. Use short actionable text, no setup wizard.
- [ ] Start a recovery helper before enabling gestures. Track ownership via shared memory; compare before resetting after parent exit; leave unrelated transforms alone. Handle normal/exception shutdown.
- [ ] Run tests and render settings to an image for visual inspection; check keyboard navigation and scaling via layout smoke checks. Commit settings/recovery.

### Task 5: Verify, review and deliver

**Files:** README, scripts, release ZIP, verification log.

- [ ] Publish a self-contained Windows x64 folder and ZIP with README; execute the published binary's diagnostic/smoke commands.
- [ ] Run all tests, native read-back/reset checks, host startup/single-instance smoke, settings-render inspection, and controlled parent-kill recovery probe. Record actual results and manual checks not possible here.
- [ ] Request a fresh whole-project review against spec, plan, Review Focus and ledger; fix important findings with regression tests and rerun the suite.
- [ ] Commit final changes and deliver direct links to executable/ZIP and controls. Do not claim game/hardware interaction tests not performed.
