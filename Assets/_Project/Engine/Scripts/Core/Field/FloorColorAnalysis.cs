using UnityEngine;

namespace ArHunt.Core
{
    public enum FloorBrightness
    {
        Dark,
        Normal,
        Bright,
    }

    /// <summary>Extra thresholds of the stage-2 analysis on top of the HSV rule (FloorColorRule).</summary>
    public readonly struct FloorAnalysisRule
    {
        /// <summary>In Bright frames a pixel at least this bright and at most this saturated is suspected blown out.</summary>
        public readonly float BlownValue,
            BlownSaturation;

        /// <summary>Confidence multiplier when the frame is not Normal.</summary>
        public readonly float OffNormalConfidence;

        public FloorAnalysisRule(float blownValue, float blownSaturation, float offNormalConfidence)
        {
            BlownValue = blownValue;
            BlownSaturation = blownSaturation;
            OffNormalConfidence = offNormalConfidence;
        }

        public static FloorAnalysisRule Default => new FloorAnalysisRule(.95f, .08f, .7f);
    }

    /// <summary>Classification plus how sure it is. Material null = cannot classify (blown out, black, unusable).</summary>
    public readonly struct FloorColorVerdict
    {
        public readonly FloorMaterial? Material;
        public readonly float Confidence;
        public readonly string Reason;

        public FloorColorVerdict(FloorMaterial? material, float confidence, string reason)
        {
            Material = material;
            Confidence = Mathf.Clamp01(confidence);
            Reason = reason;
        }

        public bool Known => Material.HasValue;
    }

    /// <summary>
    /// Frame brightness level with hysteresis: entering Dark/Bright needs a stronger reading than leaving it, so the
    /// level does not flicker around a boundary.
    /// </summary>
    public sealed class BrightnessTracker
    {
        public float DarkEnter = .18f,
            DarkExit = .24f,
            BrightEnter = .76f,
            BrightExit = .70f;
        public FloorBrightness Level { get; private set; } = FloorBrightness.Normal;
        public float Luminance { get; private set; } = float.NaN;

        public FloorBrightness Update(float luminance)
        {
            Luminance = luminance;
            if (float.IsNaN(luminance))
                return Level;
            switch (Level)
            {
                case FloorBrightness.Dark:
                    if (luminance >= DarkExit)
                        Level = luminance >= BrightEnter ? FloorBrightness.Bright : FloorBrightness.Normal;
                    break;
                case FloorBrightness.Bright:
                    if (luminance <= BrightExit)
                        Level = luminance <= DarkEnter ? FloorBrightness.Dark : FloorBrightness.Normal;
                    break;
                default:
                    if (luminance <= DarkEnter)
                        Level = FloorBrightness.Dark;
                    else if (luminance >= BrightEnter)
                        Level = FloorBrightness.Bright;
                    break;
            }
            return Level;
        }

        public void Reset()
        {
            Level = FloorBrightness.Normal;
            Luminance = float.NaN;
        }
    }

    /// <summary>
    /// Gray-world white balance: per-channel gains that pull the frame's channel means together. Gains are bounded and
    /// move only a fraction per frame so a single odd frame cannot swing the colours. Off by default (plan stage 2).
    /// </summary>
    public sealed class GrayWorldBalance
    {
        public float MinimumGain = .6f,
            MaximumGain = 1.6f,
            UpdateRate = .1f;
        public Vector3 Gains { get; private set; } = Vector3.one;

        // The numbers below are tuning values chosen during development; none comes from a recorded measurement.
        // A channel mean at or under this (of a 0 to 1 scale) is no evidence: it is not divided by.
        const float DarkestMean = .0001f;

        // A pixel may serve as a grey reference when it is exposed (brightness inside this range of the 0 to 1
        // scale) and nearly colourless (saturation at most this).
        const float ReferenceMinimumValue = .2f,
            ReferenceMaximumValue = .85f,
            ReferenceMaximumSaturation = .18f;

        // References correct the balance only when there are this many of them and they are this share of the
        // frame's samples; then no channel's gain leaves this range (a correction of at most 10 %).
        const int MinimumReferences = 32;
        const float MinimumReferenceShare = .15f,
            ReferenceMinimumGain = .9f,
            ReferenceMaximumGain = 1.1f;

