using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyFoodAndReaction
{
    public static object Run()
    {
        int passed = 0;
        void Check(bool ok, string why)
        {
            if (!ok)
                throw new Exception(why);
            passed++;
        }
        var feedback = new ReactionFeedbackState();
        var log = new RoundEventLog("one");
        log.Record(1, RoundEventKind.LureIgnored, RoundEventSource.Object);
        feedback.Observe(log);
        Check(!feedback.Visible(1), "Rejected lure has no alert");
        log.Record(2, RoundEventKind.LureAccepted, RoundEventSource.Object);
        feedback.Observe(log);
        Check(feedback.Visible(2) && feedback.Kind == RoundEventKind.LureAccepted, "Accepted lure shows green kind");
        feedback.Observe(log);
        Check(feedback.At == 2 && !feedback.Visible(3.3f), "Repeated UI draws cannot restart expired alert");
        log.Record(4, RoundEventKind.ScareIgnored, RoundEventSource.Object);
        feedback.Observe(log);
        Check(!feedback.Visible(4), "Rejected scare has no alert");
        log.Record(5, RoundEventKind.ScareAccepted, RoundEventSource.Object);
        feedback.Observe(log);
        Check(feedback.Visible(5) && feedback.Kind == RoundEventKind.ScareAccepted, "Object scare shows red kind");
        log.Record(6, RoundEventKind.ScareAccepted, RoundEventSource.Voice);
        feedback.Observe(log);
        Check(feedback.At == 6 && feedback.Visible(6), "Voice keeps red feedback");
        feedback.Observe(new RoundEventLog("two"));
        Check(!feedback.Visible(0), "Restart clears alert");
        foreach (var id in new[] { "Basket", "Bait Bucket" })
        {
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(
                $"Assets/_Project/Games/MoleHunt/Settings/Objects/Object {id}.asset"
            );
            var owner = new GameObject("Food continuity check");
            try
            {
                var view = owner.AddComponent<InteractiveObjectView>();
                view.Initialize();
                view.Show(
                    new InteractiveObjectLayout(
                        new List<InteractiveObjectPlacement>
                        {
                            new InteractiveObjectPlacement(Vector2.zero, 0, "real:Wood", true),
                        },
                        new[] { d },
                        1,
                        ""
                    ),
                    0,
                    true
                );
                var root = owner.transform.GetChild(0);
                var model = root.GetChild(0);
                var food = root.GetChild(1);
                var stock = model
                    .GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name.StartsWith("Food in container "))
                    .OrderBy(t => t.name)
                    .ToArray();
                var state = new InteractiveObjectState(d);
                var states = new[] { state };
                view.Present(states, 0);
                Check(
                    stock.Length == d.usesPerRound && stock.All(t => t.gameObject.activeSelf),
                    id + ": container starts visibly stocked"
                );
                if (d.roundContainer)
                    passed += VerifyFishGeometry(root, stock);
                foreach (var piece in stock)
                {
                    var renderers = piece.GetComponentsInChildren<Renderer>();
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers)
                        bounds.Encapsulate(renderer.bounds);
                    float surface = root.position.y + d.containerFillHeight;
                    Check(
                        bounds.min.y < surface && bounds.max.y > surface,
                        id + ": food is partially occluded by lining, not floating above it"
                    );
                    Check(
                        bounds.max.y <= root.position.y + d.height + (d.roundContainer ? .015f : .08f),
                        id + ": food stays within intended filled/planted height"
                    );
                    if (!d.roundContainer)
                    {
                        Check(
                            Vector3.Dot(
                                root.InverseTransformDirection(piece.TransformDirection(Vector3.right)),
                                Vector3.down
                            ) > .9f,
                            "Carrot roots point into the soil"
                        );
                        foreach (var filter in piece.GetComponentsInChildren<MeshFilter>())
                        foreach (var v in filter.sharedMesh.vertices)
                        {
                            var point =
                                Quaternion.Euler(0, -d.containerYaw, 0)
                                * root.InverseTransformPoint(filter.transform.TransformPoint(v));
                            if (point.y >= d.containerFillHeight || point.y < .015f)
                                continue;
                            Check(
                                Mathf.Abs(point.x) < d.containerInteriorSize.x * .5f + .002f
                                    && Mathf.Abs(point.z) < d.containerInteriorSize.y * .5f + .002f,
                                "Buried carrot stays inside the soil volume"
                            );
                        }
                    }
                }
                for (int use = 0; use < d.usesPerRound; use++)
                {
                    var origin = root.InverseTransformPoint(stock[use].position);
                    var originalRotation = Quaternion.Inverse(root.rotation) * stock[use].rotation;
                    state.Touch(use * 20, 0);
                    view.Present(states, 0);
                    Check(
                        (food.localPosition - origin).sqrMagnitude < .000001f,
                        id + ": food starts exactly where the removed stock sat"
                    );
                    Check(
                        Quaternion.Angle(food.localRotation, originalRotation) < .01f,
                        id + ": launch keeps the stocked orientation"
                    );
                    Check(
                        stock.Count(t => t.gameObject.activeSelf) == state.UsesLeft,
                        id + ": one food removed per use"
                    );
                    var end = new Vector3(VisualFootprint.FoodLandingDistance(d), 0, 0);
                    var p0 = InteractiveObjectView.FoodArc(origin, end, 0, d.height, d.presentation);
                    var p1 = InteractiveObjectView.FoodArc(origin, end, .1f, d.height, d.presentation);
                    var p2 = InteractiveObjectView.FoodArc(origin, end, .2f, d.height, d.presentation);
                    var p3 = InteractiveObjectView.FoodArc(origin, end, .3f, d.height, d.presentation);
                    Check(p1.x > p0.x && p1.y > p0.y, id + ": forward motion and ascent happen together");
                    Check(Mathf.Abs((p2.x - p1.x) - (p1.x - p0.x)) < .00001f, id + ": horizontal speed is constant");
                    Check(
                        Mathf.Abs((p3.y - 2 * p2.y + p1.y) - (p2.y - 2 * p1.y + p0.y)) < .00001f,
                        id + ": vertical acceleration is constant"
                    );
                    view.Present(states, .65f);
                    Check((food.localPosition - end).sqrMagnitude < .000001f, id + ": lands on floor");
                    state.Tick(d.cooldownSeconds + 1);
                    view.Present(states, d.cooldownSeconds + 1);
                }
                Check(stock.All(t => !t.gameObject.activeSelf), id + ": depleted container empty");
                state.Reset();
                view.ResetClocks();
                view.Present(states, 0);
                Check(
                    stock.All(t => t.gameObject.activeSelf) && !food.gameObject.activeSelf,
                    id + ": new round restores stock"
                );
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }
        return new { passed };
    }

    static int VerifyFishGeometry(Transform root, Transform[] stock)
    {
        var colliders = new List<MeshCollider>();
        var meshes = new List<Mesh>();
        int checkedPoints = 0;
        try
        {
            foreach (var fish in stock)
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                foreach (var filter in fish.GetComponentsInChildren<MeshFilter>())
                {
                    int offset = vertices.Count;
                    foreach (var v in filter.sharedMesh.vertices)
                    {
                        var point = root.InverseTransformPoint(filter.transform.TransformPoint(v));
                        float radius = Mathf.Lerp(.041f, .0515f, Mathf.Clamp01((point.y - .015f) / .115f));
                        if (
                            point.y < .014f - .00001f
                            || point.y > .145f + .00001f
                            || new Vector2(point.x, point.z).magnitude > radius + .00001f
                        )
                            throw new Exception("Fish vertex protrudes through bucket wall or bottom");
                        vertices.Add(point);
                        checkedPoints++;
                    }
                    triangles.AddRange(filter.sharedMesh.triangles.Select(i => i + offset));
                }
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                meshes.Add(mesh);
                var proxy = new GameObject("Fish collision verification").AddComponent<MeshCollider>();
                proxy.sharedMesh = mesh;
                proxy.convex = true;
                proxy.contactOffset = .0001f;
                colliders.Add(proxy);
            }
            for (int i = 0; i < colliders.Count; i++)
            for (int j = 0; j < i; j++)
                if (
                    Physics.ComputePenetration(
                        colliders[i],
                        Vector3.zero,
                        Quaternion.identity,
                        colliders[j],
                        Vector3.zero,
                        Quaternion.identity,
                        out _,
                        out float depth
                    )
                    && depth > .0005f
                )
                    throw new Exception("Stocked fish intersect each other");
            return checkedPoints + 3;
        }
        finally
        {
            foreach (var c in colliders)
                Object.DestroyImmediate(c.gameObject);
            foreach (var m in meshes)
                Object.DestroyImmediate(m);
        }
    }
}
