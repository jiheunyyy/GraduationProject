using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public static class FloorMaterials
    {
        public static FloorMaterial Classify(Color color, float saturation, float brightness,
            float water, float brick, float grass, float earth)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            if (s < saturation) return v >= brightness ? FloorMaterial.Sand : FloorMaterial.Stone;
            float[] centres = { water, brick, grass, earth };
            int best = 0; float distance = 361;
            for (int i = 0; i < centres.Length; i++)
            {
                float d = Mathf.Abs(Mathf.DeltaAngle(h * 360, centres[i]));
                if (d < distance) { distance = d; best = i; }
            }
            return (FloorMaterial)best;
        }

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
