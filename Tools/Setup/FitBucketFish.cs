using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class FitBucketFish
{
    public static object Apply()
    {
        var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectAsset>(
            "Assets/_Project/Games/MoleHunt/Settings/Objects/Object Bait Bucket.asset"
        );
        var source = Object.Instantiate(d.fruitPrefab);
        const float fittedScale = .6f;
        source.transform.localScale *= fittedScale;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
        {
            int offset = vertices.Count;
            vertices.AddRange(filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v)));
            triangles.AddRange(filter.sharedMesh.triangles.Select(i => i + offset));
        }
        Object.DestroyImmediate(source);
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var points = vertices.Distinct().ToArray();
        var centre = mesh.bounds.center;
        var colliders = new MeshCollider[3];
        var positions = new Vector3[3];
        var angles = new Vector3[3];
        var rotations = new Quaternion[3];
        int best = 0,
            attempts = 0;
        try
        {
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Fish fit " + i);
                colliders[i] = go.AddComponent<MeshCollider>();
                colliders[i].sharedMesh = mesh;
                colliders[i].convex = true;
                colliders[i].contactOffset = .0001f;
            }
            var random = new System.Random(57129);
            float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int trial = 0; trial < 400; trial++)
            {
                int placed = 0;
                for (int fish = 0; fish < 3; fish++)
                {
                    bool found = false;
                    for (int candidate = 0; candidate < 1200; candidate++)
                    {
                        attempts++;
                        var euler = new Vector3(
                            Range(0, 90) * (random.Next(2) == 0 ? -1 : 1),
                            Range(0, 360),
                            Range(0, 360)
                        );
                        var q = Quaternion.Euler(euler);
                        var p =
                            new Vector3(Range(-.022f, .022f), Range(.035f, .10f), Range(-.022f, .022f)) - q * centre;
                        bool inside = true;
                        float top = 0;
                        foreach (var v in points)
                        {
                            var w = p + q * v;
                            // The bucket tapers toward its base; leave clearance below the rim too.
                            float radius = Mathf.Lerp(.041f, .0515f, Mathf.Clamp01((w.y - .015f) / .115f));
                            if (w.y < .014f || w.y > .145f || new Vector2(w.x, w.z).sqrMagnitude > radius * radius)
                            {
                                inside = false;
                                break;
                            }
                            top = Mathf.Max(top, w.y);
                        }
                        if (
                            !inside
                            || top
                                < (
                                    fish == 0 ? .118f
                                    : fish == 1 ? .108f
                                    : .085f
                                )
                        )
                            continue;
                        bool overlaps = false;
                        for (int j = 0; j < fish; j++)
                            if (
                                Physics.ComputePenetration(
                                    colliders[fish],
                                    p,
                                    q,
                                    colliders[j],
                                    positions[j],
                                    rotations[j],
                                    out _,
                                    out float depth
                                )
                                && depth > .0005f
                            )
                            {
                                overlaps = true;
                                break;
                            }
                        if (overlaps)
                            continue;
                        positions[fish] = p;
                        rotations[fish] = q;
                        angles[fish] = euler;
                        found = true;
                        placed++;
                        break;
                    }
                    if (!found)
                        break;
                }
                best = Mathf.Max(best, placed);
                if (placed != 3)
                    continue;
                d.foodScale = fittedScale;
                d.stockPositions = positions;
                d.stockEulerAngles = angles;
                EditorUtility.SetDirty(d);
                AssetDatabase.SaveAssets();
                return new
                {
                    success = true,
                    attempts,
                    points = points.Length,
                    positions = positions.Select(p => p.ToString("F5")).ToArray(),
                    angles = angles.Select(p => p.ToString("F3")).ToArray(),
                };
            }
            return new
            {
                success = false,
                best,
                attempts,
                points = points.Length,
            };
        }
        finally
        {
            foreach (var c in colliders)
                if (c)
                    Object.DestroyImmediate(c.gameObject);
            Object.DestroyImmediate(mesh);
        }
    }

    public static object LayFishOnSide()
    {
        if (Application.isPlaying)
            throw new InvalidOperationException("Exit Play before editing assets.");
        const string path = "Assets/_Project/Engine/Models/Objects/Fish/Fish.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var model = root.transform.GetChild(0);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.Euler(0, 0, 90);
            var b = Bounds(root);
            model.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return new { size = Bounds(root).size.ToString() };
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Bounds Bounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        var b = renderers[0].bounds;
        foreach (var r in renderers)
            b.Encapsulate(r.bounds);
        return b;
    }
}
