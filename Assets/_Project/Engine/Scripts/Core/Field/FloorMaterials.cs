using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Thresholds of the HSV colour rule (see FloorMaterials.Explain).</summary>
    public readonly struct FloorColorRule
    {
        /// <summary>Below this saturation the colour is white/grey (Stone).</summary>
        public readonly float Saturation;

        /// <summary>Brown below this brightness is dark soil (Earth); brighter brown, orange and beige are wood floors.</summary>
        public readonly float EarthBrightness;

        public FloorColorRule(float saturation, float earthBrightness)
        {
            Saturation = saturation;
            EarthBrightness = earthBrightness;
        }
    }

    public static class FloorMaterials
    {
        /// <summary>How many floor materials there are: the length of every array indexed by material.</summary>
        public static readonly int Count = System.Enum.GetValues(typeof(FloorMaterial)).Length;

        /// <summary>Below this brightness camera colour evidence is unreliable (analysis leaves it unknown).</summary>
        public const float BlackBrightness = .15f;

        /// <summary>Teal counts as Water only when blue exceeds green by this factor; otherwise it is camera-tinted green.</summary>
        public const float WaterBlueRatio = 1.15f;

        // Hue bands in degrees (user decision 2026-10-20): red/pink wood, brown/orange/beige wood or dark-brown soil,
        // yellow sand, green-to-teal grass, sky-blue/blue/indigo/purple water.
        public const float BrownFrom = 10,
            YellowFrom = 45,
            GreenFrom = 70,
            BlueFrom = 185,
            PinkFrom = 315;

        // Phone cameras render green floors as teal (blue slightly above green). A hue inside this band, in
        // degrees, stays Grass while it has this saturation, green leads red by this factor and blue stays under
        // WaterBlueRatio of green.
        public const float TealFrom = 85,
            TealUntil = 200;
        const float TealSaturation = .12f,
            TealGreenOverRed = 1.08f;

        // A faded warm colour is told on chromatic ratios (the colour divided by its brightness, so 0 to 1).
        // Pale pink, after the phone sample RGB(140,128,134): this saturation, and red ahead of green and of blue
        // by these amounts.
        const float PalePinkSaturation = .075f,
            PalePinkRedOverGreen = .06f,
            PalePinkRedOverBlue = .025f;

        // Any other faded red to orange: this saturation, and red ahead of the stronger of green and blue by this.
        const float FadedWarmSaturation = .12f,
            FadedWarmRedLead = .1f;

        public static FloorMaterial Classify(Color color, FloorColorRule rule) => Explain(color, rule, out _);

        // Sunlit red paving can be desaturated by exposure. Require a real red-channel
        // lead as well as hue, so a slightly warm grey floor remains achromatic.
        public static bool IsFadedWarmColor(Color color)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            if (v <= 0)
                return false;
            color /= v; // Chromatic ratios stay stable as illumination changes.
            // Weak pink still has a measurable red lead.
            bool palePink =
                (h * 360 >= PinkFrom || h * 360 < BrownFrom)
                && s >= PalePinkSaturation
                && color.r - color.g >= PalePinkRedOverGreen
                && color.r - color.b >= PalePinkRedOverBlue;
            return palePink
                || s >= FadedWarmSaturation
                    && (h * 360 >= PinkFrom || h * 360 < YellowFrom)
                    && color.r - Mathf.Max(color.g, color.b) >= FadedWarmRedLead;
        }

        /// <summary>
        /// Colour rule only: hue/saturation/brightness of one camera pixel mapped to a game material.
        /// It does not recognise what the floor is made of (a grey carpet and grey tiles look the same).
        /// </summary>
        public static FloorMaterial Explain(Color color, FloorColorRule rule, out string reason)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            float degrees = h * 360;
            string hsv = $"H{degrees:F0}° S{s:F2} V{v:F2}";
            if (
                degrees >= TealFrom
                && degrees <= TealUntil
                && s >= TealSaturation
                && color.g > color.r * TealGreenOverRed
                && color.b < color.g * WaterBlueRatio
            )
            {
                reason = $"{hsv} · 초록~청록(파랑<초록×{WaterBlueRatio:F2}) → 풀";
                return FloorMaterial.Grass;
            }
            if (s < rule.Saturation && !IsFadedWarmColor(color))
            {
                reason = $"{hsv} · 흰색/회색(S<{rule.Saturation:F2}) → 돌";
                return FloorMaterial.Stone;
            }
            if (degrees >= PinkFrom || degrees < BrownFrom)
            {
                reason = $"{hsv} · 빨강/분홍 → 나무";
                return FloorMaterial.Wood;
            }
            if (degrees < YellowFrom)
            {
                bool dark = v < rule.EarthBrightness;
                reason =
                    $"{hsv} · 갈색/주황/베이지 · {(dark ? $"짙음(V<{rule.EarthBrightness:F2}) → 흙" : "나무 바닥 → 나무")}";
                return dark ? FloorMaterial.Earth : FloorMaterial.Wood;
            }
            if (degrees < GreenFrom)
            {
                reason = $"{hsv} · 노랑 → 모래";
                return FloorMaterial.Sand;
            }
            if (degrees < BlueFrom)
            {
                reason = $"{hsv} · 초록 계열 → 풀";
                return FloorMaterial.Grass;
            }
            reason = $"{hsv} · 하늘/파랑/남색/보라 → 물";
            return FloorMaterial.Water;
        }

        public static string Rgb(Color c) =>
            $"RGB({Mathf.RoundToInt(c.r * 255)}, {Mathf.RoundToInt(c.g * 255)}, {Mathf.RoundToInt(c.b * 255)})";

        public static string Korean(FloorMaterial m) =>
            m switch
            {
                FloorMaterial.Water => "물",
                FloorMaterial.Wood => "나무",
                FloorMaterial.Grass => "풀",
                FloorMaterial.Sand => "모래",
                FloorMaterial.Stone => "돌",
                _ => "흙",
            };

        // Repeating one-metre strips, one per material, including negative board coordinates.
        public static FloorMaterial Virtual(Vector2 point) =>
            (FloorMaterial)(((Mathf.FloorToInt(point.x) % Count) + Count) % Count);

        /// <summary>Representative colour of each material (debug colours; each classifies back to its material).</summary>
        public static Color Tint(FloorMaterial material)
        {
            switch (material)
            {
                case FloorMaterial.Water:
                    return Color.blue;
                case FloorMaterial.Wood:
                    return new Color(.78f, .48f, .22f);
                case FloorMaterial.Grass:
                    return Color.green;
                case FloorMaterial.Sand:
                    return new Color(.95f, .85f, .25f);
                case FloorMaterial.Stone:
                    return Color.gray;
                default:
                    return new Color(.36f, .22f, .12f);
            }
        }
    }
}
