# UI follow-up (no APK build)

- Opening alone resumes the authored animation. Preparation and status portraits retain restrained breathing (0.8%) and small rotations, with centred framing and card clipping.
- Opening instruction 3 breaks after its comma. Removed the phone's board-centre footer. Preparation step header now has 12px top/bottom space around its 72px contents.
- NewScan resets ARSession, old anchor and scan data together. Pending anchor callbacks cannot overwrite the new scan. Plane visuals stay hidden during session initialization.
- Manual placement freezes round time, movement, breath, movement audio and haptics. Tick's placement-only path admits manual obstacles but drops other queued inputs. Cancel/admission resumes play without altering the separate diagnostics freeze state.
- Placement entry is a 64px icon-only striped barrier. Measured outlines are 6mm instead of 25mm.
- Board mole uses a private URP Lit material copy with floor/lip clipping, leaving UI portrait materials unchanged. The cutaway does not require an AR depth texture. The unit DirtBurrow mesh measures an inner radius of 0.3905m and lip height of 0.1275m; clipping scales with the rendered hole diameter. The shader uses the URP forward Lit pass; it does not supply shadow/depth-only passes.

## Editor validation

- C# compilation and BurrowClippedLit shader messages: no errors.
- Interaction.Run 11, Interaction.Live 6, FeedbackAndOutlineLive 9, Round.Run 28 passed.
- UiRefinementVerification: 9 real-frame checks passed, including freeze, dropping sound events, cancel/resume, admission/resume, and outline width.
- Visually reviewed opening, scan header and placement panel at 720×1280, plus isolated burrow renders at 20%, 60%, 100% emergence without a floor/depth occluder. Legs below the floor no longer render.
- AR session reset/white plane removal and mobile GPU rendering still require device verification. No APK built or installed for these changes.

Temporary screenshots are in `.utmp/ui-preview/`: `final-opening.png`, `refined-step-0.png`, `refined-placement.png`, `burrow-0.png` through `burrow-2.png`.
