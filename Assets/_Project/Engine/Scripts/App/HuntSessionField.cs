using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>From a scanned floor to a field to play on: preparing it over several frames, showing and confirming it.</summary>
    public sealed partial class HuntSession
    {
        /// <summary>
        /// Builds the virtual layers for a fixed field + burrow layout. Called wherever that pair is settled: phone
        /// confirm, phone re-layout after confirm, PC Restart. Same grid and layout → kept as it is.
        /// </summary>
        /// <summary>Shows the layers a prepared field already carries (data computed during the search; nothing is recomputed here).</summary>
        void ApplyPrepared(PreparedField field)
        {
            if (field == null)
            {
                ClearLayers();
                appliedField = null;
                Quests = null;
                return;
            }
            if (ReferenceEquals(appliedField, field))
                return;
            appliedField = field;
            biomesPlacementFor = field.Placement;
            Quests = settings.questsEnabled
                ? QuestSet.Select(Capabilities(field), field.Seed ^ 0x9E57, database: settings.questDatabase)
                : new QuestSet(System.Array.Empty<Quest>(), field.Seed);
            Debug.Log($"[Quest] {string.Join(" / ", (object[])Quests.Quests)}");
            Biomes = field.Biomes;
            Objects = field.Objects;
            objectRuntime.Reset();
            BiomeView.Show(
                field.Grid,
                Biomes,
                BiomeLift,
                biomesEnabled,
                settings.biomeFeatherWidth,
                DecorationBlocked,
                settings.biomeDecorations,
                confirmedGround
            );
            ObjectView.Show(Objects, BiomeLift, objectsEnabled, confirmedGround ?? field.Grid);
            ObjectView.ResetClocks();
            objectRuntime.Present(0);
            soundSlot.Reset();
        }

        HuntRules Rules(int holes) => settings.CreateHuntRules(holes);

        /// <summary>
        /// Pick a new random burrow layout on the current field. While scanning the preview simply re-rolls; on a
        /// confirmed field only a layout whose holes and routes are still scanned enough (requiredRouteCoverage) replaces the old one.
        /// </summary>
        public bool ShuffleLayout()
        {
            if (Grid == null || Round != null && Round.Phase != RoundPhase.Ready)
                return false;
            layoutShuffle++;
            if (Desktop)
            {
                Preparer.RunNow(Grid, LayoutSeed);
                Restart();
                return true;
            }
            // Same floor, same count, another seed; the search runs over the next frames and only a valid, different
            // layout replaces the current one (decision 7). Works while scanning and on a confirmed field alike.
            return Preparer.Reshuffle(Grid, LayoutSeed);
        }

        /// <summary>New observations: take the snapshot and let the preparer work on it (the search itself runs per frame in StepPreparer).</summary>
        public void PrepareScannedBoard(bool resetLayout = false)
        {
            if (Desktop || !arInput.Tracking || FloorScanner.Frozen)
                return;
            Grid = FloorScanner.RefreshSnapshot();
            if (Grid != null && settings.virtualMaterialZones)
                Grid = Grid.WithVirtualMaterials();
            else if (Grid != null && settings.materialSmoothingRadius > 0)
                Grid = Grid.WithSmoothedMaterials(settings.materialSmoothingRadius);
            FloorScanner.LogMaterialSummary(Grid);
            var viewClock = System.Diagnostics.Stopwatch.StartNew();
            boardView.SetGrid(Grid);
            Lighting.SetGrid(Grid);
            viewClock.Stop();
            pendingViewMs = viewClock.Elapsed.TotalMilliseconds;
            if (resetLayout)
                Preparer.Reset();
            StepPreparer();
        }

        /// <summary>
        /// One frame of field preparation while scanning (expansion stage 2): advances the candidate search by the
        /// budget, and when the guaranteed layout changes, rebuilds the round on it and shows it.
        /// </summary>
        void StepPreparer()
        {
            if (Desktop || Grid == null)
                return;
            // A second step in the same frame (a direct PrepareScannedBoard from 게임 시작 or the scan panel) applies the
            // snapshot but spends no search budget, and its time joins the frame's total: one frame, one count.
            bool sameFrame = Time.frameCount == preparerFrame;
            preparerClock.Restart();
            try
            {
                StepPreparerCore(sameFrame ? 0 : settings.holeSearchBudgetMs);
            }
            finally
            {
                // The snapshot's mesh work (board view, lighting) done just before this step belongs to the same frame.
                preparerClock.Stop();
                double ms = preparerClock.Elapsed.TotalMilliseconds + pendingViewMs;
                pendingViewMs = 0;
                if (sameFrame)
                    PreparerFrameMs += ms;
                else
                {
                    preparerFrame = Time.frameCount;
                    preparerFrameSlow = false;
                    PreparerFrameMs = ms;
                    PreparerFrames++;
                }
                if (PreparerFrameMs > PreparerFrameMaxMs)
                    PreparerFrameMaxMs = PreparerFrameMs;
                // Every frame over the budget line counts, not just a new maximum: repeated stutter must be visible.
                if (PreparerFrameMs > PreparerSlowFrameMs && !preparerFrameSlow)
                {
                    preparerFrameSlow = true;
                    PreparerSlowFrames++;
                    if (Time.unscaledTime >= nextSlowFrameLog)
                    {
                        nextSlowFrameLog = Time.unscaledTime + 2;
                        Debug.Log(
                            $"[Field] slow preparation frame {PreparerFrameMs:F1} ms · over {PreparerSlowFrameMs:F0} ms {PreparerSlowFrames}/{PreparerFrames} frames · max {PreparerFrameMaxMs:F1} ms (search {Preparer.SearchingCount}, revalidations {Preparer.Revalidations})"
                        );
                    }
                }
            }
        }

        void StepPreparerCore(double budgetMs)
        {
            bool changed = fields.Step(LayoutSeed, Seed + roundNumber, budgetMs, FloorScanner.Frozen, biomesEnabled);
            // Coverage of the prepared routes on the latest floor: once per (latest floor, field).
            if (!ReferenceEquals(coverageGrid, Grid) || !ReferenceEquals(coverageField, Prepared))
            {
                coverageGrid = Grid;
                coverageField = Prepared;
                FloorScanner.EvaluatePlayArea(Grid, Prepared?.Holes);
            }
            // While scanning the burrows stay hidden (decision 4); a confirmed field shows every change at once.
            if (changed && FloorScanner.Frozen && Preparation.FieldShown)
                ShowPrepared();
        }

        /// <summary>A scan-time round is rebuilt only when the field it stands on changed, never because the latest floor grew (review fix 4).</summary>
        public static bool RoundStale(
            FloorGrid roundGrid,
            FloorGrid fieldGrid,
            PreparedField before,
            PreparedField now
        ) => FieldLifecycle.IsStale(roundGrid, fieldGrid, before, now);

        /// <summary>Flow HUD: the scan has new observations; the next Update applies a snapshot before stepping the preparer.</summary>
        public void RequestSnapshot() => snapshotRequested = true;

        /// <summary>The prepared field (burrows, biomes, objects) on the floor: shown by the start card, not before (device test 2026-10-31).</summary>
        public void ShowPrepared()
        {
            boardView.ClearRound();
            if (Prepared != null)
                boardView.SetHoles(Prepared.Holes, -1, settings.holeVisualDiameter * .5f, confirmedGround ?? Grid);
            ApplyPrepared(Prepared);
        }

        /// <summary>Back to scanning: the burrows and layers leave the floor again (the prepared field itself is kept).</summary>
        public void HideBoardForScan()
        {
            boardView.ClearRound();
            ApplyPrepared(null);
        }

        /// <summary>결정 on the scan card: the shown prepared field is frozen as the game board (preview and start share it).</summary>
        public bool ConfirmShownBoard(PreparedField shown)
        {
            if (
                Desktop
                || !arInput.Tracking
                || FloorScanner.Frozen
                || shown == null
                || Grid == null
                || Round == null
                || !Round.CanStart
            )
                return false;
            if (!ReferenceEquals(shown, Prepared))
                return false;
            string why = HoleCandidateSearch.Revalidate(
                shown,
                Grid,
                settings.RevalidationSettings(shown, Grid.PlayableArea)
            );
            if (why != null)
            {
                Debug.Log("[Field] confirm refused: " + why);
                return false;
            }
            FloorScanner.EvaluatePlayArea(Grid, shown.Holes);
            if (
                FloorScanner.PlayCoverage < settings.requiredRouteCoverage
                || Grid.PlayableArea + .0001f < settings.minimumArea
            )
                return false;
            // The game board is the snapshot the layout was made on (decision 5): burrows, biomes, speed, sound and
            // visits all read one grid. Newer floor is only used again by the next re-validation or re-placement.
            confirmedGround = FloorScanner.RefreshSnapshot() ?? Grid;
            fields.Confirm(shown, Seed + roundNumber, biomesEnabled);
            boardView.SetGrid(Grid);
            Lighting.SetGrid(Grid);
            Lighting.LockMeasurement();
            FloorScanner.FreezeSnapshot(Grid);
            // The field itself stays off the floor through the word step; the start card shows it (ShowPrepared).
            boardView.ClearRound();
            ApplyPrepared(null);
            return true;
        }

        public void NewScan()
        {
            if (Desktop)
                return;
            confirmedGround = null;
            boardView.SetDebug(false);
            Preparation.Reset();
            // Keep the established AR map and floor origin: a new scan only discards game observations.
            arInput.HidePlanes();
            boardView.ClearScanProgress();
            Debug.Log("[FloorScan] reset observations; keeping AR session and board anchor");
            Grid = null;
            boardView.SetGrid(null);
            Lighting.SetGrid(null);
            ClearLayers();
            FloorScanner.ResetScan();
            Depth.ClearBaseline();
            Restart();
        }
    }
}
