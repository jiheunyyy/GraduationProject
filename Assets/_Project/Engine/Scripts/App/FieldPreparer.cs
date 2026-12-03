using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>What stopped the field preparer's last attempt at a layout; None while it has one or is still looking.</summary>
    public enum PreparationFailure
    {
        None,
        AreaShort,
        SearchFailed,

        /// <summary>A "다시 배치" found only the layout already shown.</summary>
        SameLayout,
    }

    /// <summary>
    /// Keeps the one guaranteed layout the game can start on (expansion plan decisions 2, 5, 6, 7) while the floor is
    /// still being scanned. Each snapshot asks for the count its area allows; a search runs to completion on the
    /// snapshot it started with, a few milliseconds per frame, and its result is re-checked against the latest floor
    /// before it becomes the prepared field. The prepared field only ever grows in burrow count and is replaced only
    /// by a valid one; "다시 배치" is a search with a new seed on the same count.
    /// </summary>
    public sealed class FieldPreparer
    {
        readonly GameSettings settings;
        public PreparedField Prepared { get; private set; }
        public int PreparedCount => Prepared?.HoleCount ?? 0;

        /// <summary>Burrow count the current area allows (decision 1); may be above PreparedCount while that layout is still being searched.</summary>
        public int TargetCount { get; private set; }
        public bool Searching => job != null && !job.Done;
        public int SearchingCount => Searching ? job.Count : 0;

        /// <summary>What stopped the last attempt, for code to tell apart; LastFailure is its wording.</summary>
        public PreparationFailure LastFailureKind { get; private set; }
        public string LastFailure { get; private set; }
        public string Status { get; private set; } = "";
        public int Searches { get; private set; }
        public int Revalidations { get; private set; }
        public double LastSearchMs { get; private set; }
        public IReadOnlyList<HoleCandidateReport> LastReports => lastReports;
        IReadOnlyList<HoleCandidateReport> lastReports = new HoleCandidateReport[0];
        HoleCandidateSearch job;
        FloorGrid jobGrid;
        bool jobIsReshuffle;
        int jobSeed;
        FloorGrid failedGrid;
        int failedCount;
        int attempt;

        // A revalidation that passed on this floor need not run again until the floor changes.
        FloorGrid validatedOn;
        PreparedField validatedField;

        public FieldPreparer(GameSettings settings)
        {
            this.settings = settings;
        }

        public void Reset()
        {
            Prepared = null;
            job = null;
            jobGrid = null;
            failedGrid = null;
            SetFailure(PreparationFailure.None);
            Status = "";
            TargetCount = 0;
        }

        /// <summary>
        /// Makes a field the prepared one without a search. A retry keeps the burrows and rerolls what lies between
        /// them; from then on that is the field the session shows, hides and starts on.
        /// </summary>
        public void Adopt(PreparedField field)
        {
            Prepared = field;
            SetFailure(PreparationFailure.None);
        }

        /// <summary>
        /// Drops a running search (reshuffle or growth) without touching the prepared field. Called when a round starts:
        /// a search left waiting would resume on the next preparation screen and swap the layout under a "same field" retry.
        /// </summary>
        public bool CancelSearch()
        {
            if (job == null)
                return false;
            job = null;
            jobGrid = null;
            if (Prepared != null)
                Status = $"굴 {PreparedCount}개 준비 완료";
            return true;
        }

        /// <summary>
        /// One frame of preparation on the latest floor: re-checks the prepared field, advances a running search by
        /// budgetMs, applies or discards its result, and starts the next search when the area allows more burrows.
        /// Returns true when the prepared field changed this call.
        /// </summary>
        public bool Update(FloorGrid latest, int seedBase, double budgetMs, bool allowGrow = true)
        {
            bool changed = false;
            if (latest == null)
            {
                TargetCount = 0;
                return false;
            }
            TargetCount = settings.HoleRule.CountFor(latest.PlayableArea);
            // A prepared field made on an older snapshot must still hold on this one (observations only add floor, but the area lock can trim it).
            if (
                Prepared != null
                && !ReferenceEquals(Prepared.Grid, latest)
                && !(ReferenceEquals(validatedOn, latest) && ReferenceEquals(validatedField, Prepared))
            )
            {
                Revalidations++;
                string why = HoleCandidateSearch.Revalidate(
                    Prepared,
                    latest,
                    settings.RevalidationSettings(Prepared, latest.PlayableArea)
                );
                if (why != null)
                {
                    Debug.Log($"[Field] prepared layout no longer valid on the latest floor: {why}");
                    Prepared = null;
                    changed = true;
                }
                else
                {
                    validatedOn = latest;
                    validatedField = Prepared;
                }
            }
            if (job != null)
            {
                if (!job.Done && budgetMs > 0)
                    job.Step(budgetMs); // budget 0: apply a finished search, start nothing (a second step in one frame)
                if (job.Done)
                    changed |= Complete(latest);
            }
            if (job == null)
            {
                int wanted = Mathf.Max(TargetCount, PreparedCount);
                bool need = allowGrow && wanted >= HoleCountRule.FirstCount && wanted > PreparedCount;
                bool retry = !ReferenceEquals(failedGrid, latest) || failedCount != wanted;
                if (need && retry)
                    Start(latest, wanted, seedBase, false);
            }
            Status =
                Searching ? $"굴 {job.Count}개 배치 확인 중 ({job.CandidatesTried}/{settings.holeCandidates})"
                : Prepared != null
                    ? (
                        TargetCount > PreparedCount
                            ? $"굴 {PreparedCount}개 준비 완료 · {TargetCount}개는 바닥이 더 필요해요"
                            : $"굴 {PreparedCount}개 준비 완료"
                    )
                : TargetCount < HoleCountRule.FirstCount ? "바닥이 더 필요해요"
                : LastFailure ?? "굴 자리를 고르는 중이에요";
            return changed;
        }

        /// <summary>"다시 배치": same floor, same count, another seed. The old field stays until the new one is valid.</summary>
        public bool Reshuffle(FloorGrid latest, int seedBase)
        {
            if (latest == null || Prepared == null || Searching)
                return false;
            Start(latest, Prepared.HoleCount, seedBase, true);
            return true;
        }

        /// <summary>PC and tests: the whole search at once on this floor.</summary>
        public PreparedField RunNow(FloorGrid grid, int seedBase)
        {
            Prepared = null;
            job = null;
            failedGrid = null;
            if (grid == null)
                return null;
            TargetCount = settings.HoleRule.CountFor(grid.PlayableArea);
            if (TargetCount < HoleCountRule.FirstCount)
            {
                SetFailure(PreparationFailure.AreaShort, "면적 부족");
                return null;
            }
            Start(grid, TargetCount, seedBase, false);
            job.RunNow();
            Complete(grid);
            return Prepared;
        }

        void SetFailure(PreparationFailure kind, string wording = null)
        {
            LastFailureKind = kind;
            LastFailure = wording;
        }

        void Start(FloorGrid grid, int count, int seedBase, bool reshuffle)
        {
            attempt++;
            jobSeed = seedBase + attempt * 7919;
            jobGrid = grid;
            jobIsReshuffle = reshuffle;
            Searches++;
            var s = settings.SearchSettings(grid.PlayableArea, count);
            job = new HoleCandidateSearch(
                grid,
                count,
                jobSeed,
                s,
                settings.biomeDefinitions,
                settings.BiomeRules,
                settings.biomesEnabled,
                settings.objectDefinitions,
                settings.ObjectRules,
                settings.objectsEnabled
            );
        }

        bool Complete(FloorGrid latest)
        {
            var finished = job;
            job = null;
            LastSearchMs = finished.ElapsedMs;
            lastReports = finished.Reports;
            var result = finished.Result;
            if (result == null)
            {
                SetFailure(PreparationFailure.SearchFailed, finished.FailureReason);
                failedGrid = jobGrid;
                failedCount = finished.Count;
                Debug.Log(
                    $"[Field] search for {finished.Count} burrows failed on snapshot ({jobGrid.PlayableArea:F1} ㎡): {finished.FailureReason}"
                );
                return false;
            }
            if (!ReferenceEquals(jobGrid, latest))
            {
                string why = HoleCandidateSearch.Revalidate(
                    result,
                    latest,
                    settings.RevalidationSettings(result, latest.PlayableArea)
                );
                if (why != null)
                {
                    Debug.Log($"[Field] result discarded on the latest floor: {why}");
                    failedGrid = null;
                    return false;
                }
                validatedOn = latest;
                validatedField = result;
            }
            if (!jobIsReshuffle && result.HoleCount < PreparedCount)
                return false;
            if (jobIsReshuffle && Prepared != null && result.SameHolesAs(Prepared))
            {
                SetFailure(PreparationFailure.SameLayout, "같은 배치");
                return false;
            }
            Prepared = result;
            SetFailure(PreparationFailure.None);
            failedGrid = null;
            Debug.Log($"[Field] prepared {result.Summary} · {result.Log} · {LastSearchMs:F0} ms");
            return true;
        }
    }
}
