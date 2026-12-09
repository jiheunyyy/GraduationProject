using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Object;

namespace ArHunt
{
    internal sealed class BoardPlacementView : IDisposable
    {
        readonly Transform transform;
        readonly Material signalMaterial,
            requestMaterial;
        GameObject obstacleRoot;
        int shownObstacleRevision = -1;
        readonly Dictionary<int, LineRenderer> obstacleOutlines = new Dictionary<int, LineRenderer>();
        readonly Dictionary<int, GameObject> obstacleProps = new Dictionary<int, GameObject>();
        public bool CameraBackground;

        public BoardPlacementView(Transform root, Material signal, Material request)
        {
            transform = root;
            signalMaterial = signal;
            requestMaterial = request;
        }

        public void Clear()
        {
            if (obstacleRoot)
                Destroy(obstacleRoot);
            obstacleOutlines.Clear();
            obstacleProps.Clear();
            shownObstacleRevision = -1;
            if (placementRing)
                placementRing.SetActive(false);
        }

        public void Reset()
        {
            Clear();
            obstacleRoot = new GameObject("Accepted obstacles");
            obstacleRoot.transform.SetParent(transform, false);
        }

        public void Present(HuntSimulation simulation, float obstacleRadius)
        {
            // Obstacle markers follow the navigation's obstacle set by id: added on registration, removed on release (stage 1).
            if (simulation.Navigation.Revision != shownObstacleRevision)
            {
                shownObstacleRevision = simulation.Navigation.Revision;
                var ids = simulation.Navigation.ObstacleIds;
                var keep = new HashSet<int>(ids);
                foreach (var id in new List<int>(obstacleOutlines.Keys))
                    if (!keep.Contains(id))
                    {
                        if (obstacleOutlines[id])
                            Destroy(obstacleOutlines[id].gameObject);
                        obstacleOutlines.Remove(id);
                        if (obstacleProps.TryGetValue(id, out var prop) && prop)
                            Destroy(prop);
                        obstacleProps.Remove(id);
                    }
                for (int i = 0; i < ids.Count; i++)
                {
                    if (obstacleOutlines.ContainsKey(ids[i]))
                        continue;
                    var point = simulation.Navigation.Obstacles[i];
                    var accepted = Polygon(
                        "Accepted obstacle #" + ids[i],
                        Array.Empty<Vector2>(),
                        ObstacleLineMaterial,
                        obstacleRoot.transform
                    );
                    obstacleOutlines[ids[i]] = accepted.GetComponent<LineRenderer>();
                    if (!CameraBackground)
                    {
                        var prop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        prop.name = "Registered PC object #" + ids[i];
                        prop.transform.SetParent(obstacleRoot.transform, false);
                        prop.transform.localPosition = new Vector3(point.x, .1f, point.y);
                        prop.transform.localScale = new Vector3(obstacleRadius * 2, .1f, obstacleRadius * 2);
                        prop.GetComponent<Renderer>().sharedMaterial = requestMaterial;
                        Destroy(prop.GetComponent<Collider>());
                        obstacleProps[ids[i]] = prop;
                    }
                }
            }
            {
                var ids = simulation.Navigation.ObstacleIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    var point = simulation.Navigation.Obstacles[i];
                    if (obstacleOutlines.TryGetValue(ids[i], out var line) && line)
                        SetObjectOutline(line, point, ObstacleOutline?.Invoke(point));
                }
            }
        }

        /// <summary>Measured object footprint, or null to show only a small registration marker.</summary>
        public Func<Vector2, Vector2[]> ObstacleOutline;
        GameObject placementRing;
        Material placementMaterial,
            previewValidMaterial,
            previewInvalidMaterial,
            obstacleLineMaterial;
        readonly List<Material> lineMaterials = new List<Material>();
        Material PlacementMaterial
        {
            get
            {
                if (!placementMaterial)
                {
                    placementMaterial = new Material(signalMaterial);
                    placementMaterial.color = Color.white;
                }
                return placementMaterial;
            }
        }

        /// <summary>
        /// A line material in one colour. The signal shader (URP Unlit) ignores LineRenderer vertex colours, so every
        /// coloured outline (obstacle green, sensor blue, detection yellow, preview yellow/red) needs its own material.
        /// </summary>
        public Material LineMaterial(Color colour)
        {
            var material = new Material(signalMaterial) { color = colour };
            lineMaterials.Add(material);
            return material;
        }

        Material PreviewValidMaterial =>
            previewValidMaterial ? previewValidMaterial : previewValidMaterial = LineMaterial(new Color(1, .8f, .15f));
        Material PreviewInvalidMaterial =>
            previewInvalidMaterial
                ? previewInvalidMaterial
                : previewInvalidMaterial = LineMaterial(new Color(1, .2f, .15f));
        Material ObstacleLineMaterial =>
            obstacleLineMaterial ? obstacleLineMaterial : obstacleLineMaterial = LineMaterial(new Color(.35f, 1, .4f));

        public void ShowPlacementPreview(
            Vector2 point,
            float radius,
            bool visible,
            bool valid,
            Vector2[] outline = null
        )
        {
            if (!visible)
            {
                if (placementRing)
                    placementRing.SetActive(false);
                return;
            }
            if (!placementRing)
            {
                placementRing = Polygon(
                    "Object placement preview",
                    Array.Empty<Vector2>(),
                    PlacementMaterial,
                    transform
                );
            }
            placementRing.SetActive(true);
            var line = placementRing.GetComponent<LineRenderer>();
            SetObjectOutline(line, point, outline);
            line.sharedMaterial = valid ? PreviewValidMaterial : PreviewInvalidMaterial;
        }

        /// <summary>The measured footprint as a closed line, or a small cross at the point when there is no outline.</summary>
        public static void SetObjectOutline(LineRenderer line, Vector2 point, Vector2[] outline)
        {
            bool measured = outline != null && outline.Length >= 3;
            line.loop = measured;
            line.positionCount = measured ? outline.Length : 6;
            if (measured)
                for (int i = 0; i < outline.Length; i++)
                    line.SetPosition(i, new Vector3(outline[i].x, .035f, outline[i].y));
            else
            {
                var p = new Vector3(point.x, .035f, point.y);
                line.SetPosition(0, p + Vector3.left * .035f);
                line.SetPosition(1, p + Vector3.right * .035f);
                line.SetPosition(2, p);
                line.SetPosition(3, p + Vector3.back * .035f);
                line.SetPosition(4, p + Vector3.forward * .035f);
                line.SetPosition(5, p);
            }
        }

        public static GameObject Polygon(string name, Vector2[] points, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = points.Length;
            line.startWidth = line.endWidth = .006f;
            line.numCornerVertices = 3;
            for (int i = 0; i < points.Length; i++)
                line.SetPosition(i, new Vector3(points[i].x, .035f, points[i].y));
            return go;
        }

        public void Dispose()
        {
            Clear();
            if (placementRing)
                Destroy(placementRing);
            if (placementMaterial)
                Destroy(placementMaterial);
            foreach (var material in lineMaterials)
                if (material)
                    Destroy(material);
        }
    }
}
