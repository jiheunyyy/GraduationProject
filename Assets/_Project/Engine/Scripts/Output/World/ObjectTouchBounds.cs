using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Stable touch region at the resting pose. Model animation does not move the input target.</summary>
    public static class ObjectTouchBounds
    {
        public static BoxCollider Attach(GameObject root, GameObject model, InteractiveObjectDefinition definition)
        {
            var bounds = Calculate(root.transform, model, definition);
            // Prefab colliders must not extend or bypass the authored touch area.
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            return box;
        }

        public static Bounds Calculate(Transform root, GameObject model, InteractiveObjectDefinition definition)
        {
            if (!definition.automaticTouchBounds)
            {
                if (
                    !Finite(definition.touchCenter)
                    || !Finite(definition.touchSize)
                    || definition.touchSize.x <= 0
                    || definition.touchSize.y <= 0
                    || definition.touchSize.z <= 0
                )
                    throw new ArgumentException(definition.name + ": check the touch centre and size.");
                return new Bounds(definition.touchCenter, definition.touchSize);
            }
            if (
                float.IsNaN(definition.touchPadding)
                || float.IsInfinity(definition.touchPadding)
                || definition.touchPadding < 0
            )
                throw new ArgumentException(definition.name + ": the touch margin must be finite and 0 or more.");
            var bounds = ModelBounds(root, model);
            bounds.Expand(definition.touchPadding * 2);
            bounds.size = Vector3.Max(bounds.size, Vector3.one * .001f);
            return bounds;
        }

        public static Bounds ModelBounds(Transform root, GameObject model)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled)
                    continue;
                var local = renderer.localBounds;
                // Transform all eight local corners, avoiding world-AABB inflation when the object rotates.
                for (int i = 0; i < 8; i++)
                {
                    var corner =
                        local.center
                        + Vector3.Scale(
                            local.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)
                        );
                    var point = root.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if (!any)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                    else
                        bounds.Encapsulate(point);
                }
            }
            if (!any)
                throw new ArgumentException(model.name + ": no Renderer to work the bounds out from.");
            return bounds;
        }

        static bool Finite(Vector3 value) =>
            !float.IsNaN(value.x)
            && !float.IsInfinity(value.x)
            && !float.IsNaN(value.y)
            && !float.IsInfinity(value.y)
            && !float.IsNaN(value.z)
            && !float.IsInfinity(value.z);
    }
}
