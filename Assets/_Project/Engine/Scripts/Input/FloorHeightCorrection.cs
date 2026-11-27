using System;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ArHunt
{
    /// <summary>Owns depth-floor stability, delayed following and asynchronous anchor correction.</summary>
    public sealed class FloorHeightCorrection
    {
        readonly ArInputAdapter input;
        readonly Func<bool> frozen,
            alive;
        readonly Func<float> collectedArea,
            delaySeconds;
        readonly Action<float> rebase,
            softRebase;

        public FloorHeightCorrection(
            ArInputAdapter input,
            Func<bool> frozen,
            Func<bool> alive,
            Func<float> area,
            Func<float> delay,
            Action<float> rebase,
            Action<float> softRebase
        )
        {
            this.input = input;
            this.frozen = frozen;
            this.alive = alive;
            collectedArea = area;
            delaySeconds = delay;
            this.rebase = rebase;
            this.softRebase = softRebase;
        }

        public FloorHeightEstimator Estimator => floorEstimator;
        public bool Correcting => correctingFloor;
        public int DepthFrames => depthFloorFrames;
        public string DepthReason => depthFloorReason;
        public int Shifts => boardShifts;
        public bool FollowReady => FollowAllowed;

        public void Reset()
        {
            scanGeneration++;
            boardShifts = 0;
            ResetEvidence();
        }

        public void Invalidate()
        {
            scanGeneration++;
            ResetEvidence();
        }

        public void ResetEvidence()
        {
            floorEstimator.Reset();
            DepthFloor = null;
            depthFloorFrames = 0;
            firstFrameAt = double.NaN;
        }

        public void MarkFrame(double now)
        {
            if (double.IsNaN(firstFrameAt))
                firstFrameAt = now;
        }

        int scanGeneration;
        readonly FloorHeightEstimator floorEstimator = new FloorHeightEstimator();

        // Largest soft correction: beyond it the board is on another surface and must be re-placed instead.
        const float FloorFollowLimit = .15f;
        int boardShifts;
        bool correctingFloor;
        double nextFloorCorrection;

        // Time of the first processed depth frame of this scan; the soft correction waits floorFollowDelaySeconds after it.
        double firstFrameAt = double.NaN;

        // Depth floor relative to the board, measured every frame over a wide range (FloorHeightEstimator.TryWideFloor):
        // it both vets the "lower plane" shift and, when it stays far off the board, moves the board onto it.
        public float? DepthFloor { get; private set; }
        int depthFloorFrames;
        float depthFloorReference;
        string depthFloorReason = "no-measurement";
        const int DepthRelocateFrames = 10;
        const float DepthRelocateJitter = .05f,
            DepthPlaneTolerance = .2f;
        double nextRejectLog;
        bool FollowAllowed =>
            !double.IsNaN(firstFrameAt) && Time.realtimeSinceStartupAsDouble - firstFrameAt >= delaySeconds();

        /// <summary>Per frame, after the depth points were added: the wide depth floor and how long it has disagreed with the board.</summary>
        public void MeasureDepthFloor()
        {
            if (floorEstimator.TryWideFloor(out float height))
            {
                DepthFloor = height;
                ObserveDepthHeight(height);
            }
            else
            {
                DepthFloor = null;
                depthFloorFrames = 0;
                depthFloorReason = "no-measurement";
            }
        }

        public void ObserveDepthHeight(float height)
        {
            if (depthFloorFrames > 0 && Mathf.Abs(height - depthFloorReference) <= DepthRelocateJitter)
            {
                depthFloorFrames++;
                depthFloorReason = "stable";
            }
            else
            {
                depthFloorReason = depthFloorFrames > 0 ? "height-changed" : "first-sample";
                depthFloorFrames = 1;
                depthFloorReference = height;
            }
        }

        public async System.Threading.Tasks.Task CorrectFloor()
        {
            if (!alive() || frozen() || correctingFloor || input.Placing || !input.BoardPlaced)
                return;
            // ARCore's floor height settles over the first minutes; follow small drift at any time without
            // clearing the scan, otherwise the floor leaves the height tolerance and the scan stalls.
            // Depth from motion is biased for the first seconds (device log 2026-10-31: a -14 cm follow at 5 s left the
            // converged floor 7 cm above the board for the rest of the scan), so the first follow waits.
            float offset = input.FloorOffset;
            if (FollowAllowed && floorEstimator.TryFollow(ref offset, FloorFollowLimit, out float step))
            {
                input.FloorOffset = offset;
                softRebase(step);
                // The frame count for relocating the anchor belongs to the old board coordinates.
                DepthFloor = null;
                depthFloorFrames = 0;
                depthFloorReason = "board-moved";
                DeviceLog.Detail(
                    $"[FloorScan] floor followed {step * 100:+0.0;-0.0}cm, offset {offset * 100:+0.0;-0.0}cm; planes:{input.PlaneSummary()}"
                );
                return;
            }
            if (boardShifts >= 3 || Time.realtimeSinceStartupAsDouble < nextFloorCorrection)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            // 1. The depth points put the floor well off the board for a while: re-anchor the board there (onto the AR
            //    plane at that height when one exists). Device log 2026-10-31: a phantom plane had pulled the board
            //    0.74 m under the real floor; only the depth could say so. Allowed at any scanned area, since nothing
            //    is collected while the board is wrong anyway; it waits like the soft follow for the depth to converge.
            if (
                FollowAllowed
                && DepthFloor.HasValue
                && depthFloorFrames >= DepthRelocateFrames
                && Mathf.Abs(DepthFloor.Value) > FloorFollowLimit
            )
            {
                float move = DepthFloor.Value + offset; // anchor-relative: the board is anchor + FloorOffset
                var target = input.PlaneNearHeight(input.AnchorY + move, DepthPlaneTolerance);
                if (target)
                    move = target.transform.position.y - input.AnchorY;
                await Shift(
                    move,
                    target,
                    $"re-anchored onto the depth floor {DepthFloor.Value * 100:+0;-0}cm ({(target ? "plane y=" + target.transform.position.y.ToString("F2") : "free anchor")})"
                );
                return;
            }
            // 2. A large settled AR plane well below the board means it was placed on furniture: move down onto that
            //    plane. This is allowed only early on, and only when the depth floor agrees
            //    with that plane (within the soft-follow limit): ARCore also reports phantom planes far below the floor.
            if (
                !FollowAllowed
                || depthFloorFrames < DepthRelocateFrames
                || collectedArea() >= 1f
                || !input.LowerFloorBelowBoard(out float dy, out var plane)
            )
                return;
            if (!DepthFloor.HasValue || Mathf.Abs(dy - offset - DepthFloor.Value) > FloorFollowLimit)
            {
                if (now >= nextRejectLog)
                {
                    nextRejectLog = now + 3;
                    Debug.Log(
                        $"[FloorScan] lower plane {dy:F2}m below the anchor rejected: depth floor {(DepthFloor.HasValue ? (DepthFloor.Value + offset).ToString("+0.00;-0.00") + "m" : "unknown")}; planes:{input.PlaneSummary()}"
                    );
                }
                return;
            }
            await Shift(dy, plane, $"moved {dy:F3}m onto the lower floor plane (depth floor agrees)");
        }

        /// <summary>Moves the board anchor while retaining observed cells; stale scan generations cannot commit.</summary>
        async System.Threading.Tasks.Task Shift(float dy, ARPlane plane, string why)
        {
            correctingFloor = true;
            nextFloorCorrection = Time.realtimeSinceStartupAsDouble + 3;
            int shifts = boardShifts + 1;
            try
            {
                int generation = scanGeneration;
                float previousY = input.boardRoot.position.y;
                if (!await input.ShiftBoardAsync(dy, () => alive() && scanGeneration == generation && !frozen(), plane))
                {
                    if (scanGeneration == generation)
                        ResetEvidence();
                    return;
                }
                if (!alive() || scanGeneration != generation)
                    return;
                rebase(input.boardRoot.position.y - previousY);
                boardShifts = shifts;
                Debug.Log($"[FloorScan] board {why}; shifts={shifts}");
            }
            finally
            {
                correctingFloor = false;
            }
        }
    }
}
