using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>Thresholds of the HSV colour rule (see FloorMaterials.Explain).</summary>
    public readonly struct PrototypeColorRule
    {
        public readonly float Saturation, Brightness, Water, Brick, Grass, Earth, Ambiguity;
        public PrototypeColorRule(float saturation, float brightness, float water, float brick, float grass, float earth, float ambiguity)
        { Saturation = saturation; Brightness = brightness; Water = water; Brick = brick; Grass = grass; Earth = earth; Ambiguity = ambiguity; }
    }

    public static class FloorMaterials
    {
        /// <summary>Below this brightness the colour is treated as black (Stone) whatever its hue.</summary>
        public const float DarkBrightness = .28f;
        /// <summary>Teal counts as Water only when blue exceeds green by this factor; otherwise it is camera-tinted green.</summary>
        public const float WaterBlueRatio = 1.15f;
        public static FloorMaterial Classify(Color color, float saturation, float brightness,
            float water, float brick, float grass, float earth, float ambiguityDegrees = 0)
            => Explain(color, saturation, brightness, water, brick, grass, earth, ambiguityDegrees, out _);

        /// <summary>
        /// Colour rule only: hue/saturation/brightness of one camera pixel mapped to a game material.
        /// It does not recognise what the floor is made of (a grey carpet and grey tiles look the same).
        /// </summary>
        public static FloorMaterial Explain(Color color, float saturation, float brightness,
            float water, float brick, float grass, float earth, float ambiguityDegrees, out string reason)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            string hsv = $"H{h * 360:F0}° S{s:F2} V{v:F2}";
            // Near-black pixels: sensor noise inflates saturation and pushes the hue towards blue, so hue is meaningless.
            if (v < DarkBrightness)
            { reason = $"{hsv} · 매우 어두움(V<{DarkBrightness:F2}) → 돌"; return FloorMaterial.Stone; }
            // Phone cameras render green floors as teal (blue slightly above green); keep those green
            // and leave water only to clearly blue colours.
            float degrees = h * 360;
            if (degrees >= 85 && degrees <= 200 && s >= .12f
                && color.g > color.r * 1.08f && color.b < color.g * WaterBlueRatio)
            { reason = $"{hsv} · 녹색~청록(파랑<초록×{WaterBlueRatio:F2}) → 풀"; return FloorMaterial.Grass; }
            if (s < saturation)
            {
                bool bright = v >= brightness;
                reason = $"{hsv} · 무채색(S<{saturation:F2}) · {(bright ? $"밝음(V≥{brightness:F2}) → 모래" : $"어두움(V<{brightness:F2}) → 돌")}";
                return bright ? FloorMaterial.Sand : FloorMaterial.Stone;
            }
            float[] centres = { water, brick, grass, earth };
            int best = 0; float distance = 361, second = 361;
            for (int i = 0; i < centres.Length; i++)
            {
                float d = Mathf.Abs(Mathf.DeltaAngle(h * 360, centres[i]));
                if (d < distance) { second = distance; distance = d; best = i; }
                else if (d < second) second = d;
            }
            if (second - distance < ambiguityDegrees)
            { reason = $"{hsv} · 색상 경계(차이 {second - distance:F0}°<{ambiguityDegrees:F0}°) → 흙"; return FloorMaterial.Earth; }
            reason = $"{hsv} · 색상 {(FloorMaterial)best} 기준 {centres[best]:F0}°에 가장 가까움({distance:F0}°)";
            return (FloorMaterial)best;
        }
        public static FloorMaterial Explain(Color color, PrototypeColorRule rule, out string reason)
            => Explain(color, rule.Saturation, rule.Brightness, rule.Water, rule.Brick, rule.Grass, rule.Earth, rule.Ambiguity, out reason);
        public static string Rgb(Color c) => $"RGB({Mathf.RoundToInt(c.r * 255)}, {Mathf.RoundToInt(c.g * 255)}, {Mathf.RoundToInt(c.b * 255)})";
        public static string Korean(FloorMaterial m) => m switch
        {
            FloorMaterial.Water => "물", FloorMaterial.Brick => "벽돌", FloorMaterial.Grass => "풀",
            FloorMaterial.Sand => "모래", FloorMaterial.Stone => "돌", _ => "흙"
        };

        // Six repeating one-metre strips, including negative board coordinates.
        public static FloorMaterial Virtual(Vector2 point) => (FloorMaterial)(((Mathf.FloorToInt(point.x) % 6) + 6) % 6);
        public static Color Tint(FloorMaterial material)
        {
            switch (material)
            {
                case FloorMaterial.Water: return Color.blue;
                case FloorMaterial.Brick: return Color.red;
                case FloorMaterial.Grass: return Color.green;
                case FloorMaterial.Sand: return Color.white;
                case FloorMaterial.Stone: return Color.gray;
                default: return new Color(.6f, .36f, .12f);
            }
        }
    }
}
