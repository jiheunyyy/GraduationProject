using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Object;

namespace ArHunt
{
    internal sealed class BoardFloorView : IDisposable
    {
        const string ObservedFloorName = "PC observed floor";
        readonly Transform transform;
        readonly Material observedMaterial,
            walkableMaterial,
            outsideMaterial;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materialColors = new List<Material>(),
            interpolatedColors = new List<Material>();
        GameObject gridRoot;
        bool DebugVisible;

        public BoardFloorView(Transform root, Material observed, Material walkable, Material outside)
        {
            transform = root;
            observedMaterial = observed;
            walkableMaterial = walkable;
            outsideMaterial = outside;
        }

        public void Initialize(FloorGrid grid)
        {
            gridRoot = new GameObject("Debug floor cells - observed / movement only / excluded");
            gridRoot.transform.SetParent(transform, false);
            EnsureMaterialColors();
            SetGrid(grid);
            if (grid != null)
            {
                var floor = new GameObject(ObservedFloorName);
                floor.transform.SetParent(transform, false);
                for (int i = 0; i < FloorMaterials.Count; i++)
                    CreateCellMesh(
                        "Floor " + (FloorMaterial)i,
                        grid,
                        0,
                        materialColors[i],
                        floor.transform,
                        0,
                        .002f,
                        i
                    );
            }
        }

        public void SetDebug(bool enabled)
        {
            DebugVisible = enabled;
            if (enabled && gridRoot)
                BuildDebugCells();
            if (gridRoot)
                gridRoot.SetActive(enabled);
        }

        public void SetCameraBackground(bool value)
        {
            var floor = transform.Find(ObservedFloorName);
            if (floor)
                floor.gameObject.SetActive(!value);
        }

        FloorGrid debugGrid,
            builtDebugGrid;

        /// <summary>One tinted material per floor material, shared by the PC floor and the debug cells (made on first use, not only with the debug view).</summary>
        void EnsureMaterialColors()
        {
            if (materialColors.Count > 0)
                return;
            for (int i = 0; i < FloorMaterials.Count; i++)
            {
                var mat = new Material(observedMaterial) { name = "Debug material " + (FloorMaterial)i };
                mat.color = FloorMaterials.Tint((FloorMaterial)i);
                materialColors.Add(mat);
                var pale = new Material(observedMaterial) { name = "Interpolated material " + (FloorMaterial)i };
                var tint = Color.Lerp(mat.color, Color.white, .55f);
                tint.a = mat.color.a * .45f;
                pale.color = tint;
                interpolatedColors.Add(pale);
            }
        }

        /// <summary>Remembers the floor; the direct and interpolated debug cell meshes are (re)built only while the debug view is on (phone scan: every snapshot).</summary>
        public void SetGrid(FloorGrid grid)
        {
            debugGrid = grid;
            if (DebugVisible)
                BuildDebugCells();
            else
                ClearDebugCells();
        }

        void ClearDebugCells()
        {
            if (builtDebugGrid == null)
                return;
            foreach (var filter in gridRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                meshes.Remove(filter.sharedMesh);
                Destroy(filter.sharedMesh);
            }
            foreach (Transform child in gridRoot.transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            builtDebugGrid = null;
        }

        void BuildDebugCells()
        {
            if (ReferenceEquals(builtDebugGrid, debugGrid))
                return;
            ClearDebugCells();
            var grid = debugGrid;
            builtDebugGrid = grid;
            if (grid == null)
                return;
            CreateCellMesh("Observed cells", grid, 0, observedMaterial, gridRoot.transform, .012f, .006f);
            CreateCellMesh("Movement-only cells", grid, 1, walkableMaterial, gridRoot.transform, .012f, .006f);
            CreateCellMesh("Excluded cells", grid, 2, outsideMaterial, gridRoot.transform, .012f, .006f);
            EnsureMaterialColors();
            for (int i = 0; i < FloorMaterials.Count; i++)
            {
                CreateCellMesh(
                    "Material " + (FloorMaterial)i,
                    grid,
                    -1,
                    materialColors[i],
                    gridRoot.transform,
                    .016f,
                    grid.CellSize * .22f,
                    i,
                    MaterialSource.Direct
                );
                CreateCellMesh(
                    "Interpolated " + (FloorMaterial)i,
                    grid,
                    -1,
                    interpolatedColors[i],
                    gridRoot.transform,
                    .016f,
                    grid.CellSize * .22f,
                    i,
                    MaterialSource.Interpolated
                );
            }
            gridRoot.SetActive(DebugVisible);
        }

        /// <summary>
        /// One flat quad per matching cell, merged into a single mesh. category: 0 observed, 1 movement-only,
        /// 2 excluded, -1 any; materialIndex filters walkable cells by material (-1 any). Shared with the
        /// shadow receiver (FieldLighting) and, later, the biome tiles.
        /// </summary>
        public static Mesh BuildCellMesh(
            string name,
            FloorGrid grid,
            int category,
            float y,
            float inset,
            int materialIndex = -1,
            MaterialSource? source = null
        )
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int i = 0; i < grid.Count; i++)
            {
                var cell = grid[i];
                int kind =
                    cell.Observed ? 0
                    : cell.Walkable ? 1
                    : 2;
                if (category >= 0 && kind != category)
                    continue;
                // Movement-only/unknown cells use Earth for gameplay fallback, not as a colour observation.
                if (
                    materialIndex >= 0
                    && (cell.Source == MaterialSource.Unknown || !cell.Walkable || (int)cell.Material != materialIndex)
                )
                    continue;
                if (source.HasValue && cell.Source != source.Value)
                    continue;
                Vector2 p = grid.Centre(i);
                float half = grid.CellSize * .5f - inset;
                int n = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.y - half));
                vertices.Add(new Vector3(p.x - half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y + half));
                vertices.Add(new Vector3(p.x + half, y, p.y - half));
                indices.Add(n);
                indices.Add(n + 1);
                indices.Add(n + 2);
                indices.Add(n);
                indices.Add(n + 2);
                indices.Add(n + 3);
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void CreateCellMesh(
            string name,
            FloorGrid grid,
            int category,
            Material material,
            Transform parent,
            float y,
            float inset,
            int materialIndex = -1,
            MaterialSource? source = null
        )
        {
            var mesh = BuildCellMesh(name, grid, category, y, inset, materialIndex, source);
            meshes.Add(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Dispose()
        {
            if (gridRoot)
                Destroy(gridRoot);
            var floor = transform.Find(ObservedFloorName);
            if (floor)
                Destroy(floor.gameObject);
            foreach (var mesh in meshes)
                if (mesh)
                    Destroy(mesh);
            foreach (var material in materialColors)
                if (material)
                    Destroy(material);
            foreach (var material in interpolatedColors)
                if (material)
                    Destroy(material);
        }
    }
}
