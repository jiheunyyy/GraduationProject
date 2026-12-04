using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Conservative circles around a placement pivot, valid for every random yaw: whether two overlap.</summary>
    public static class VisualFootprint
    {
        public const float Gap = .08f;

        public static bool Overlaps(Vector2 a, float ar, Vector2 b, float br, float gap = Gap) =>
            (a - b).sqrMagnitude < (ar + br + gap) * (ar + br + gap);
    }
}