        public void Update(float meanR, float meanG, float meanB)
        {
            float mean = (meanR + meanG + meanB) / 3;
            if (mean <= DarkestMean || meanR <= DarkestMean || meanG <= DarkestMean || meanB <= DarkestMean)
                return;
            var target = new Vector3(
                Mathf.Clamp(mean / meanR, MinimumGain, MaximumGain),
                Mathf.Clamp(mean / meanG, MinimumGain, MaximumGain),
                Mathf.Clamp(mean / meanB, MinimumGain, MaximumGain)
            );
            Gains = Vector3.Lerp(Gains, target, Mathf.Clamp01(UpdateRate));
        }

        public void Reset() => Gains = Vector3.one;

        // Only low-saturation, exposed pixels may support a small correction. A coloured floor is not a grey card.
        public static bool IsReference(Color c)
        {
            Color.RGBToHSV(c, out _, out float saturation, out float value);
            return value >= ReferenceMinimumValue
                && value <= ReferenceMaximumValue
                && saturation <= ReferenceMaximumSaturation
                && !FloorMaterials.IsFadedWarmColor(c);
        }

        public void UpdateReferences(Vector3 sum, int count, int total)
        {
            if (count < MinimumReferences || count < total * MinimumReferenceShare)
            {
                Gains = Vector3.Lerp(Gains, Vector3.one, Mathf.Clamp01(UpdateRate));
                return;
            }
            Update(sum.x / count, sum.y / count, sum.z / count);
            Gains = new Vector3(
                Mathf.Clamp(Gains.x, ReferenceMinimumGain, ReferenceMaximumGain),
                Mathf.Clamp(Gains.y, ReferenceMinimumGain, ReferenceMaximumGain),
                Mathf.Clamp(Gains.z, ReferenceMinimumGain, ReferenceMaximumGain)
            );
        }

        public Color Apply(Color c) =>
            new Color(Mathf.Clamp01(c.r * Gains.x), Mathf.Clamp01(c.g * Gains.y), Mathf.Clamp01(c.b * Gains.z), c.a);
    }

    public static class FloorColorAnalysis
    {
        // The share of each colour channel in perceived brightness (the Rec. 601 luma weights).
        const float LumaRed = .299f,
            LumaGreen = .587f,
            LumaBlue = .114f;

        // How sure each classification path is. A confidence is a weighted sum of pieces of evidence, each from 0
        // to 1, and the weights of a path add up to 1. The weights and spans are tuning values chosen during
        // development; none comes from a recorded measurement.

        // A faded warm colour read as wood: a base, plus saturation (rising from FadedWoodSaturationFrom over
        // FadedWoodSaturationSpan) and how uniform the floor is.
        const float FadedWoodBase = .55f,
            FadedWoodSaturationWeight = .25f,
            FadedWoodUniformityWeight = .2f,
            FadedWoodSaturationFrom = .12f,
            FadedWoodSaturationSpan = .08f;

        // Stone: how far the saturation is under the threshold, how far the brightness is from black and from
        // blown-out, and how uniform the floor is. The brightness evidence is full this far above black
        // (StoneBlackSpan); towards blown-out it falls from 1 to StoneBlownFloor over the last StoneBlownSpan.
        const float StoneSaturationWeight = .5f,
            StoneValueWeight = .3f,
            StoneUniformityWeight = .2f,
            StoneBlackSpan = .15f,
            StoneBlownSpan = .1f,
            StoneBlownFloor = .5f;

        // The brown band: earth and wood differ by a brightness threshold, and this far from it is full evidence.
        const float BrownBrightnessWeight = .7f,
            BrownSaturationWeight = .3f,
            BrownBrightnessSpan = .15f;

        // Every other hue band: how near the hue is to the middle of its band, and the saturation.
        const float HueWeight = .6f,
            HueSaturationWeight = .4f;

        // Saturation this far above the grey threshold is full evidence of a colour.
        const float SaturationSpan = .3f;

        /// <summary>Frame-average luminance per the plan (Y = 0.299R + 0.587G + 0.114B).</summary>
        public static float Luminance(Color c) => LumaRed * c.r + LumaGreen * c.g + LumaBlue * c.b;

