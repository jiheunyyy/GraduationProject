using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    /// <summary>Writes near-plane depth only. The live AR camera color remains untouched beneath the mask.</summary>
    public sealed class HandForegroundView : MonoBehaviour
    {
        Material material;
        Mesh mesh;
        MeshRenderer view;
        Texture2D mask;
        public bool Visible => view && view.enabled;
        public void Initialize(Camera camera)
        {
            transform.SetParent(camera.transform, false);
            transform.localPosition = Vector3.forward * (camera.nearClipPlane * 2);
            material = new Material(Resources.Load<Shader>("Shaders/HandForegroundDepth"));
            mesh = new Mesh { name = "Hand foreground screen mask" };
            mesh.vertices = new[] { new Vector3(-1,-1,0), new Vector3(1,-1,0), new Vector3(1,1,0), new Vector3(-1,1,0) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0,1,2, 0,2,3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = gameObject.AddComponent<MeshRenderer>(); view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off; view.receiveShadows = false;
            view.lightProbeUsage = LightProbeUsage.Off; view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.allowOcclusionWhenDynamic = false; view.enabled = false;
        }
        public void Show(byte[] pixels, int width, int height)
        {
            if (!mask || mask.width != width || mask.height != height)
            {
                Release(mask);
                mask = new Texture2D(width, height, TextureFormat.R8, false, true) { name = "Hand-only foreground mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                material.SetTexture("_HandMask", mask);
            }
            mask.LoadRawTextureData(pixels); mask.Apply(false, false); view.enabled = true; SetOffset(Vector2.zero);
        }
        public void Hide() { if (view) view.enabled = false; }
        /// <summary>Draws the mask shifted by this much of the screen (x right, y down): where the hand has moved to since the mask's frame.</summary>
        public void SetOffset(Vector2 offset) { if (material) material.SetVector(OffsetId, offset); }
        static readonly int OffsetId = Shader.PropertyToID("_HandOffset");
        static void Release(Object value) { if (!value) return; if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        void OnDestroy() { Release(mask); Release(material); Release(mesh); }
    }
}
