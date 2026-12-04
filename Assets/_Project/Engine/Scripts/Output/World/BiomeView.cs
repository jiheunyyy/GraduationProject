using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArHunt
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
            for (int i = 0; i < decorations.Count; i++)
                if (decorations[i])
                    decorations[i].SetActive(i % (quality + 1) == 0);
        }

        public int DrawnPatches { get; private set; }
        public bool Visible { get; private set; }

        public void Initialize()
        {
            lit = Shader.Find(EngineResources.BiomeGroundShader);
        }

        /// <param name="blocked">Tests the final jittered centre and visual radius against objects and burrows.</param>
        public void Show(
            FloorGrid grid,
            BiomeLayout layout,
            float lift,
            bool visible,
            float featherWidth = .02f,
            Func<Vector2, float, bool> blocked = null,
            BiomeDecorationSettings decorationSettings = null,
            FloorGrid ground = null
        )
        {
            Clear();
            Visible = visible;
            if (grid == null || layout == null || layout.Definitions == null || !visible)
                return;
            decorationSettings ??= new BiomeDecorationSettings();
            decorationSettings.Validate();
            DrawnPatches = layout.Patches.Count;
            var cells = layout.CopyCells();
            for (int b = 0; b < layout.Definitions.Count; b++)
            {
                var definition = (BiomeAsset)layout.Definitions[b];
                if (definition == null)
                    continue;
                bool any = false;
                for (int i = 0; i < cells.Length; i++)
                    if (cells[i] == b)
                    {
                        any = true;
                        break;
                    }
                if (!any)
                    continue;
                bool Outside(int x, int z) =>
                    x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth || cells[z * grid.Width + x] != b;
                var fill = Create("Biome " + definition.Id, grid, i => cells[i] == b, lift, Outside, ground ?? grid);

                var tile = new Material(lit) { name = "Biome tile " + definition.Id };
                tile.SetColor("_BaseColor", definition.tileTexture ? Color.white : definition.tileColor);
                if (definition.tileTexture)
                {
                    tile.SetTexture("_BaseMap", definition.tileTexture);
                    tile.SetTextureScale("_BaseMap", Vector2.one / Mathf.Max(.05f, definition.textureWorldSize));
                }
                tile.SetFloat("_Smoothness", definition.smoothness);
                tile.SetFloat("_Feather", Mathf.Clamp(featherWidth / grid.CellSize, .05f, .45f));
                materials.Add(tile);
                if (fill)
                    fill.GetComponent<MeshRenderer>().sharedMaterial = tile;
                Decorate(grid, definition, b, layout.Seed, Outside, lift, blocked, decorationSettings, ground ?? grid);
            }
        }

        /// <summary>One decoration on every decorationSpacing-th edge cell of the biome's patches, inset a little from the cell centre.</summary>
        void Decorate(
            FloorGrid grid,
            BiomeAsset definition,
            int biome,
            int seed,
            Func<int, int, bool> outside,
            float lift,
            Func<Vector2, float, bool> blocked,
            BiomeDecorationSettings settings,
            FloorGrid ground
        )
        {
            if (
                !float.IsFinite(definition.decorationsPerSquareMetre)
                || definition.decorationsPerSquareMetre < 0
                || definition.maximumDecorations < 0
            )
                throw new ArgumentException("Check the density and the maximum count of the biome's decorations.");
            if (definition.decorations == null || definition.decorations.Length == 0)
                return;
            var random = new System.Random(seed * 31 + biome);
            int edgeIndex = 0,
                spacing = Mathf.Max(1, definition.decorationSpacing);
            int cells = 0,
                placed = 0;
            for (int i = 0; i < grid.Count; i++)
                if (!outside(i % grid.Width, i / grid.Width))
                    cells++;
            int limit = Mathf.Min(
                Mathf.CeilToInt(cells * grid.CellSize * grid.CellSize * definition.decorationsPerSquareMetre),
                definition.maximumDecorations
            );
            var sizes = new Dictionary<GameObject, float>();
            for (int i = 0; i < grid.Count; i++)
            {
                if (placed >= limit || decorations.Count >= settings.maximumTotal)
                    break;
                int x = i % grid.Width,
                    z = i / grid.Width;
                if (outside(x, z))
                    continue;
                if (!(outside(x - 1, z) || outside(x + 1, z) || outside(x, z - 1) || outside(x, z + 1)))
                    continue;
                if (edgeIndex++ % spacing != 0)
                    continue;
                var prefab = definition.decorations[random.Next(definition.decorations.Length)];
                float yaw = (float)random.NextDouble() * 360,
                    dx = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f,
                    dz = ((float)random.NextDouble() - .5f) * grid.CellSize * .4f;
                if (!prefab)
                    continue;
                var local = new Vector2(.5f + dx / grid.CellSize, .5f + dz / grid.CellSize);
                var cuts = CornerCuts(x, z, outside);
                // Keep the decoration centre inside the visible surface before applying footprint exclusions.
                for (int corner = 0; corner < 4; corner++)
                    if (cuts[corner] > 0)
                    {
                        float gap = CornerDistance(local, corner) - cuts[corner];
                        if (gap < .16f)
                            local += CornerNormal(corner) * ((.16f - gap) * .5f);
                    }
                Vector2 p = grid.Centre(i) + (local - Vector2.one * .5f) * grid.CellSize;
                if (!sizes.TryGetValue(prefab, out float radius))
                    sizes[prefab] = radius = PrefabFootprint.Radius(prefab);
                // The random draws above happen before this test so the layout stays the same whether or not a cell is blocked.
                if (blocked != null && blocked(p, radius))
                    continue;
                bool overlap = false;
                foreach (var other in footprints)
                    if (
                        Vector2.Distance(p, other.point)
                        < Mathf.Max(settings.minimumSpacing, radius + other.radius + settings.footprintGap)
                    )
                    {
                        overlap = true;
                        break;
                    }
                if (overlap)
                    continue;
                var deco = Instantiate(prefab, transform, false);
                deco.name = "Decoration " + definition.Id;
                deco.transform.localPosition = new Vector3(p.x, ground.SurfaceHeight(p) + lift, p.y);
                deco.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                footprints.Add((p, radius));
                placed++;
                objects.Add(deco);
                decorations.Add(deco);
                deco.SetActive((decorations.Count - 1) % (quality + 1) == 0);
            }
        }

        GameObject Create(
            string name,
            FloorGrid grid,
            Func<int, bool> include,
            float y,
            Func<int, int, bool> outside,
            FloorGrid ground
        )
        {
            var mesh = BuildSurfaceMesh(name, grid, include, y, outside, ground);
            if (!mesh)
                return null;
            meshes.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            objects.Add(go);
            return go;
        }

        // Order: bottom-left, top-left, top-right, bottom-right. Distances are in cell units.
        static Vector2 CornerNormal(int corner) =>
            corner == 0 ? new Vector2(1, 1)
            : corner == 1 ? new Vector2(1, -1)
            : corner == 2 ? new Vector2(-1, -1)
            : new Vector2(-1, 1);

        static float CornerDistance(Vector2 p, int corner) =>
            corner == 0 ? p.x + p.y
            : corner == 1 ? p.x + 1 - p.y
            : corner == 2 ? 2 - p.x - p.y
            : 1 - p.x + p.y;

        static Vector4 CornerCuts(int x, int z, Func<int, int, bool> outside)
        {
            bool left = outside(x - 1, z),
                right = outside(x + 1, z),
                bottom = outside(x, z - 1),
                top = outside(x, z + 1);
            int sides = (left ? 1 : 0) + (right ? 1 : 0) + (bottom ? 1 : 0) + (top ? 1 : 0);
            // A full-cell diagonal joins consecutive staircase steps. Preserve narrow tips and single cells.
            float cut = sides > 2 ? .45f : 1;
            // Zero also feathers a concave vertex, where two diagonal segments can meet across cells.
            // Negative means no boundary at this corner.
            return new Vector4(
                left && bottom ? cut
                    : outside(x - 1, z - 1) ? 0
                    : -1,
                left && top ? cut
                    : outside(x - 1, z + 1) ? 0
                    : -1,
                right && top ? cut
                    : outside(x + 1, z + 1) ? 0
                    : -1,
                right && bottom ? cut
                    : outside(x + 1, z - 1) ? 0
                    : -1
            );
        }

        /// <summary>Clip convex cell corners inward; the logical layout and all exclusions remain untouched.</summary>
        public static Mesh BuildSurfaceMesh(
            string name,
            FloorGrid grid,
            Func<int, bool> include,
            float y,
            Func<int, int, bool> outside,
            FloorGrid ground = null
        )
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            var edges = new List<Vector4>();
            var cellUvs = new List<Vector2>();
            var cutData = new List<Vector4>();
            var polygon = new List<Vector2>(8);
            var clipped = new List<Vector2>(8);
            for (int i = 0; i < grid.Count; i++)
            {
                if (!include(i))
                    continue;
                int x = i % grid.Width,
                    z = i / grid.Width;
                var cuts = CornerCuts(x, z, outside);
                polygon.Clear();
                polygon.Add(Vector2.zero);
                polygon.Add(Vector2.up);
                polygon.Add(Vector2.one);
                polygon.Add(Vector2.right);
                for (int corner = 0; corner < 4; corner++)
                {
                    if (cuts[corner] <= 0)
                        continue;
                    clipped.Clear();
                    for (int j = 0; j < polygon.Count; j++)
                    {
                        var a = polygon[j];
                        var b = polygon[(j + 1) % polygon.Count];
                        float da = CornerDistance(a, corner) - cuts[corner],
                            db = CornerDistance(b, corner) - cuts[corner];
                        if (da >= 0)
                            clipped.Add(a);
                        if ((da < 0 && db > 0) || (da > 0 && db < 0))
                            clipped.Add(Vector2.Lerp(a, b, da / (da - db)));
                    }
                    var swap = polygon;
                    polygon = clipped;
                    clipped = swap;
                }
                Vector2 p = grid.Centre(i);
                int n = vertices.Count;
                var border = new Vector4(
                    outside(x - 1, z) ? 1 : 0,
                    outside(x + 1, z) ? 1 : 0,
                    outside(x, z - 1) ? 1 : 0,
                    outside(x, z + 1) ? 1 : 0
                );
                foreach (var local in polygon)
                {
                    Vector2 world = p + (local - Vector2.one * .5f) * grid.CellSize;
                    vertices.Add(new Vector3(world.x, (ground ?? grid).SurfaceHeight(world) + y, world.y));
                    uvs.Add(world);
                    edges.Add(border);
                    cellUvs.Add(local);
                    cutData.Add(cuts);
                }
                for (int j = 1; j + 1 < polygon.Count; j++)
                {
                    indices.Add(n);
                    indices.Add(n + j);
                    indices.Add(n + j + 1);
                }
            }
            if (vertices.Count == 0)
                return null;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(1, edges);
            mesh.SetUVs(2, cellUvs);
            mesh.SetUVs(3, cutData);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Clear()
        {
            DrawnPatches = 0;
            foreach (var go in objects)
                if (go)
                    Destroy(go);
            foreach (var mesh in meshes)
                if (mesh)
                    Destroy(mesh);
            foreach (var material in materials)
                if (material)
                    Destroy(material);
            objects.Clear();
            meshes.Clear();
            materials.Clear();
            decorations.Clear();
            footprints.Clear();
        }

        void OnDestroy() => Clear();
    }
}
