using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Conservative circles around the placement pivot, valid for every random yaw.</summary>
    public static class VisualFootprint
    {
        public const float Gap = .08f;

        public static float PrefabRadius(GameObject prefab, bool swept = false)
        {
            if (!prefab)
                return 0;
            float radius = 0;
            void Include(Bounds bounds, Transform child)
            {
                var matrix =
                    Matrix4x4.Scale(prefab.transform.localScale)
                    * prefab.transform.worldToLocalMatrix
                    * child.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    var point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, sign));
                    radius = Mathf.Max(radius, swept ? point.magnitude : new Vector2(point.x, point.z).magnitude);
                }
            }
            foreach (var mesh in prefab.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.sharedMesh)
                    Include(mesh.sharedMesh.bounds, mesh.transform);
            foreach (var mesh in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Include(mesh.localBounds, mesh.transform);
            return radius;
        }

        public static float ObjectRadius(InteractiveObjectDefinition definition)
        {
            if (!definition)
                return 0;
            float radius = Mathf.Max(
                definition.height * .75f,
                PrefabRadius(definition.prefab, definition.animation == InteractiveAnimation.Topple)
            );
            if (definition.animation == InteractiveAnimation.Topple)
                radius = Mathf.Max(radius, definition.height);
            if (definition.animation == InteractiveAnimation.Ring)
                radius = Mathf.Max(radius, PrefabRadius(definition.prefab) + definition.height * .33f);
            if (definition.animation == InteractiveAnimation.Wobble)
                radius = Mathf.Max(radius, PrefabRadius(definition.prefab) + definition.height * .15f);
            if (
                definition.animation == InteractiveAnimation.DropFruit
                || definition.animation == InteractiveAnimation.SpillFood
            )
                radius = Mathf.Max(radius, FoodLandingDistance(definition) + FoodRadius(definition));
            return radius;
        }

        public static float FoodRadius(InteractiveObjectDefinition definition) =>
            (definition.fruitPrefab ? PrefabRadius(definition.fruitPrefab) : definition.height * .125f)
            * definition.foodScale;

        // Shared by placement and presentation: food must clear the container and other objects at any yaw.
        public static float FoodLandingDistance(InteractiveObjectDefinition definition) =>
            Mathf.Max(PrefabRadius(definition.prefab), definition.height * .25f) + FoodRadius(definition) + .015f;

        public static bool Overlaps(Vector2 a, float ar, Vector2 b, float br, float gap = Gap) =>
            (a - b).sqrMagnitude < (ar + br + gap) * (ar + br + gap);
    }
}
