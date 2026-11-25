# ZoomAnywhere — portable Windows MVP

Status: approved by the user on 2026-11-25. Implementation authorized.

## Intent and agreed direction

Make visible content easy to inspect at a larger size, independently of an application's own zoom limits. The user selected Windows desktop, full-screen magnification, and an explicit approved-app list. They accepted the recommendation to begin with a portable inspection utility: clicking exits zoom rather than interacting with magnified controls.

Success means a user can open a PDF or ordinary YouTube video in an approved app, use Ctrl + mouse wheel to inspect a detail, move around the enlarged view, and restore normal display immediately. Unapproved apps receive their input unchanged.

## Approaches

- **Selected: native Windows full-screen magnification, inspection only.** Small portable utility; no administrator access, capture overlay, or input injection. Reset before interacting. This is the recommended approach the user accepted.
- **Deferred: native interactive magnification.** Reliable input remapping requires UIAccess and a properly signed, installed executable. This adds distribution work and is outside the portable MVP.
- **Rejected for this version: custom screen-capture overlay.** More rendering and coordinate-mapping work for the same inspection use case. A browser extension alone would not cover desktop PDF readers and other apps.

Technical basis: [full-screen transform](https://learn.microsoft.com/en-us/windows/win32/api/magnification/nf-magnification-magsetfullscreentransform), [input transformation privileges](https://learn.microsoft.com/en-us/windows/win32/api/magnification/nf-magnification-magsetinputtransform), and [out-of-process mouse hooks](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc).

## Behavior and controls

- Run as a single-instance tray app. Open settings on first launch, with no approved apps initially. Closing settings leaves the tray app running; Quit stops it.
- Exact Ctrl + vertical wheel changes zoom between 1x and 8x, multiplicatively by 1.2 per standard wheel notch. Support accumulated high-resolution wheel deltas. Other modifier combinations and horizontal scroll pass through normally.
- Zoom around the pointer, then pan as the pointer approaches the edges of the enlarged view. Releasing Ctrl keeps the current zoom. Unmodified scrolling while magnified exits inspection and consumes that wheel event; a subsequent scroll operates the app normally.
- Esc restores 1x. The first mouse-button press while zoomed restores 1x and consumes that complete click, including its release, to avoid clicking the wrong control. Double-click is not an exit shortcut. Typing any other key restores 1x before the key is passed through, so the utility does not offer interaction while zoomed.
- Ctrl + Alt + Z pauses/resumes the utility; pausing always resets zoom. The tray menu also provides Reset zoom, Pause/Resume, Settings, and Quit. A small status indication in settings/tray distinguishes paused, ready, unapproved app, and zoomed.
- Switching foreground windows, locking the session, suspending, changing display configuration, opening settings, or losing a valid target resets zoom. Returning to an approved app starts at 1x.
- Apply one uniform native transform to the whole virtual desktop, including all connected displays. Support displays left/above the primary display and mixed DPI through physical coordinates. Explain that screens zoom together; independent per-monitor magnification is deferred. Recompute bounds and reset when displays change.
- Do not compete with Windows Magnifier or another active full-screen transform. If detected, remain inactive and tell the user to close the other magnifier. Do not reset another utility's existing zoom.
- This version supports mouse and keyboard only. Touch, pen, and touchpad pinch are unsupported; state this in onboarding and the README. Do not claim that mouse hooks prevent direct touch/pen interaction while magnified.

## Approved apps and games

- Users select a currently open desktop app or browse for its executable. Save the canonical full executable path locally; approving one executable does not approve similarly named files elsewhere. No automatic approval of browsers or PDF readers.
- Only handle the zoom gesture when the foreground executable and the app under the pointer are both the same approved executable. Unknown or inaccessible process identity means disabled. Recheck at gesture time as well as on foreground changes.
- Provide a blocked-app list that overrides approval. Reject approval for executables under known game-install roots (Steam `steamapps/common`, Epic Games, GOG Games, XboxGames, and Riot Games), using path-segment matching rather than arbitrary substring matches. Do not allow this restriction to be overridden through the UI.
- Never inspect game memory, inject into another process, or attach to graphics APIs. Unapproved native games get the original Ctrl + wheel behavior.
- Be explicit in onboarding: this is conservative app gating, not universal game recognition or an anti-cheat guarantee. Unknown games could be approved incorrectly. Browser games cannot be distinguished from ordinary pages in this desktop-only version; users must pause before playing a game inside an approved browser. Reliable site-based exclusions require a later browser extension.
- Because the chosen engine transforms the entire display, foreground gating is not visual content filtering. A game or other app visible behind an approved window would also be enlarged. Recommend closing/minimizing games before use; make no promise that visible game content can be selectively excluded.

## Implementation boundaries

- C# and .NET 10 WinForms, targeting native Windows x64 with per-monitor DPI awareness. Keep the policy and zoom math independent of Windows APIs for automated tests. Use P/Invoke for native magnification, foreground events, mouse/keyboard input observation, and hotkeys.
- No .NET SDK is currently installed. Implementation may download an official .NET 10 SDK into a workspace-local ignored tools directory; do not change machine-wide SDK installation or PATH. Publish a self-contained portable Windows x64 folder/ZIP so users need no separate runtime.
- Split the application into a tray/settings host, an input/foreground adapter, a testable zoom and eligibility controller, a settings store, and a native magnification adapter. Input hooks must return quickly; rendering, file access, and process lookups belong outside hook callbacks. Keep cached eligibility, then perform bounded validation before starting a zoom session.
- Use the native full-screen transform only; do not use UIAccess, synthetic input, or automatic elevation. Mouse motion is observed for panning; clicks do not operate underlying apps while zoomed. Validate physical-coordinate behavior against the actual Windows display before declaring this usable.
- Treat physical destination coordinates and unmagnified source coordinates as separate values. For screen position `p`, scale `s`, and source offset `o`, source position is `o + p / s`; changing scale keeps that source position anchored under `p`. Clamp offsets so the visible source rectangle stays within virtual-desktop bounds, including negative origins. Use the visual source position for the app-under-pointer eligibility check. The first implementation milestone is a native feasibility check for cursor position/visual behavior, panning, and reset on this two-display setup; resolve coordinate discrepancies before connecting global gestures.
- While inspecting, only the configured zoom chord continues zooming. Any other wheel gesture exits inspection and consumes that event; the next gesture passes normally. Outside an inspection session, all nonmatching gestures pass through untouched. This refines the general modifier pass-through rule above.
- Persist versioned JSON in `%LOCALAPPDATA%/ZoomAnywhere/settings.json`: approved/blocked executable paths, zoom modifier (Ctrl by default, optional Ctrl + Alt), maximum zoom (2x–8x, default 8x), and optional start at login (off by default). Do not persist active zoom. Save atomically; invalid settings start disabled with a visible explanation.
- A minimal settings window explains controls and restrictions, manages app lists, and shows current status. No accounts, network services, telemetry, screen recording, content enhancement, lens mode, browser extension, macOS, or ARM64 in v1.
- Restore the owned transform on normal shutdown and exception paths. A minimal watchdog process observes the main process and resets only an owned, still-matching transform if the main process dies unexpectedly. If another utility takes over, relinquish ownership without overwriting it. Pause when native API calls fail and show an actionable error.
- Magnifier coexistence and watchdog ownership detection are conservative best effort: Windows exposes transform values, not an ownership token or atomic conditional reset. Check for an existing magnifier at startup and before activation; stop if the current transform differs from the last applied value. Do not advertise an absolute noninterference guarantee, and explain that simultaneous magnifiers are unsupported.
- If the pause hotkey cannot be registered, explain the conflict and keep the utility paused; tray access and Quit remain available. Never silently run without the advertised escape mechanisms.

## Validation and delivery

- Automated tests exercise allow/deny precedence, canonical path matching, game-root detection, inaccessible process identity, modifier matching, fractional wheel input, zoom bounds, pointer anchoring, pan bounds, ownership, and reset transitions through a fake native adapter.
- Build and publish Windows x64; smoke-test startup, single-instance handling, settings persistence, hotkey registration, and orderly cleanup. Use integration probes to verify native API availability and actual transform reset.
- Manually verify with one and multiple displays: approved PDF reader and browser video; no simultaneous document/page zoom; readable smooth magnification; correct panning at display edges; Esc, click, pause, app switch, suspend/lock, and Quit all return to 1x. Verify that swallowed presses do not leave a stuck mouse button or key.
- Verify unapproved applications and a representative native game receive normal input, and approval of known game paths is rejected. Verify the browser-game limitation is visible. Test mixed DPI, negative monitor coordinates, and display changes; all screens use a consistent transform with no stranded zoom.
- Kill the main process during a controlled test and verify the watchdog restores the owned transform without affecting an unrelated magnifier. Do not disturb a running game or an existing magnification tool for testing.
- Deliver source, a portable release ZIP, a launcher/build script, and a concise README covering controls, approving apps, game limitations, uniform multi-display zoom, and manual checks still needed. Do not claim hardware or gameplay validation that was not performed.

## Defaults chosen by the implementer

The user chose the platform, screen-zoom style, approved-app policy, and portable inspection approach. Ctrl + wheel as the default, persistent zoom until reset, 8x cap, uniform multi-display zoom, click consumption, pause chord, settings UI, C#/.NET, local-only storage, and portable ZIP packaging are proposed implementation defaults, not additional user requests.

## Builder review

A fresh Windows-engineering reviewer checked the draft. Their material questions were resolved by explicitly defining transform ownership/coexistence as best effort and limiting supported input to mouse and keyboard. Physical/source coordinate separation and alternate-wheel exit behavior were also clarified. No remaining product decisions are required to begin implementation after design approval.
