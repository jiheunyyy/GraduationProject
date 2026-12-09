using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ArHunt
{
    /// <summary>
    /// Writes near-plane depth only. The live AR camera color remains untouched beneath the mask.
    /// With CopyCamera set, the camera's picture is copied for the shader each frame (HandCameraCopyPass), and a
    /// mask shown with a second channel and the hand's chroma range has its edge decided from that picture.
    /// </summary>
    public sealed class HandForegroundView : MonoBehaviour
    {
        Material material;
        Mesh mesh;
        MeshRenderer view;
        Texture2D mask;
        Camera target;
        HandCameraCopyPass copy;

        /// <summary>Whether the camera's picture is copied for the shader this frame (needed for a mask shown with a chroma range).</summary>
        public bool CopyCamera;
        public bool Visible => view && view.enabled;
        static readonly int RefineId = Shader.PropertyToID("_HandRefine"),
            ChromaId = Shader.PropertyToID("_HandChroma");

        void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!CopyCamera || camera != target || !target)
                return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data && data.scriptableRenderer != null)
                data.scriptableRenderer.EnqueuePass(copy ??= new HandCameraCopyPass());
        }

        public void Initialize(Camera camera)
        {
            target = camera;
            RenderPipelineManager.beginCameraRendering += OnCamera;
            transform.SetParent(camera.transform, false);
            transform.localPosition = Vector3.forward * (camera.nearClipPlane * 2);
            material = new Material(Resources.Load<Shader>(EngineResources.HandForegroundShader));
            mesh = new Mesh { name = "Hand foreground screen mask" };
            mesh.vertices = new[]
            {
                new Vector3(-1, -1, 0),
                new Vector3(1, -1, 0),
                new Vector3(1, 1, 0),
                new Vector3(-1, 1, 0),
            };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.allowOcclusionWhenDynamic = false;
            view.enabled = false;
        }

        /// <summary>
        /// Shows a mask: one byte a pixel (hand or not), or two (hand or not, then the share of hand around the
        /// pixel). With two bytes and the hand's chroma range (a min, a max, b min, b max) the edge is decided from
        /// the camera's picture; otherwise the mask is taken as it is.
        /// </summary>
        public void Show(byte[] pixels, int width, int height, Vector4? chroma = null)
        {
            bool two = pixels.Length == width * height * 2;
            var format = two ? TextureFormat.RG16 : TextureFormat.R8;
            if (!mask || mask.width != width || mask.height != height || mask.format != format)
            {
                Release(mask);
                mask = new Texture2D(width, height, format, false, true)
                {
                    name = "Hand-only foreground mask",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                material.SetTexture("_HandMask", mask);
            }
            mask.LoadRawTextureData(pixels);
            mask.Apply(false, false);
            view.enabled = true;
            SetOffset(Vector2.zero);
            bool refine = two && chroma.HasValue && CopyCamera;
            material.SetFloat(RefineId, refine ? 1 : 0);
            if (refine)
                material.SetVector(ChromaId, chroma.Value);
        }

        public void Hide()
        {
            if (view)
                view.enabled = false;
        }

        /// <summary>Draws the mask shifted by this much of the screen (x right, y down): where the hand has moved to since the mask's frame.</summary>
        public void SetOffset(Vector2 offset)
        {
            if (material)
                material.SetVector(OffsetId, offset);
        }

        static readonly int OffsetId = Shader.PropertyToID("_HandOffset");

        static void Release(Object value)
        {
            if (!value)
                return;
            if (Application.isPlaying)
                Destroy(value);
            else
                DestroyImmediate(value);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Release(mask);
            Release(material);
            Release(mesh);
        }
    }
}
