using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// One lit mesh per biome, with continuous metre-scaled texture coordinates and feathered outer edges.
    /// Flat by decision (the player walks over them); no side faces. Small decoration prefabs (stones, flowers,
    /// mushrooms) sample every Nth edge cell, then respect visual footprints, minimum gaps and area/count caps.
    /// Choices and yaw use the layout seed; lower quality only hides an already safe subset.
    /// </summary>
    public sealed class BiomeView : MonoBehaviour
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materials = new List<Material>();
        Shader lit;
        readonly List<GameObject> decorations = new List<GameObject>();
        readonly List<(Vector2 point, float radius)> footprints = new List<(Vector2, float)>();
        public int DecorationCount => decorations.Count;
        int quality;
        public void SetQuality(int level)
        {
            quality = Mathf.Clamp(level, 0, 2);
            for (int i = 0; i < decorations.Count; i++) if (decorations[i]) decorations[i].SetActive(i % (quality + 1) == 0);
        }
        public int DrawnPatches { get; private set; }
        public bool Visible { get; private set; }

        public void Initialize() { lit = Shader.Find("MoleHunt/BiomeGround"); }

        /// <param name="blocked">Tests the final jittered centre and visual radius against objects and burrows.</param>
        public void Show(FloorGrid grid, BiomeLayout layout, float lift, bool visible, float edgeWidth = .02f, Func<Vector2, float, bool> blocked = null)
        {
            Clear(); Visible = visible;
            if (grid == null || layout == null || layout.Definitions == null || !visible) return;
            DrawnPatches = layout.Patches.Count;
            var cells = layout.CopyCells();
            for (int b = 0; b < layout.Definitions.Count; b++)
            {
                var definition = layout.Definitions[b]; if (definition == null) continue;
                bool any = false; for (int i = 0; i < cells.Length; i++) if (cells[i] == b) { any = true; break; }
                if (!any) continue;
                bool Outside(int x, int z) => x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth || cells[z * grid.Width + x] != b;
                var fill = Create("Biome " + definition.Id, grid, i => cells[i] == b, lift, Outside);
                
                var tile = new Material(lit) { name = "Biome tile " + definition.Id };
                tile.SetColor("_BaseColor", definition.tileTexture ? Color.white : definition.tileColor);
                if (definition.tileTexture) { tile.SetTexture("_BaseMap", definition.tileTexture); tile.SetTextureScale("_BaseMap", Vector2.one / Mathf.Max(.05f, definition.textureWorldSize)); }
                tile.SetFloat("_Smoothness", definition.smoothness);
                tile.SetFloat("_Feather", Mathf.Clamp(edgeWidth / grid.CellSize, .05f, .45f));
                materials.Add(tile);
                if (fill) fill.GetComponent<MeshRenderer>().sharedMaterial = tile;
                Decorate(grid, definition, b, layout.Seed, Outside, lift, blocked);
            }
        }

        /// <summary>One decoration on every decorationSpacing-th edge cell of the biome's patches, inset a little from the cell centre.</summary>
        void Decorate(FloorGrid grid, BiomeDefinition definition, int biome, int seed, Func<int, int, bool> outside, float lift, Func<Vector2, float, bool> blocked)
        {
            if (definition.decorations == null || definition.decorations.Length == 0) return;
            var random = new System.Random(seed * 31 + biome); int edgeIndex = 0, spacing = Mathf.Max(1, definition.decorationSpacing);
            int cells = 0, placed = 0;
            for (int i = 0; i < grid.Count; i++) if (!outside(i % grid.Width, i / grid.Width)) cells++;
            int limit = Mathf.Clamp(Mathf.CeilToInt(cells * grid.CellSize * grid.CellSize * 4), 1, 12);
            var sizes = new Dictionary<GameObject, float>();
            for (int i = 0; i < grid.Count; i++)
            {
                if (placed >= limit || decorations.Count >= 40) break;
                int x = i % grid.Width, z = i / grid.Width;
                if (outside(x, z)) continue;
                if (!(outside(x - 1, z) || outside(x + 1, z) || outside(x, z - 1) || outside(x, z + 1))) continue;
                if (edgeIndex++ % spacing != 0) continue;
                var prefab = definition.decorations[random.Next(definition.decorations.Length)];
                float yaw = (float)random.NextDouble() * 360, dx = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f, dz = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f;
                if (!prefab) continue;
                Vector2 p = grid.Centre(i) + new Vector2(dx, dz);
                if (!sizes.TryGetValue(prefab, out float radius)) sizes[prefab] = radius = VisualFootprint.PrefabRadius(prefab);
                // The random draws above happen before this test so the layout stays the same whether or not a cell is blocked.
                if (blocked != null && blocked(p, radius)) continue;
                bool overlap = false;
                foreach (var other in footprints)
                    if (Vector2.Distance(p, other.point) < Mathf.Max(.3f, radius + other.radius + .12f)) { overlap = true; break; }
                if (overlap) continue;
                var deco = Instantiate(prefab, transform, false);
                deco.name = "Decoration " + definition.Id;
                deco.transform.localPosition = new Vector3(p.x, lift, p.y); deco.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                footprints.Add((p, radius)); placed++;
                objects.Add(deco); decorations.Add(deco); deco.SetActive((decorations.Count - 1) % (quality + 1) == 0);
            }
        }

        GameObject Create(string name, FloorGrid grid, Func<int, bool> include, float y, Func<int, int, bool> outside)
        {
            var vertices = new List<Vector3>(); var uvs = new List<Vector2>(); var indices = new List<int>();
            var edges = new List<Vector4>(); var cellUvs = new List<Vector2>();
            for (int i = 0; i < grid.Count; i++)
            {
                if (!include(i)) continue;
                Vector2 p = grid.Centre(i); float half = grid.CellSize * .5f; int n = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.y - half)); vertices.Add(new Vector3(p.x - half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y + half)); vertices.Add(new Vector3(p.x + half, y, p.y - half));
                uvs.Add(new Vector2(p.x-half,p.y-half)); uvs.Add(new Vector2(p.x-half,p.y+half));
                uvs.Add(new Vector2(p.x+half,p.y+half)); uvs.Add(new Vector2(p.x+half,p.y-half));
                int x=i%grid.Width, z=i/grid.Width;
                var border = new Vector4(outside(x-1,z)?1:0, outside(x+1,z)?1:0, outside(x,z-1)?1:0, outside(x,z+1)?1:0);
                for (int j=0;j<4;j++) edges.Add(border);
                cellUvs.Add(Vector2.zero); cellUvs.Add(Vector2.up); cellUvs.Add(Vector2.one); cellUvs.Add(Vector2.right);
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2); indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
            return Build(name, vertices, uvs, indices, edges, cellUvs);
        }

        GameObject Build(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> indices, List<Vector4> edges, List<Vector2> cellUvs)
        {
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetUVs(1, edges); mesh.SetUVs(2, cellUvs); mesh.SetUVs(0, uvs); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = true;
            objects.Add(go);
            return go;
        }

        public void Clear()
        {
            DrawnPatches = 0;
            foreach (var go in objects) if (go) Destroy(go);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            foreach (var material in materials) if (material) Destroy(material);
            objects.Clear(); meshes.Clear(); materials.Clear(); decorations.Clear(); footprints.Clear();
        }
        void OnDestroy() => Clear();
    }
}
