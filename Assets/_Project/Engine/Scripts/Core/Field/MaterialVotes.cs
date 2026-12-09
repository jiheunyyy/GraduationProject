using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Confirmation thresholds of the per-cell material vote (plan stage 2).</summary>
    public readonly struct MaterialVoteRule
    {
        public readonly int Window,
            MinimumVotes;
        public readonly float TopShare,
            Margin,
            MinimumWeight;

        public MaterialVoteRule(int window, int minimumVotes, float topShare, float margin, float minimumWeight)
        {
            Window = Mathf.Max(1, window);
            MinimumVotes = Mathf.Max(1, minimumVotes);
            TopShare = topShare;
            Margin = margin;
            MinimumWeight = minimumWeight;
        }

        public static MaterialVoteRule Default => new MaterialVoteRule(8, 3, .6f, .2f, 1f);
    }

    /// <summary>
    /// How a cell's colour vote stands. NoVote: the cell was seen but no reading of it could vote (a busy pattern,
    /// too dark, blown out). FewVotes: fewer readings than a decision needs. Weak: enough readings, but so unsure
    /// that their weights do not add up. Split: the readings disagree (no clear leader, or too close a runner-up).
    /// </summary>
    public enum VoteOutcome
    {
        Decided,
        NoVote,
        FewVotes,
        Weak,
        Split,
    }

    /// <summary>
    /// Ring buffer of the last N (material, confidence) votes of one cell. The window makes early misreads fall out
    /// instead of hardening; confirmation needs enough votes, a clear leader and a clear gap to the runner-up.
    /// </summary>
    public sealed class MaterialVotes
    {
        static readonly int MaterialCount = FloorMaterials.Count;
        readonly FloorMaterial[] materials;
        readonly float[] weights;
        int next,
            count;

        public MaterialVotes(int window)
        {
            materials = new FloorMaterial[window];
            weights = new float[window];
        }

        public int Count => count;

        public void Add(FloorMaterial material, float weight)
        {
            materials[next] = material;
            weights[next] = Mathf.Max(0, weight);
            next = (next + 1) % materials.Length;
            if (count < materials.Length)
                count++;
        }

        /// <summary>Score per material over the window (sum of weights), top two and totals for the decision.</summary>
        public void Tally(float[] scores, out float total)
        {
            Array.Clear(scores, 0, scores.Length);
            total = 0;
            for (int i = 0; i < count; i++)
            {
                scores[(int)materials[i]] += weights[i];
                total += weights[i];
            }
        }

        public FloorMaterial? Decide(MaterialVoteRule rule, out float confidence)
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            confidence = 0;
            if (count < rule.MinimumVotes || total < rule.MinimumWeight || total <= 0)
                return null;
            int best = 0,
                second = -1;
            for (int m = 1; m < scores.Length; m++)
                if (scores[m] > scores[best])
                    best = m;
            for (int m = 0; m < scores.Length; m++)
                if (m != best && (second < 0 || scores[m] > scores[second]))
                    second = m;
            float share = scores[best] / total,
                gap = (scores[best] - (second < 0 ? 0 : scores[second])) / total;
            if (share < rule.TopShare || gap < rule.Margin)
                return null;
            // Average confidence of the winning votes, scaled by how decisive the vote was.
            int winners = 0;
            for (int i = 0; i < count; i++)
                if (materials[i] == (FloorMaterial)best)
                    winners++;
            confidence = Mathf.Clamp01(scores[best] / Mathf.Max(1, winners)) * share;
            return (FloorMaterial)best;
        }

        /// <summary>Why this cell has no decision (Decided when it has one): the first rule of Decide that fails.</summary>
        public VoteOutcome Outcome(MaterialVoteRule rule)
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            if (count < rule.MinimumVotes)
                return VoteOutcome.FewVotes;
            if (total < rule.MinimumWeight || total <= 0)
                return VoteOutcome.Weak;
            return Decide(rule, out _).HasValue ? VoteOutcome.Decided : VoteOutcome.Split;
        }

        /// <summary>Top two (material, share) for diagnostics.</summary>
        public (FloorMaterial? first, float firstShare, FloorMaterial? second, float secondShare) Top()
        {
            var scores = new float[MaterialCount];
            Tally(scores, out float total);
            if (total <= 0)
                return (null, 0, null, 0);
            int best = 0;
            for (int m = 1; m < scores.Length; m++)
                if (scores[m] > scores[best])
                    best = m;
            int second = -1;
            for (int m = 0; m < scores.Length; m++)
                if (m != best && scores[m] > 0 && (second < 0 || scores[m] > scores[second]))
                    second = m;
            return (
                (FloorMaterial)best,
                scores[best] / total,
                second < 0 ? (FloorMaterial?)null : (FloorMaterial)second,
                second < 0 ? 0 : scores[second] / total
            );
        }
    }
}
