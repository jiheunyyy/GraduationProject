# Scan reset and sound verification

- Device logs showed a 14.2-second wait for a new board anchor after the first reset. Resetting the entire AR session discarded useful tracking/plane data.
- Normal NewScan now retains the AR session and existing anchor, clearing only game observations, coverage, obstacle baseline and round state. ResetTracking remains available separately, but the scan button does not call it.
- AR plane visuals stay hidden. Small white dots now indicate only accepted floor cells from the current scan. Reset immediately clears their mesh, and new observations repopulate it. The single mesh refreshes at most twice per second when the observed cell count changes.
- Scan timing/diagnostic state resets with observations so stale frame descriptions are not shown.
- Editor FloorScanVerification: 43 passed. Live reset/visual/audio-data checks: 17 passed (two observed cells render two dots; reset preserves anchor/generation/origin; old dots clear; new cells repopulate; all 11 configured clips contain mono audio).
- Imported movement RMS: water -24.35, wood -24.00, grass -23.61, earth -24.25, sand -23.98, stone -24.11 dBFS. Grass/earth remain short loops (~1.6/~1.5 seconds). Source audio/settings were not regenerated or changed.
- Hardware tracking retention and sound perception still require physical user testing; editor checks do not simulate ARCore tracking quality.

Deployment: APK built successfully and installed on SM-S938N at 2026-10-20 05:13 KST. Build report had one Pipeline status-query timeout, no compiler/packaging error. UnityConnectSettings restored. Fresh Play-mode verification confirmed burrow_emerge plays once at Emerging with spatialBlend=1 and spatialize=true.

Device regression: hiding ARPlaneMeshVisualizer left the AR Starter Assets feathering boundary listener active; it indexed an empty vertex list repeatedly. Disable the dependent feathering behaviour first and guard empty/disabled meshes in its callback. Play-mode reproduction with an empty mesh and disabled producer now passes.

Follow-up diagnosis (10:09–10:10 KST): added per-stage scan counters only, without changing acceptance thresholds. Rebuilt with errors=0 and installed. Device log reached 2.24 square metres at 10:09:39, 5.54 at 10:09:59, and game started with 5.61 square metres / 3 holes at 10:10:09. Earlier run stalled at 0.60 square metres then reported InsufficientLight. Successful rerun does not establish why pre-loss sampling was sparse; initial floor-reference/depth conditions remain possible factors.
