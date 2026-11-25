# ZoomAnywhere 0.2 validation

Validated on Windows 11 x64 with Intel Iris Xe. One 1920×1080 display at 150% DPI was available in the final run.

## Evidence

- `scripts/build.ps1`: all **121/121** console tests passed, followed by a self-contained Release publish. Tests cover executable policy, input pairing and cancellation, geometry, detector fixtures, settings migration, exact startup rollback and recovery ownership.
- `--region-probe`: live 1920×1080 capture; **172 frames / 3.55 seconds, 48.9 fps**. Excluded source-notch texels and destination exterior remain transparent. Capturing the composed overlay confirms its visible pixels match the GPU output. Cross-thread window hit testing reaches the source, and source capture remains independent of the overlay.
- `--region-integration`: automatic boundary detection and first-scroll lock, static-source hold exceeding 2.6 seconds, a distinguishable child from a different executable in a freehand notch, moving/new child cancellation, freehand drawing, remembered-shape reuse, zoom and resize cancellation passed.
- `--smoke-test`: service startup, pause/resume, settings update, recovery readiness, hook/hotkey cleanup, restart and single-instance signaling passed.
- `--native-probe` and `--recovery-probe`: transform read-back/reset, raw child-window identity and controlled process-kill recovery passed.
- `--render-settings`: all four sections in light/dark themes, minimum size, system-color contrast rendering and available monitor DPI fit passed. Layout images were inspected. A dark selector contrast defect was corrected during inspection.

The native coordinator fixture controls its foreground and pointer providers and pumps its source window independently. It creates real HWNDs in distinct processes, uses real WGC/D3D/D2D composition, and does not inject OS input. The product uses native foreground and physical-pointer providers.

## Review

One fresh read-only review covered `56efa98..9f3509c`. Two critical and four important findings were fixed in one pass, with failing regressions observed before the fixes:

1. Mask source texels before interpolation and check the sampled crop plus filter margin, preventing a freehand notch from exposing excluded child content.
2. Refresh ownership, child coverage and geometry before each presentation; cancel on changed blocked coverage and validate frame content dimensions as well as pooled texture dimensions.
3. Retain static frames after the initial-frame deadline while checking capture closure, geometry and graphics-device health.
4. Repoint enabled startup during v1 migration and restore the exact prior registry value/kind if persistence fails. Pending migrations retry on later saves. Ordinary startup changes also restore the exact registration.
5. Preserve Tab/Shift+Tab traversal, Enter/Space confirmation and Esc cancellation in the shortcut recorder.
6. Correlate asynchronous region results with the active hold, returning new wheel/click events after capture ends while retaining consumed releases.

A further native regression showed that a disabled composition window still appeared in cross-thread hit tests. Combining layered and transparent window styles resolved it; composed-output and hit-test assertions pass.

## Decisions and limits

- Work remains on `feat/region-zoom-v2` in the designated project folder. Isolation is by branch; v0.1 commits and its original ZIP remain available for rollback.
- Controlled foreground/pointer providers make the native fixture deterministic while the computer is in use. Physical PDF/YouTube shortcuts, focus transitions, game input pass-through, sleep/lock, other GPUs, touchpad drivers and mixed-monitor DPI transitions still need hands-on acceptance. The fixture is not evidence that these physical scenarios passed.
- Deferred minor from review: the shape cache evicts the oldest selection after 32 windows, even if that window remains open.
- This is an unsigned portable preview. The measured frame rate is specific to this machine and fixture; 60 fps remains a target.

Release-package extraction, checksum and launcher results are recorded after final packaging below.

## Final delivery

The final ZIP contains application revision `0.2.0+3a19c31f5b4c5657e451ce5cc7af7d94a4612e70`. Its SHA-256 is `3abf99e075ddb18157ff63fe581ed6269aa1a10f67cd5983a17e8c7202e56e28`. The checksum file matches, and extracted-package host and region-integration diagnostics pass. The preserved v0.1 ZIP still matches its original checksum.

`Run ZoomAnywhere.cmd` launched the final published executable. Its visible ZoomAnywhere settings window responds. The user's real v1 settings migrated to v2 with the original backup retained; the single approved app and empty exclusion list were preserved.

Source changes are committed on the feature branch. No remote publication or branch merge was performed.

Automatic approval review rejected recursive deletion of the generated test extraction folders and the temporary skill workspace with 'blocked by policy'. Those ignored scratch folders remain. Source, portable output and ZIP are complete; the final app stays running.
