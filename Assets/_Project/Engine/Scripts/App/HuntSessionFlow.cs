using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Where the session goes next: opening, scanning, a round, a captured or boss battle, diagnostics.</summary>
    public sealed partial class HuntSession
    {
        public void AbandonHunt()
        {
            if (Opening || BossActive)
                return;
            try
            {
                HuntAbandoned?.Invoke();
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            ReturnToOpening();
        }

        public bool TryBeginCapturedBattle() => Capture.TryBegin(Round, Boss);

        /// <summary>Verification: put the session back on the given hunt target asset (a fresh runtime copy, fully rebound).</summary>
        public void RestoreHuntTarget(MonsterDefinition original) => targetSelection.Restore(original);

        /// <summary>Settings "게임 종료": drop the current field and round and go back to the opening screen.</summary>
        public void ReturnToOpening()
        {
            if (BossActive)
            {
                Boss.Exit();
                return;
            }
            if (Opening)
                return;
            if (DiagnosticsOpen)
                SetDiagnostics(false);
            boardView.SetDebug(false);
            if (!Platform.ScansFloor)
                Restart();
            else
            {
                arInput.ReleaseBoard();
                NewScan();
            }
            // The opening screen starts paused (Awake); returning to it restores the same state so BeginScanning releases it again.
            Opening = true;
            Pauses.Set(PauseReason.Manual, true);
            Lighting.ClearMeasurement();
            DiscardInputs("처음으로");
            if (Platform.HasArCamera)
            {
                ArSession.enabled = false;
                Debug.Log("[AR] session paused on the opening screen");
            }
            UpdateHudVisibility();
        }

        public void BeginBossArena()
        {
            Opening = false;
            DiscardInputs("토벌 시작");
            Pauses.Set(PauseReason.Manual, false);
            Lighting.ClearMeasurement();
            if (Platform.HasArCamera)
                ArSession.enabled = true;
        }

        public void BeginScanning()
        {
            Lighting.BeginScanMeasurement();
            // A new scan may bring a new monster. PC has no confirmation step, so its prepared field is rebuilt here.
            targetSelection.BeginScan();
            if (!Platform.ScansFloor && Rules.ChoosesMonster && Round != null && Round.Phase == RoundPhase.Ready)
                Restart();
            Opening = false;
            DiscardInputs("스캔 시작");
            Pauses.Set(PauseReason.Manual, false);
            if (Platform.HasArCamera && !ArSession.enabled)
            {
                ArSession.enabled = true;
                Debug.Log("[AR] session resumed for the scan");
            }
            UpdateHudVisibility();
        }

        public void SetDiagnostics(bool open)
        {
            if (Opening || open == DiagnosticsOpen)
                return;
            Pauses.Set(PauseReason.Diagnostics, open);
            Pauses.Set(PauseReason.HapticTest, false);
            if (Platform.HasPointer)
                desktopInput.ReleasePointer();
            DiagnosticsOpen = open;
            DiscardInputs("시험 화면 전환");
            if (open)
                Tools.Reset();
            MaterialTrial.Stop();
            Haptics.Stop("시험 화면 전환");
            Torch.Stop("시험 화면 전환");
            audioOutput.PauseOutputs();
            var testHud = GetComponent<PhoneTestHud>();
            if (!testHud)
            {
                testHud = gameObject.AddComponent<PhoneTestHud>();
                testHud.app = this;
                testHud.scanTab = true;
            }
            testHud.enabled = open;
            UpdateHudVisibility();
        }

        public void TestHaptics(FloorMaterial material)
        {
            Pauses.Set(PauseReason.HapticTest, true);
            DiscardInputs("진동 시험");
            audioOutput.StopMovement();
            Haptics.Test(material);
        }

        public void UpdateHudVisibility()
        {
            hud.enabled = !BossActive && !Opening && !DiagnosticsOpen && (!Platform.ScansFloor || Simulation != null);
        }

        public void SetDiagnosticGameplay(bool running)
        {
            if (!DiagnosticsOpen)
                return;
            Pauses.Set(PauseReason.Diagnostics, !running);
            if (running)
            {
                MaterialTrial.Stop();
                Haptics.Stop("시험 중 게임 재개");
                Pauses.Set(PauseReason.HapticTest, false);
            }
            DiscardInputs("게임 진행 전환");
        }

        public void ToggleDiagnosticGameplay() =>
            SetDiagnosticGameplay(
                Pauses.Contains(PauseReason.Diagnostics)
                    || Pauses.Contains(PauseReason.MaterialTrial)
                    || Pauses.Contains(PauseReason.HapticTest)
            );

        public void Restart()
        {
            bool rerollBiomes = Simulation != null && Biomes != null;
            // Rebuilding scan candidates also calls Restart; only an actual round restart exits debug.
            if (Simulation != null)
                boardView.SetDebug(false);
            // A confirmed scan owns a fixed layout; a new round must not require unseen floor.
            bool keptConfirmedHoles = Platform.ScansFloor && FloorScanner.Frozen && Round?.PreparedHoles != null;
            if (MaterialTrial)
                MaterialTrial.Stop();
            if (Torch)
                Torch.Stop("새 판 준비");
            Tools.Reset();
            if (Depth)
                Depth.NewRound();
            if (Haptics)
                Haptics.Stop("새 판 준비");
            DiscardInputs("새 판 준비");
            lastInputCount = 0;
            LastInputLabel = "아직 수신한 입력이 없어요.";
            // The sensor markers belong to the round that just ended; TickSensors does not run before the next one starts.
            if (SensorView)
                SensorView.Clear();
            boardView.ClearRound();
            audioOutput.Silence();
            if (!fields.Restart(Platform.ScansFloor, arInput.BoardPlaced, FloorScanner.Frozen, LayoutSeed, Seed + roundNumber))
            {
                FloorScanner.EvaluatePlayArea(null, null);
                ApplyPrepared(null);
                return;
            }
            var holes = Round.PreparedHoles == null ? null : new List<Vector2>(Round.PreparedHoles).ToArray();
            FloorScanner.EvaluatePlayArea(Grid, holes);
            // PC prepares its field here (Awake → Restart); on the phone a confirmed layout is kept, so the layers are too.
            if (!Platform.ScansFloor)
                ApplyPrepared(Prepared);
            else if (!keptConfirmedHoles)
            {
                ApplyPrepared(null);
            }
            if (rerollBiomes && Prepared != null && Placement != null)
            {
                int retrySeed = Layers.NextSeed(false, LayoutSeed);
                Layers.Rebuild(Grid, Placement, retrySeed, true);
                // The rerolled layers become the prepared field: hiding the field and showing it again (a step back
                // on the start card) brings back these layers and the quests chosen for them, not the ones from
                // before the retry.
                Preparer.Adopt(
                    new PreparedField(
                        Grid,
                        holes,
                        Biomes,
                        Objects,
                        retrySeed,
                        Prepared.Spacing,
                        Prepared.EdgeMargin,
                        Prepared.Coverage,
                        Prepared.Score,
                        Prepared.Total,
                        "Retry biome shuffle"
                    )
                );
                ApplyPrepared(Prepared);
            }
            // A retry on the phone comes back to the start card, which goes on showing the field: its burrows, taken
            // off the floor with the round above, return to it.
            if (Platform.ScansFloor && Preparation != null && Preparation.FieldShown)
                ShowPrepared();
            // After the layers: the round judges biome visits against the biomes shown (a rebuilt layout included), not the prepared ones.
            Round.SetBiomes(Layers.ActiveBiomes);
            objectRuntime.Reset();
            soundSlot.Reset();
        }

        public bool StartRound()
        {
            if (Round != null && Round.Phase == RoundPhase.Ready && !Rules.CanStartHunt(Round))
                return false;
            if (
                Opening
                || (
                    Platform.ScansFloor
                    && (!arInput.Tracking || !InputReady || !Preparation.ScanConfirmed || !FloorScanner.PlayAreaReady)
                )
                || Round == null
                || !Round.Start()
            )
                return false;
            Capture.Remember(ActiveHuntMonster);
            roundNumber++;
            if (Preparer.CancelSearch())
                Debug.Log("[Field] search cancelled: the round started on the current layout");
            Debug.Log(
                $"[BoardSetup] game started: area={Grid.PlayableArea:F2}, holes={Simulation.Navigation.Holes.Count}"
            );
            if (!DiagnosticsOpen)
                Pauses.Set(PauseReason.Manual, false);
            if (Platform.ScansFloor)
            {
                FloorScanner.Freeze();
                FloorScanner.LogMaterialSummary(Grid, true);
            }
            UpdateHudVisibility();
            boardView.SetHoles(
                Simulation.Navigation.Holes,
                Simulation.TrapHole,
                settings.holeVisualDiameter * .5f,
                confirmedGround ?? Grid
            );
            HuntStarted?.Invoke(Round);
            return true;
        }
    }
}
