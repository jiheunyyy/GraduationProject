using System.Collections.Generic;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Virtual ground cutaway, independent of AR depth availability. Board model only.</summary>
    public sealed class BurrowClip : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        Renderer[] renderers;
        MaterialPropertyBlock properties;

        void Awake()
        {
            var shader = Resources.Load<Shader>(EngineResources.BurrowClipShader);
            if (!shader)
            {
                Debug.LogError("[MoleMaterial] Missing burrow clipping shader");
                return;
            }
            renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                var copies = renderer.sharedMaterials;
                for (int i = 0; i < copies.Length; i++)
                {
                    if (!copies[i])
                        continue;
                    var copy = new Material(copies[i]) { shader = shader, name = copies[i].name + " (burrow)" };
                    copies[i] = copy;
                    materials.Add(copy);
                }
                renderer.sharedMaterials = copies;
            }
        }

        // The DirtBurrow model at unit scale, measured: inner radius 0.3905, highest lip 0.1275.
        const float InnerRadius = .39f,
            RimHeight = .128f;

        public void SetOpening(Transform board, Vector2 centre, float floor, float diameter)
        {
            if (renderers == null)
                return;
            properties ??= new MaterialPropertyBlock();
            var normal = board.up;
            var world = board.TransformPoint(new Vector3(centre.x, floor, centre.y));
            var plane = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, world));
            foreach (var renderer in renderers)
            {
                renderer.GetPropertyBlock(properties);
                properties.SetVector("_BurrowPlane", plane);
                properties.SetVector("_BurrowOpening", new Vector4(world.x, world.y, world.z, InnerRadius * diameter));
                properties.SetFloat("_BurrowRimHeight", RimHeight * diameter);
                renderer.SetPropertyBlock(properties);
            }
        }

        void OnDestroy()
        {
            foreach (var material in materials)
                if (material)
                    Destroy(material);
        }
    }
}
