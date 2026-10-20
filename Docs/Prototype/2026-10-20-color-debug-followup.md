# Device green and debug restart

Device samples at approximately the same point switched between Stone for RGB(53,67,62)/RGB(52,66,61) and Grass for RGB(60,75,67)/RGB(59,73,68). The broad dark-neutral test ran before the camera-green exception. The green exception now precedes that test when brightness is at least 0.20; absolute black below 0.15 and existing near-black camera noise cases remain protected. Added four actual-device colour regressions plus a near-black green-tinted noise regression.

The green border in the debug grid means observed floor, not the detected physical colour. Inner patches encode material. Screenshots with the overlay cannot establish exact correspondence to the physical pixel; log samples establish the threshold issue, not overall camera-coordinate accuracy.

Restart after an existing round and NewScan now clear DebugVisible. Scan candidate rebuilding preserves debug so it does not switch off every second during inspection. Preparation screens show a bug toggle whenever debug is active, providing an escape route.

Validation: compilation passed; FloorScanVerification 48 checks passed. Play-mode check finished a round with debug on, restarted and confirmed debug off; NewScan also cleared debug, while candidate rebuilding preserved it. Deployment: APK built with errors=0 and installed on SM-S938N at 2026-10-20 10:21:44 KST. UnityConnectSettings restored.
