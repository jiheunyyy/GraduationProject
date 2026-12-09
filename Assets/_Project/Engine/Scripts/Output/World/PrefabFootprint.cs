using UnityEngine;

namespace ArHunt
{
    /// <summary>Measures a model for the rules: the circle around its pivot that holds it at every yaw.</summary>
    public static class PrefabFootprint
    {
        /// <summary>
        /// How far the prefab's meshes reach from its pivot (m): over the floor, or in any direction when
        /// <paramref name="swept"/>. 0 without a prefab.
        /// </summary>
        public static float Radius(GameObject prefab, bool swept = false)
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
    }
}
