using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    public sealed class PrototypeBoardView : MonoBehaviour
    {
        public Material floorMaterial;
        public Material observedMaterial;
        public Material walkableMaterial;
        public Material outsideMaterial;
        public Material signalMaterial;
        public Material requestMaterial;
        readonly List<Mesh> meshes = new List<Mesh>();
        GameObject gridRoot, marker, requestMarker;
        LineRenderer route;
        float requestRemaining;
        public bool DebugVisible { get; private set; }

        public void Initialize(FloorGrid grid, bool debugVisible)
        {
            gridRoot = new GameObject("Debug floor cells - observed / movement only / excluded");
            gridRoot.transform.SetParent(transform, false);
            if (grid != null)
            {
                CreateCellMesh("PC observed floor", grid, 0, floorMaterial, transform, 0, 0);
                CreateCellMesh("Observed cells", grid, 0, observedMaterial, gridRoot.transform, .012f, .006f);
                CreateCellMesh("Movement-only cells", grid, 1, walkableMaterial, gridRoot.transform, .012f, .006f);
                CreateCellMesh("Excluded cells", grid, 2, outsideMaterial, gridRoot.transform, .012f, .006f);
            }
            marker = MakeMarker("Debug underground position", signalMaterial, .13f);
            requestMarker = MakeMarker("Input location only - not a registered obstacle", requestMaterial, .18f);
            requestMarker.SetActive(false);
            var routeObject = new GameObject("Debug integration route (not burrows)");
            routeObject.transform.SetParent(transform, false);
            route = routeObject.AddComponent<LineRenderer>();
            route.sharedMaterial = signalMaterial;
            route.useWorldSpace = false;
            route.startWidth = route.endWidth = .018f;
            SetDebug(debugVisible);
        }

        void CreateCellMesh(string name, FloorGrid grid, int category, Material material, Transform parent, float y, float inset)
        {
            var vertices = new List<Vector3>(); var indices = new List<int>();
            for (int i = 0; i < grid.Count; i++)
            {
                var cell = grid[i];
                int kind = cell.Observed ? 0 : cell.Walkable ? 1 : 2;
                if (kind != category) continue;
                Vector2 p = grid.Centre(i); float half = grid.CellSize * .5f - inset;
                int n = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.y - half));
                vertices.Add(new Vector3(p.x - half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y - half));
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
                indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        GameObject MakeMarker(string name, Material material, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name; go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        public void SetDebug(bool enabled)
        {
            DebugVisible = enabled;
            if (gridRoot) gridRoot.SetActive(enabled);
            if (marker) marker.SetActive(enabled);
            if (route) route.enabled = enabled;
            if (requestMarker) requestMarker.SetActive(enabled && requestRemaining > 0);
        }

        public void ShowRequest(Vector2 point)
        {
            requestMarker.transform.localPosition = new Vector3(point.x, .11f, point.y);
            requestRemaining = 1.5f;
        }

        public void Present(RouteMotion motion, bool tracking)
        {
            marker.SetActive(DebugVisible && tracking);
            marker.transform.localPosition = new Vector3(motion.Position.x, .09f, motion.Position.y);
            route.enabled = DebugVisible && tracking;
            int remaining = motion.Route.Count - motion.Waypoint;
            route.positionCount = remaining + 1;
            route.SetPosition(0, new Vector3(motion.Position.x, .06f, motion.Position.y));
            for (int i = 0; i < remaining; i++)
            {
                Vector2 p = motion.Route[motion.Waypoint + i];
                route.SetPosition(i + 1, new Vector3(p.x, .06f, p.y));
            }
            requestRemaining -= Time.deltaTime;
            requestMarker.SetActive(DebugVisible && tracking && requestRemaining > 0);
        }
        void OnDestroy() { foreach (var mesh in meshes) if (mesh) Destroy(mesh); }
    }
}
