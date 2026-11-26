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

        public bool TryBeginCapturedBattle()
        {
            if (
                BossActive
                || Round == null
                || Round.Phase != RoundPhase.Won
                || ReferenceEquals(capturedBattleRound, Round)
                || !capturedMonster
            )
                return false;
            if (CapturedBattleHold != null && CapturedBattleHold(Round))
                return false;
            // One attempt per captured round. A failed attempt (invalid combat data) is logged once and the
            // round continues to the ordinary result screen instead of retrying every frame.
            capturedBattleRound = Round;
            bool started = false;
            try
            {
                started = Boss.BeginCaptured(capturedMonster, Round.RoundId);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
            if (!started)
            {
                try
                {
                    CapturedBattleUnavailable?.Invoke(Round.RoundId);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                }
            }
            return started;
        }

        /// <summary>Verification: put the session back on the given hunt target asset (a fresh runtime copy, fully rebound).</summary>
        public void RestoreHuntTarget(MonsterDefinition original)
        {
            if (!original)
                throw new System.ArgumentNullException(nameof(original));
            settings.ReplaceHuntTarget(original);
            BindHuntMonster();
            reselectMonster = true;
        }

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
            if (Desktop)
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
            if (!Desktop)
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
            if (!Desktop)
                ArSession.enabled = true;
        }

        public void BeginScanning()
        {
            Lighting.BeginScanMeasurement();
            // A new scan may bring a new monster. PC has no confirmation step, so its prepared field is rebuilt here.
            reselectMonster = true;
            if (Desktop && SelectMonster != null && Round != null && Round.Phase == RoundPhase.Ready)
                Restart();
            Opening = false;
            DiscardInputs("스캔 시작");
            Pauses.Set(PauseReason.Manual, false);
            if (!Desktop && !ArSession.enabled)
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
            if (Desktop)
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

        public void UpdateHudVisibility()
        {
            hud.enabled = !BossActive && !Opening && !DiagnosticsOpen && (Desktop || Simulation != null);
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
            bool keptConfirmedHoles = !Desktop && FloorScanner.Frozen && Round?.PreparedHoles != null;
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
            if (!fields.Restart(Desktop, arInput.BoardPlaced, FloorScanner.Frozen, LayoutSeed, Seed + roundNumber))
            {
                FloorScanner.EvaluatePlayArea(null, null);
                ClearLayers();
                return;
            }
            var holes = Round.PreparedHoles == null ? null : new List<Vector2>(Round.PreparedHoles).ToArray();
            FloorScanner.EvaluatePlayArea(Grid, holes);
            // PC prepares its field here (Awake → Restart); on the phone a confirmed layout is kept, so the layers are too.
            if (Desktop)
                ApplyPrepared(Prepared);
            else if (!keptConfirmedHoles)
            {
                ApplyPrepared(null);
            }
            if (rerollBiomes && Prepared != null && Placement != null)
            {
                int retrySeed = LayoutSeed + ++biomeShuffle * 31;
                RebuildLayers(Grid, Placement, retrySeed, true);
                var field = new PreparedField(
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
                );
                Quests = settings.questsEnabled
                    ? QuestSet.Select(Capabilities(field), retrySeed ^ 0x9E57, database: settings.questDatabase)
                    : new QuestSet(System.Array.Empty<Quest>(), retrySeed);
            }
            // After the layers: the round judges biome visits against the biomes shown (a rebuilt layout included), not the prepared ones.
            Round.SetBiomes(biomesEnabled ? Biomes : null);
            objectRuntime.Reset();
            soundSlot.Reset();
        }

        public bool StartRound()
        {
            if (Round != null && Round.Phase == RoundPhase.Ready && CanStartHunt != null && !CanStartHunt(Round))
                return false;
            if (
                Opening
                || (
                    !Desktop
                    && (!arInput.Tracking || !InputReady || !Preparation.ScanConfirmed || !FloorScanner.PlayAreaReady)
                )
                || Round == null
                || !Round.Start()
            )
                return false;
            if (capturedMonster)
                capturedMonster.ReleaseRuntimeCopy();
            capturedMonster = activeHuntMonster.CreateRuntimeCopy();
            roundNumber++;
            if (Preparer.CancelSearch())
                Debug.Log("[Field] search cancelled: the round started on the current layout");
            Debug.Log(
                $"[BoardSetup] game started: area={Grid.PlayableArea:F2}, holes={Simulation.Navigation.Holes.Count}"
            );
            if (!DiagnosticsOpen)
                Pauses.Set(PauseReason.Manual, false);
            if (!Desktop)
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
