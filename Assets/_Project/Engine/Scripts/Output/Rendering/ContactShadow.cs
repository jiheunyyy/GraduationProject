using UnityEngine;
using UnityEngine.Rendering;

namespace ArHunt
{
    /// <summary>Visual only. The shadow shares its owner's visibility, never revealing an underground mole.</summary>
    public sealed class ContactShadow : MonoBehaviour
    {
        Transform board;
        internal GameObject shadow;
        internal Mesh mesh;
        Material material;
        float height;
        Vector3 offset;
        bool followRotation;

        public static Bounds ModelFootprint(
            GameObject owner,
            GameObject model,
            ArHunt.Core.ObjectPresentationSettings settings
        )
        {
            var bounds = settings.automaticShadowBounds
                ? ObjectTouchBounds.ModelBounds(owner.transform, model)
                : new Bounds(
                    new Vector3(settings.shadowCenter.x, 0, settings.shadowCenter.y),
                    new Vector3(settings.shadowSize.x, 0, settings.shadowSize.y)
                );
            var size = new Vector2(bounds.size.x, bounds.size.z) * settings.shadowScale;
            if (
                !float.IsFinite(size.x)
                || !float.IsFinite(size.y)
                || size.x <= 0
                || size.y <= 0
                || !float.IsFinite(bounds.center.x)
                || !float.IsFinite(bounds.center.z)
            )
                throw new System.ArgumentException("Check the contact shadow's size, centre and scale.");
            return new Bounds(new Vector3(bounds.center.x, 0, bounds.center.z), new Vector3(size.x, 0, size.y));
        }

        public static void AttachModel(
            GameObject owner,
            Transform board,
            GameObject model,
            ArHunt.Core.ObjectPresentationSettings settings,
            float height
        )
        {
            var bounds = ModelFootprint(owner, model, settings);
            Attach(owner, board, new Vector2(bounds.size.x, bounds.size.z), height, bounds.center, true);
        }

        public static void Attach(GameObject owner, Transform board, float diameter, float height) =>
            Attach(owner, board, new Vector2(diameter, diameter), height, Vector3.zero, false);

        static void Attach(
            GameObject owner,
            Transform board,
            Vector2 size,
            float height,
            Vector3 offset,
            bool followRotation
        )
        {
            var component = owner.AddComponent<ContactShadow>();
            component.board = board;
            component.height = height;
            component.offset = offset;
            component.followRotation = followRotation;
            var shader = Shader.Find(EngineResources.ContactShadowShader);
            if (!shader)
                return;
            component.material = new Material(shader);
            component.mesh = new Mesh { name = "Contact shadow quad" };
            float x = size.x * .5f,
                z = size.y * .5f;
            component.mesh.vertices = new[]
            {
                new Vector3(-x, 0, -z),
                new Vector3(-x, 0, z),
                new Vector3(x, 0, z),
                new Vector3(x, 0, -z),
            };
            component.mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            component.mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            component.mesh.RecalculateBounds();
            component.shadow = new GameObject("Contact shadow", typeof(MeshFilter), typeof(MeshRenderer));
            component.shadow.transform.SetParent(board, false);
            component.shadow.GetComponent<MeshFilter>().sharedMesh = component.mesh;
            var renderer = component.shadow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = component.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            component.shadow.SetActive(owner.activeInHierarchy);
        }

        void LateUpdate()
        {
            if (!shadow || !board)
                return;
            var p = board.InverseTransformPoint(transform.TransformPoint(offset));
            p.y = height + .003f;
            shadow.transform.localPosition = p;
            if (followRotation)
            {
                var forward = board.InverseTransformDirection(transform.forward);
                forward.y = 0;
                if (forward.sqrMagnitude > 0)
                    shadow.transform.localRotation = Quaternion.LookRotation(forward, Vector3.up);
                var scale = transform.lossyScale;
                var boardScale = board.lossyScale;
                shadow.transform.localScale = new Vector3(
                    Mathf.Abs(scale.x / boardScale.x),
                    1,
                    Mathf.Abs(scale.z / boardScale.z)
                );
            }
            shadow.SetActive(true);
        }

        void OnDisable()
        {
            if (shadow)
                shadow.SetActive(false);
        }

        // Inactive scan previews may be replaced before Unity ever calls OnEnable/OnDestroy.
        public void Release()
        {
            if (shadow)
            {
                shadow.SetActive(false);
                Destroy(shadow);
            }
            if (mesh)
                Destroy(mesh);
            if (material)
                Destroy(material);
            shadow = null;
            mesh = null;
            material = null;
        }

        void OnDestroy() => Release();
    }
}
