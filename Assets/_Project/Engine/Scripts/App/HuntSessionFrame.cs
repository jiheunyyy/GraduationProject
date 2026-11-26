using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>One frame: polls the platform, dispatches the inputs it queued, ticks the round and presents it.</summary>
    public sealed partial class HuntSession
    {
        void TickQuests() =>
            settlement.Settle(
                Round,
                Quests,
                settings,
                Records,
                Prepared?.Seed ?? 0,
                InputMethodName,
                Time.unscaledTime
            );

        void RetryRecordSave() => settlement.Retry(Records, Time.unscaledTime);

        /// <summary>Sensors: markers, continuous occupancy audio, and resync after a tracking gap or pause (decision 10).</summary>
        void TickSensors()
        {
            var field = Round?.Detection;
            bool tracking = Desktop || arInput.Tracking,
                paused = GameplayPaused;
            if (Simulation != null && ((tracking && !wasTracking) || (!paused && wasPaused)))
                Round.ResyncTrackers();
            wasTracking = tracking;
            wasPaused = paused;
            audioOutput.PresentSensors(
                Frame,
                field,
                tracking
                    && !paused
                    && !MaterialTrial.Running
                    && !Round.Finished
                    && Round.Phase != RoundPhase.Ready
                    && Round.Phase != RoundPhase.Confirming
            );
            if (field == null)
            {
                SensorView.Present(null, 0);
                return;
            }
            // LastDetectionTime is on the simulation clock (segment times), so the blink compares against the same clock.
            SensorView.Present(field, Round.Simulation != null ? Round.Simulation.Elapsed : 0);
        }

        /// <summary>Device only: a notification shade or system dialog takes focus without pausing the app. The hunt
        /// stops like audio and haptics already do; battle keeps its own focus flag. The editor loses focus on
        /// every click outside the Game view, so Desktop ignores it.</summary>
        void OnApplicationFocus(bool focused)
        {
            if (!Desktop && Pauses != null)
                Pauses.Set(PauseReason.Focus, !focused);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && Tools != null)
            {
                DiscardInputs("앱 일시정지");
                Tools.Reset();
            }
        }

        /// <summary>
        /// Whether the microphone should be listening this frame. The diagnostics screen always may; the opening and
        /// the settings screen never (the recogniser stops there and resumes when they close); otherwise enrolment,
        /// the preparation screen's voice test (not in touch-only) and the audible part of a running round.
        /// </summary>
        public bool ShouldListen()
        {
            if (DiagnosticsOpen)
                return true;
            if (Opening || Pauses.Contains(PauseReason.Settings))
                return false;
            if (Sensors.Enrolling)
                return true;
            if (Sensors.Practicing)
                return true;
            return !GameplayPaused
                && Round != null
                && (Round.Phase == RoundPhase.Playing || Round.Phase == RoundPhase.Confirming && Round.Remaining <= 2);
        }

        /// <summary>
        /// Drops the queued inputs and tells the depth adapter, so a hand registration it is waiting on is not
        /// left pending forever (the round will never judge a request that left the queue unread).
        /// </summary>
        public void DiscardInputs(string reason)
        {
            Inputs.Clear(reason);
        }

        void DispatchDesktopCommands()
        {
            // Product menus own their opening navigation; Enter must not bypass a subpage into a hunt.
            if (Opening && FrontEnd != null)
                return;
            var context = new DesktopCommandContext(
                Opening,
                BossActive,
                DiagnosticsOpen,
                GameplayPaused,
                Round != null && Round.Phase == RoundPhase.Playing,
                FlowHud.RecordsOpen
            );
            foreach (var command in DesktopCommands.Poll(context))
            {
                switch (command)
                {
                    case DesktopCommand.BeginScan:
                        BeginScanning();
                        break;
                    case DesktopCommand.ReleaseObstacle:
                        ReleaseNearestObstacle();
                        break;
                    case DesktopCommand.ReleaseSensor:
                        ReleaseNearestSensor();
                        break;
                    case DesktopCommand.ToggleDiagnostics:
                        SetDiagnostics(!DiagnosticsOpen);
                        break;
                    case DesktopCommand.ToggleDebug:
                        ToggleDebug();
                        break;
                    case DesktopCommand.Restart:
                        Restart();
                        break;
                    case DesktopCommand.Shuffle:
                        Restart();
                        ShuffleLayout();
                        break;
                    case DesktopCommand.StartRound:
                        StartRound();
                        break;
                    default:
                        desktopInput.Submit(command, Frame, Inputs);
                        break;
                }
            }
        }

        void Update()
        {
            RetryRecordSave();
            UpdateHudVisibility();
            Tools.Tick();
            PreviewPlacement();
            if (BossActive)
            {
                DiscardInputs("보스전");
                if (!Desktop)
                    Sensors.SetDemand(false);
                return;
            }
            if (!Desktop)
                Sensors.SetDemand(ShouldListen());
            if (Opening)
            {
                DiscardInputs("첫 화면");
                DispatchDesktopCommands();
                return;
            }
            StepFieldPreparation();
            PollPlatform();
            Preparation.Tick();
            Sensors.Poll();
            bool torchTracking =
                Desktop
                || UnityEngine.XR.ARFoundation.ARSession.state
                    == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;
            if (Round == null)
            {
                Torch.Present(null, torchTracking);
                Haptics.Present(null, Grid, false, true, Time.realtimeSinceStartupAsDouble);
                DiscardInputs("판 없음");
                return;
            }
            TickRound();
            Torch.Present(Round, torchTracking);
            if (Simulation == null)
                return;
            LabelLatestInput();
            PresentMovementSound();
            objectRuntime.Tick(roundTicked && !GameplayPaused ? Time.deltaTime : 0);
            TickSensors();
            TickQuests();
            if (TryBeginCapturedBattle())
                return;
            PresentRound();
        }

        void PreviewPlacement()
        {
            boardView.ShowPlacementPreview(
                Tools.PlacementPoint,
                settings.obstacleRadius,
                Tools.Mode == ToolMode.Placement && Tools.CanDeliver && Tools.HasPlacementPreview,
                Tools.PlacementValid && !Tools.RegistrationPending,
                Tools.PlacementOutline
            );
        }

        void StepFieldPreparation()
        {
            // Field preparation runs here, once per frame: a snapshot the flow HUD asked for is applied first (it steps the preparer itself).
            if (!Desktop && Simulation == null && arInput.Tracking && !DiagnosticsOpen)
            {
                if (snapshotRequested)
                {
                    snapshotRequested = false;
                    PrepareScannedBoard();
                }
                else
                    StepPreparer();
            }
        }

        // Reads this frame's input from the PC rig or from AR, and tells the round where the player stands.
        void PollPlatform()
        {
            if (Desktop)
            {
                desktopInput.Poll(
                    Frame,
                    DiagnosticsOpen || hud.PointerOverPanel,
                    !DiagnosticsOpen && !GameplayPaused && !FlowHud.RecordsOpen
                );
                if (Round != null)
                    Round.Player = desktopInput.Pose;
                DispatchDesktopCommands();
            }
            else
            {
                arInput.Poll();
                // AR planes are tracking data, not evidence that our floor scan accepted a cell.
                arInput.HidePlanes();
                boardView.ShowScanProgress(FloorScanner, arInput.Tracking && !FloorScanner.Frozen);
                boardRoot.gameObject.SetActive(arInput.Tracking);

                if (Round != null)
                    Round.Player = arInput.Pose;
            }
        }

        void TickRound()
        {
            // Do not deliver stale sensor events after a tracking pause.
            roundTicked = false;
            if (!Desktop && !arInput.Tracking)
                DiscardInputs("AR 추적 끊김");
            else if (!MaterialTrial.Running && !Pauses.Suspended)
            {
                roundTicked = true;
                // Stage 5: the biome under the mole scales its speed; the delegate reads the live layout, so regeneration needs nothing more.
                if (Simulation != null && Simulation.SpeedScale == null)
                    Simulation.SpeedScale = BiomeSpeedScale;
                bool managingTools = Tools.Paused;
                Round.Tick(managingTools ? 0 : Time.deltaTime, managingTools);
                roundTicked = !managingTools;
                // Each input reports completion or cancellation to its own sender.
            }
            else
                DiscardInputs(MaterialTrial.Running ? "재질 시험 중" : "게임 정지");
        }

        // Words for the last input the round took, for the debug overlay, and a mark on the floor where it landed.
        void LabelLatestInput()
        {
            if (Round.InputCount != lastInputCount)
            {
                lastInputCount = Round.InputCount;
                var input = Round.LastInput;
                string name =
                    input.Kind == HuntInputKind.Stomp ? "놀래키기"
                    : input.Kind == HuntInputKind.ObstacleRequested ? "장애물 등록 요청"
                    : input.Kind == HuntInputKind.ScareAt ? "오브젝트 쫓기"
                    : input.Kind == HuntInputKind.LureAt ? "오브젝트 끌기"
                    : input.Kind == HuntInputKind.SensorRequested ? "감지 센서 설치"
                    : input.Kind == HuntInputKind.SensorReleaseRequested ? "감지 센서 해제"
                    : input.Kind == HuntInputKind.ObstacleReleaseRequested ? "장애물 해제"
                    : "빛 사용 요청";
                LastInputLabel =
                    $"{name} 수신 · ({input.GroundPosition.x:F2}, {input.GroundPosition.y:F2})m · {input.Source}";
                if (input.Kind != HuntInputKind.ObstacleRequested)
                    boardView.ShowRequest(input.GroundPosition);
            }
        }

        void PresentMovementSound()
        {
            // Sound: the biome of the mole's cell when there is one, else its real material; held briefly against border flapping.
            int requested = MovementSoundResolver.Slot(Grid, biomesEnabled ? Biomes : null, Simulation.Motion.Position);
            int slot = soundSlot.Update(requested, Time.realtimeSinceStartupAsDouble, settings.soundSwitchHoldSeconds);
            audioOutput.MovementPitch = settings.biomeSpeedAffectsPitch
                ? MovementSoundResolver.PitchFor(
                    Simulation.ScaleAt(Simulation.Motion.Position),
                    settings.biomePitchMinimum,
                    settings.biomePitchMaximum
                )
                : 1;
            audioOutput.PresentSlot(
                Frame,
                Simulation.Motion.Position,
                Round.Audible && !MaterialTrial.Running && !GameplayPaused,
                Ready,
                slot
            );
            audioOutput.PresentCues(Round, Frame);
        }

        // Haptics, the board and the startle range for the state the round is in now.
        void PresentRound()
        {
            Haptics.Present(
                Round,
                Grid,
                Ready,
                MaterialTrial.Running || GameplayPaused,
                Time.realtimeSinceStartupAsDouble
            );
            boardView.Present(
                Simulation,
                Ready,
                settings.obstacleRadius,
                Round.SurfaceAmount,
                Round.Phase == RoundPhase.Confirming,
                Round.Phase == RoundPhase.Playing,
                Round.Phase
            );
            boardView.ShowStompRange(
                Round.Player.Ground,
                settings.stompRange,
                Ready && Round.Phase == RoundPhase.Playing
            );
        }

        public void SubmitButton(HuntInputKind kind)
        {
            if (!Ready)
                return;
            if (!Desktop)
            {
                arInput.Submit(kind, Inputs);
                return;
            }
            if (kind == HuntInputKind.ObstacleRequested)
            {
                if (Round.Phase == RoundPhase.Playing && !Pauses.Suspended)
                    desktopInput.RequestObstacleAtCentre(Frame, Inputs);
                return;
            }
            var pose = desktopInput.Pose;
            Inputs.Submit(
                new HuntInput(kind, HuntInputSource.Desktop, pose.Ground, pose, Time.realtimeSinceStartupAsDouble)
            );
        }
    }
}
