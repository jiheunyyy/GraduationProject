using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    /// <summary>Visual only. The shadow shares its owner's visibility, never revealing an underground mole.</summary>
    public sealed class ContactShadow : MonoBehaviour
    {
        Transform board; GameObject shadow; Mesh mesh; Material material; float height;
        public static void Attach(GameObject owner, Transform board, float diameter, float height)
        {
            var component = owner.AddComponent<ContactShadow>();
            component.board = board; component.height = height;
            var shader = Shader.Find("MoleHunt/ContactShadow");
            if (!shader) return;
            component.material = new Material(shader);
            component.mesh = new Mesh { name = "Contact shadow quad" };
            float r = diameter * .5f;
            component.mesh.vertices = new[] { new Vector3(-r,0,-r), new Vector3(-r,0,r), new Vector3(r,0,r), new Vector3(r,0,-r) };
            component.mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            component.mesh.triangles = new[] { 0,1,2,0,2,3 }; component.mesh.RecalculateBounds();
            component.shadow = new GameObject("Contact shadow", typeof(MeshFilter), typeof(MeshRenderer));
            component.shadow.transform.SetParent(board, false);
            component.shadow.GetComponent<MeshFilter>().sharedMesh = component.mesh;
            var renderer = component.shadow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = component.material; renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            component.shadow.SetActive(owner.activeInHierarchy);
        }
        void LateUpdate()
        {
            if (!shadow || !board) return;
            var p = board.InverseTransformPoint(transform.position); p.y = height + .003f;
            shadow.transform.localPosition = p; shadow.SetActive(true);
        }
        void OnDisable() { if (shadow) shadow.SetActive(false); }
        void OnDestroy() { if (shadow) Destroy(shadow); if (mesh) Destroy(mesh); if (material) Destroy(material); }
    }
}