        /// <summary>
        /// The HSV rule of FloorMaterials.Explain, wrapped: the same material comes out for every colour the rule
        /// classifies (the FloorScanVerification cases stay valid), plus (a) null for pixels no rule can read (near
        /// black, suspected blown-out in a Bright frame), (b) a confidence computed per classification path, so that a
        /// white tile read as Stone is as confident as a lawn read as Grass.
        /// </summary>
        public static FloorColorVerdict Classify(
            Color color,
            FloorColorRule rule,
            FloorBrightness brightness,
            FloorAnalysisRule analysis,
            float uniformity = 1
        )
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            float degrees = h * 360;
            // Determine chromatic family first; exposure only refines reliability afterwards.
            var effective = rule;
            var material = FloorMaterials.Explain(color, effective, out string reason);
            if (v < FloorMaterials.BlackBrightness)
                return new FloorColorVerdict(null, 0, $"V{v:F2} · 검정 · 판정 불가");
            if (brightness == FloorBrightness.Bright && v >= analysis.BlownValue && s <= analysis.BlownSaturation)
                return new FloorColorVerdict(null, 0, $"V{v:F2} S{s:F2} · 날아감 의심 · 판정 불가");
            float confidence;
            switch (material)
            {
                case FloorMaterial.Wood when s < rule.Saturation && FloorMaterials.IsFadedWarmColor(color):
                    confidence =
                        FadedWoodBase
                        + FadedWoodSaturationWeight
                            * Mathf.Clamp01((s - FadedWoodSaturationFrom) / FadedWoodSaturationSpan)
                        + FadedWoodUniformityWeight * Mathf.Clamp01(uniformity);
                    break;
                case FloorMaterial.Stone:
                    // Achromatic: low saturation is the evidence, not a penalty. Far from black and from blown-out is better.
                    float satMargin =
                        effective.Saturation > 0 ? Mathf.Clamp01((effective.Saturation - s) / effective.Saturation) : 1;
                    float valueMargin = Mathf.Clamp01(
                        Mathf.Min(
                            (v - FloorMaterials.BlackBrightness) / StoneBlackSpan,
                            (analysis.BlownValue - v) / StoneBlownSpan + StoneBlownFloor
                        )
                    );
                    confidence =
                        StoneSaturationWeight * satMargin
                        + StoneValueWeight * valueMargin
                        + StoneUniformityWeight * Mathf.Clamp01(uniformity);
                    break;
                case FloorMaterial.Earth:
                case FloorMaterial.Wood when degrees >= FloorMaterials.BrownFrom && degrees < FloorMaterials.YellowFrom:
                    // Brown band: the earth/wood boundary is a brightness threshold; distance from it is the confidence.
                    confidence =
                        BrownBrightnessWeight
                            * Mathf.Clamp01(Mathf.Abs(v - effective.EarthBrightness) / BrownBrightnessSpan)
                        + BrownSaturationWeight * SaturationMargin(s, effective.Saturation);
                    break;
                default:
                    confidence =
                        HueWeight * HueCentre(material, degrees)
                        + HueSaturationWeight * SaturationMargin(s, effective.Saturation);
                    break;
            }
            if (brightness != FloorBrightness.Normal)
                confidence *= analysis.OffNormalConfidence;
            return new FloorColorVerdict(material, confidence, reason);
        }

        static float SaturationMargin(float s, float threshold) => Mathf.Clamp01((s - threshold) / SaturationSpan);

        /// <summary>1 at the middle of the material's hue band, 0 at its edges (red wraps around 360).</summary>
        static float HueCentre(FloorMaterial material, float degrees)
        {
            float from,
                to;
            switch (material)
            {
                case FloorMaterial.Wood:
                    from = FloorMaterials.PinkFrom;
                    to = 360 + FloorMaterials.BrownFrom;
                    if (degrees < FloorMaterials.BrownFrom)
                        degrees += 360;
                    break;
                case FloorMaterial.Sand:
                    from = FloorMaterials.YellowFrom;
                    to = FloorMaterials.GreenFrom;
                    break;
                case FloorMaterial.Grass:
                    from = FloorMaterials.GreenFrom;
                    to = FloorMaterials.TealUntil;
                    break;
                case FloorMaterial.Water:
                    from = FloorMaterials.BlueFrom;
                    to = FloorMaterials.PinkFrom;
                    break;
                default:
                    return 1;
            }
            float centre = (from + to) * .5f,
                half = (to - from) * .5f;
            return half <= 0 ? 1 : Mathf.Clamp01(1 - Mathf.Abs(degrees - centre) / half);
        }
    }
}
