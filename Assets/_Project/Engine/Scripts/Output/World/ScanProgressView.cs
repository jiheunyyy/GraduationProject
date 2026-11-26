using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Object;

namespace ArHunt
{
    internal sealed class ScanProgressView : IDisposable
    {
        readonly Transform transform;
        readonly Material signalMaterial;

        public ScanProgressView(Transform root, Material signal)
        {
            transform = root;
            signalMaterial = signal;
        }

        GameObject scanProgress;
        Mesh scanMesh;
        Material scanMaterial,
            scanOutsideMaterial;
        bool dotsLocked;
        int scanCells = -1;
        float nextScanVisual;

        public void ClearScanProgress()
        {
            scanCells = -1;
            nextScanVisual = 0;
            if (scanMesh)
                scanMesh.Clear();
            if (scanProgress)
                scanProgress.SetActive(false);
        }

        public void ShowScanProgress(ArFloorScanner scanner, bool visible)
        {
            if (scanProgress)
                scanProgress.SetActive(visible);
            var collected = scanner.Collected;
            if (
                !visible
                || (scanner.ObservationRevision == scanCells && scanner.AreaLocked == dotsLocked)
                || Time.unscaledTime < nextScanVisual
            )
                return;
            nextScanVisual = Time.unscaledTime + .5f;
            scanCells = scanner.ObservationRevision;
            dotsLocked = scanner.AreaLocked;
            if (collected == null || collected.ObservedCount == 0)
            {
                if (scanMesh)
                    scanMesh.Clear();
                if (scanProgress)
                    scanProgress.SetActive(false);
                return;
            }
            if (!scanProgress)
            {
                scanProgress = new GameObject("Accepted scan dots", typeof(MeshFilter), typeof(MeshRenderer));
                scanProgress.transform.SetParent(transform, false);
                scanMesh = new Mesh
                {
                    name = "Accepted scan dots",
                    indexFormat = IndexFormat.UInt32,
                    subMeshCount = 2,
                };
                scanMaterial = new Material(signalMaterial) { color = Color.white };
                // Cells collected outside the locked maximum area stay visible but dim: scanned, not in play.
                scanOutsideMaterial = new Material(signalMaterial) { color = new Color(.45f, .45f, .45f) };
                scanProgress.GetComponent<MeshFilter>().sharedMesh = scanMesh;
                scanProgress.GetComponent<MeshRenderer>().sharedMaterials = new[] { scanMaterial, scanOutsideMaterial };
            }
            // Raw collected cells, not the clipped board: dots appear from the first observation,
            // before the automatic centre exists.
            var vertices = new List<Vector3>();
            var inside = new List<int>();
            var outside = new List<int>();
            var inPlayCells = new HashSet<Vector2Int>();
            const int sides = 10;
            float size = collected.CellSize,
                radius = Mathf.Min(.012f, size * .15f);
            // Raw cells plus the gap cells the board filled in (FloorGridBuilder.FillGaps), so the dots and the
            // outline show the floor the game actually uses.
            var keys = new List<Vector2Int>(collected.ObservedKeys);
            var raw = new HashSet<Vector2Int>(keys);
            var board = scanner.Snapshot();
            if (board != null)
                for (int i = 0; i < board.Count; i++)
                {
                    if (!board[i].Observed)
                        continue;
                    var c = board.Centre(i);
                    var cell = new Vector2Int(Mathf.FloorToInt(c.x / size), Mathf.FloorToInt(c.y / size));
                    if (raw.Add(cell))
                        keys.Add(cell);
                }
            foreach (var key in keys)
            {
                var p = ((Vector2)key + Vector2.one * .5f) * size;
                bool inPlay = scanner.InPlay(key);
                if (inPlay)
                    inPlayCells.Add(key);
                var triangles = inPlay ? inside : outside;
                float r = inPlay ? radius : radius * .7f;
                int first = vertices.Count;
                vertices.Add(new Vector3(p.x, .018f, p.y));
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * Mathf.PI * 2 / sides;
                    vertices.Add(new Vector3(p.x + Mathf.Cos(angle) * r, .018f, p.y + Mathf.Sin(angle) * r));
                    triangles.Add(first);
                    triangles.Add(first + 1 + (j + 1) % sides);
                    triangles.Add(first + 1 + j);
                }
            }
            // Thin outline along the edge of the scanned play area: it grows with the scan and can
            // never grow past the locked maximum area.
            const float half = .003f,
                lift = .019f;
            void Edge(float x0, float z0, float x1, float z1)
            {
                float minX = Mathf.Min(x0, x1) - half,
                    maxX = Mathf.Max(x0, x1) + half;
                float minZ = Mathf.Min(z0, z1) - half,
                    maxZ = Mathf.Max(z0, z1) + half;
                int first = vertices.Count;
                vertices.Add(new Vector3(minX, lift, minZ));
                vertices.Add(new Vector3(maxX, lift, minZ));
                vertices.Add(new Vector3(maxX, lift, maxZ));
                vertices.Add(new Vector3(minX, lift, maxZ));
                inside.Add(first);
                inside.Add(first + 3);
                inside.Add(first + 2);
                inside.Add(first);
                inside.Add(first + 2);
                inside.Add(first + 1);
            }
            // Only the outer edge: unscanned gaps inside the area and tiny specks (< 10 cells) get no
            // outline, otherwise every missing cell would draw its own small square.
            var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
            var queue = new Queue<Vector2Int>();
            var outlined = new HashSet<Vector2Int>();
            var unvisited = new HashSet<Vector2Int>(inPlayCells);
            foreach (var start in inPlayCells)
            {
                if (!unvisited.Remove(start))
                    continue;
                var component = new List<Vector2Int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    component.Add(current);
                    foreach (var d in directions)
                        if (unvisited.Remove(current + d))
                            queue.Enqueue(current + d);
                }
                if (component.Count >= 10)
                    outlined.UnionWith(component);
            }
            if (outlined.Count > 0)
            {
                var min = new Vector2Int(int.MaxValue, int.MaxValue);
                var max = new Vector2Int(int.MinValue, int.MinValue);
                foreach (var key in outlined)
                {
                    min = Vector2Int.Min(min, key);
                    max = Vector2Int.Max(max, key);
                }
                min -= Vector2Int.one;
                max += Vector2Int.one;
                // Flood the empty space from the bounding frame; gaps it cannot reach are interior.
                var exterior = new HashSet<Vector2Int> { min };
                queue.Enqueue(min);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    foreach (var d in directions)
                    {
                        var next = current + d;
                        if (
                            next.x < min.x
                            || next.y < min.y
                            || next.x > max.x
                            || next.y > max.y
                            || outlined.Contains(next)
                            || !exterior.Add(next)
                        )
                            continue;
                        queue.Enqueue(next);
                    }
                }
                foreach (var key in outlined)
                {
                    float x0 = key.x * size,
                        z0 = key.y * size,
                        x1 = x0 + size,
                        z1 = z0 + size;
                    if (exterior.Contains(key + Vector2Int.left))
                        Edge(x0, z0, x0, z1);
                    if (exterior.Contains(key + Vector2Int.right))
                        Edge(x1, z0, x1, z1);
                    if (exterior.Contains(key + Vector2Int.down))
                        Edge(x0, z0, x1, z0);
                    if (exterior.Contains(key + Vector2Int.up))
                        Edge(x0, z1, x1, z1);
                }
            }
            scanMesh.Clear();
            scanMesh.subMeshCount = 2;
            scanMesh.SetVertices(vertices);
            scanMesh.SetTriangles(inside, 0);
            scanMesh.SetTriangles(outside, 1);
            scanMesh.RecalculateBounds();
            scanProgress.SetActive(true);
        }

        public void Dispose()
        {
            if (scanProgress)
                Destroy(scanProgress);
            if (scanMesh)
                Destroy(scanMesh);
            if (scanMaterial)
                Destroy(scanMaterial);
            if (scanOutsideMaterial)
                Destroy(scanOutsideMaterial);
        }
    }
}
