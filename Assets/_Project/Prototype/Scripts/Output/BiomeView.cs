using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Draws the biome patches: one flat merged mesh per biome (Lit, tile texture or placeholder colour) plus a thin
    /// outline (strips of edgeWidth along every cell side that faces out of the patch), lifted like the burrows so AR
    /// depth noise does not flicker through them.
    /// Flat by decision (the player walks over them); no side faces. Small decoration prefabs (stones, flowers,
    /// mushrooms) stand on every Nth edge cell (BiomeDefinition.decorationSpacing, 6 by default), chosen and turned by
    /// the layout seed, so a biome reads at a glance without cluttering the floor.
    /// </summary>
    public sealed class BiomeView : MonoBehaviour
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materials = new List<Material>();
        Shader lit;
        public int DrawnPatches { get; private set; }
        public bool Visible { get; private set; }

        public void Initialize() { lit = Shader.Find("Universal Render Pipeline/Lit"); }

        /// <param name="blocked">Points where no decoration may stand (the touch objects' targets); null allows every edge cell.</param>
        public void Show(FloorGrid grid, BiomeLayout layout, float lift, bool visible, float edgeWidth = .02f, Func<Vector2, bool> blocked = null)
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
                var fill = Create("Biome " + definition.Id, grid, i => cells[i] == b, lift, 0, true);
                var edge = CreateOutline("Biome edge " + definition.Id, grid, i => cells[i] == b, Outside, lift + .0005f, edgeWidth);
                var tile = new Material(lit) { name = "Biome tile " + definition.Id };
                tile.SetColor("_BaseColor", definition.tileTexture ? Color.white : definition.tileColor);
                if (definition.tileTexture) { tile.SetTexture("_BaseMap", definition.tileTexture); tile.SetTextureScale("_BaseMap", Vector2.one); }
                var border = new Material(lit) { name = "Biome edge " + definition.Id }; border.SetColor("_BaseColor", definition.edgeColor);
                materials.Add(tile); materials.Add(border);
                if (fill) fill.GetComponent<MeshRenderer>().sharedMaterial = tile;
                if (edge) edge.GetComponent<MeshRenderer>().sharedMaterial = border;
                Decorate(grid, definition, b, layout.Seed, Outside, lift, blocked);
            }
        }

        /// <summary>One decoration on every decorationSpacing-th edge cell of the biome's patches, inset a little from the cell centre.</summary>
        void Decorate(FloorGrid grid, BiomeDefinition definition, int biome, int seed, Func<int, int, bool> outside, float lift, Func<Vector2, bool> blocked)
        {
            if (definition.decorations == null || definition.decorations.Length == 0) return;
            var random = new System.Random(seed * 31 + biome); int edgeIndex = 0, spacing = Mathf.Max(1, definition.decorationSpacing);
            for (int i = 0; i < grid.Count; i++)
            {
                int x = i % grid.Width, z = i / grid.Width;
                if (outside(x, z)) continue;
                if (!(outside(x - 1, z) || outside(x + 1, z) || outside(x, z - 1) || outside(x, z + 1))) continue;
                if (edgeIndex++ % spacing != 0) continue;
                var prefab = definition.decorations[random.Next(definition.decorations.Length)];
                float yaw = (float)random.NextDouble() * 360, dx = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f, dz = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f;
                if (!prefab) continue;
                Vector2 p = grid.Centre(i);
                // The random draws above happen before this test so the layout stays the same whether or not a cell is blocked.
                if (blocked != null && blocked(p)) continue;
                var deco = Instantiate(prefab, transform, false);
                deco.name = "Decoration " + definition.Id;
                deco.transform.localPosition = new Vector3(p.x + dx, lift, p.y + dz); deco.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                objects.Add(deco);
            }
        }

        /// <summary>Strips of the given width just inside every cell side that faces out of the patch; the full cell length, so corners meet.</summary>
        GameObject CreateOutline(string name, FloorGrid grid, Func<int, bool> include, Func<int, int, bool> outside, float y, float width)
        {
            width = Mathf.Clamp(width, 0, grid.CellSize * .5f);
            if (width <= 0) return null;
            var vertices = new List<Vector3>(); var uvs = new List<Vector2>(); var indices = new List<int>();
            void Quad(float x0, float z0, float x1, float z1)
            {
                int n = vertices.Count;
                vertices.Add(new Vector3(x0, y, z0)); vertices.Add(new Vector3(x0, y, z1)); vertices.Add(new Vector3(x1, y, z1)); vertices.Add(new Vector3(x1, y, z0));
                uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2); indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
            for (int i = 0; i < grid.Count; i++)
            {
                if (!include(i)) continue;
                int x = i % grid.Width, z = i / grid.Width;
                Vector2 p = grid.Centre(i); float half = grid.CellSize * .5f;
                if (outside(x - 1, z)) Quad(p.x - half, p.y - half, p.x - half + width, p.y + half);
                if (outside(x + 1, z)) Quad(p.x + half - width, p.y - half, p.x + half, p.y + half);
                if (outside(x, z - 1)) Quad(p.x - half, p.y - half, p.x + half, p.y - half + width);
                if (outside(x, z + 1)) Quad(p.x - half, p.y + half - width, p.x + half, p.y + half);
            }
            return Build(name, vertices, uvs, indices);
        }

        GameObject Create(string name, FloorGrid grid, Func<int, bool> include, float y, float inset, bool uvPerCell)
        {
            var vertices = new List<Vector3>(); var uvs = new List<Vector2>(); var indices = new List<int>();
            for (int i = 0; i < grid.Count; i++)
            {
                if (!include(i)) continue;
                Vector2 p = grid.Centre(i); float half = grid.CellSize * .5f - inset; int n = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.y - half)); vertices.Add(new Vector3(p.x - half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y + half)); vertices.Add(new Vector3(p.x + half, y, p.y - half));
                // One texture repeat per cell: pixel-style tiles read as blocks.
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2); indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            }
            return Build(name, vertices, uvs, indices);
        }

        GameObject Build(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> indices)
        {
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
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
            objects.Clear(); meshes.Clear(); materials.Clear();
        }
        void OnDestroy() => Clear();
    }
}
