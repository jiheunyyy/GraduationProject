using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Quality breakdown of a burrow layout (expansion plan stage 2, 평가 항목). Each term is 0‥1.</summary>
    public struct HoleCandidateScore
    {
        /// <summary>Burrows spread around their centroid, not in a line or one corner.</summary>
        public float DirectionSpread;

        /// <summary>Routes between different burrow pairs do not share most of their cells.</summary>
        public float RouteVariety;

        /// <summary>Short and long routes both exist.</summary>
        public float LengthMix;

        /// <summary>The trap can be approached: it sits away from the middle and every burrow reaches it.</summary>
        public float TrapLure;

        /// <summary>The burrows use the field, not a small part of it.</summary>
        public float SpaceUse;

        /// <summary>Room for extras, known after the trial fit: biome patches and usable objects.</summary>
        public float Extras;

        public float Total(HoleScoreWeights w) =>
            (
                DirectionSpread * w.DirectionSpread
                + RouteVariety * w.RouteVariety
                + LengthMix * w.LengthMix
                + TrapLure * w.TrapLure
                + SpaceUse * w.SpaceUse
                + Extras * w.Extras
            )
            / Mathf.Max(.0001f, w.DirectionSpread + w.RouteVariety + w.LengthMix + w.TrapLure + w.SpaceUse + w.Extras);

        public override string ToString() =>
            $"spread {DirectionSpread:F2} variety {RouteVariety:F2} mix {LengthMix:F2} trap {TrapLure:F2} space {SpaceUse:F2} extras {Extras:F2}";
    }

    [System.Serializable]
    public struct HoleScoreWeights
    {
        public float DirectionSpread,
            RouteVariety,
            LengthMix,
            TrapLure,
            SpaceUse,
            Extras;
        public static HoleScoreWeights Default =>
            new HoleScoreWeights
            {
                DirectionSpread = 1,
                RouteVariety = 1,
                LengthMix = 1,
                TrapLure = 1,
                SpaceUse = 1,
                Extras = 1,
            };
    }

    /// <summary>
    /// One validated, scored layout the game can start on (expansion plan decision 5): the floor snapshot it was
    /// made on, the burrows, and the biomes and objects fitted to them. Immutable; the preview and the start use the
    /// same instance, and a new one replaces it only when it is valid.
    /// </summary>
    public sealed class PreparedField
    {
        public readonly FloorGrid Grid;
        public readonly Vector2[] Holes;
        public int HoleCount => Holes.Length;
        public readonly BiomeLayout Biomes;
        public readonly InteractiveObjectLayout Objects;
        public readonly int Seed;
        public readonly float Spacing,
            EdgeMargin;
        public readonly float Coverage;
        public readonly HoleCandidateScore Score;
        public readonly float Total;
        public readonly string Log;
        public readonly HolePlacementResult Placement;

        public PreparedField(
            FloorGrid grid,
            Vector2[] holes,
            BiomeLayout biomes,
            InteractiveObjectLayout objects,
            int seed,
            float spacing,
            float edgeMargin,
            float coverage,
            HoleCandidateScore score,
            float total,
            string log
        )
        {
            Grid = grid;
            Holes = (Vector2[])holes.Clone();
            Biomes = biomes;
            Objects = objects;
            Seed = seed;
            Spacing = spacing;
            EdgeMargin = edgeMargin;
            Coverage = coverage;
            Score = score;
            Total = total;
            Log = log ?? "";
            Placement = new HolePlacementResult(
                Holes,
                Holes.Length,
                spacing,
                edgeMargin,
                false,
                $"준비된 배치: 굴 {Holes.Length}개 · 점수 {total:F2}"
            );
        }

        public bool SameHolesAs(PreparedField other)
        {
            if (other == null || other.Holes.Length != Holes.Length)
                return false;
            for (int i = 0; i < Holes.Length; i++)
                if ((Holes[i] - other.Holes[i]).sqrMagnitude > .00000001f)
                    return false;
            return true;
        }

        public string Summary =>
            $"굴 {HoleCount}개 · 점수 {Total:F2} ({Score}) · 길 {Coverage:P0} · 패치 {Biomes?.Patches.Count ?? 0} · 오브젝트 {Objects?.Objects.Count ?? 0}{(Objects != null && Objects.Usable ? " usable" : "")}";
    }
}
