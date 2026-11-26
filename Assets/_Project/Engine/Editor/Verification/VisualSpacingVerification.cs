using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class VisualSpacingVerification
    {
        public static object Run()
        {
            int checks = 0,
                placed = 0;
            void Check(bool ok, string why)
            {
                if (!ok)
                    throw new Exception(why);
                checks++;
            }
            var root = new GameObject("Offset wide model");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform, false);
            cube.transform.localScale = new Vector3(1.2f, .25f, .8f);
            cube.transform.localPosition = new Vector3(.35f, .125f, 0);
            var definition = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
            definition.prefab = root;
            definition.height = .25f;
            definition.animation = InteractiveAnimation.Jump;
            definition.radius = 2;
            try
            {
                float radius = VisualFootprint.PrefabRadius(root);
                Check(radius > 1, "Offset wide mesh must exceed its small height/touch radius");
                root.transform.rotation = Quaternion.Euler(0, 123, 0);
                Check(
                    Mathf.Abs(radius - VisualFootprint.PrefabRadius(root)) < .0001f,
                    "Root yaw must not shrink the reserved circle"
                );
                root.transform.localScale = Vector3.one * 2;
                Check(
                    Mathf.Abs(radius * 2 - VisualFootprint.PrefabRadius(root)) < .0001f,
                    "Prefab root scale must be included"
                );
                root.transform.localScale = Vector3.one;
                cube.transform.localScale = new Vector3(.1f, 1.5f, .1f);
                cube.transform.localPosition = new Vector3(0, .75f, 0);
                definition.animation = InteractiveAnimation.Topple;
                Check(VisualFootprint.ObjectRadius(definition) >= 1.5f, "Falling model reserves its full swept reach");
                cube.transform.localScale = new Vector3(1.2f, .25f, .8f);
                cube.transform.localPosition = new Vector3(.35f, .125f, 0);
                definition.animation = InteractiveAnimation.Jump;
                var builder = new FloorGridBuilder(.1f);
                for (int x = -30; x < 30; x++)
                for (int z = -30; z < 30; z++)
                for (int f = 0; f < 3; f++)
                    builder.Observe(
                        new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f),
                        Color.gray,
                        1,
                        1,
                        FloorMaterial.Stone,
                        1
                    );
                var grid = builder.Freeze(0, 0);
                var nav = new HuntNavigation(
                    grid,
                    new[] { new Vector2(-2, -2), new Vector2(2, -2), new Vector2(0, 2) },
                    .4f,
                    .55f,
                    new[] { Vector2.zero }
                );
                var settings = InteractiveObjectSettings.Default;
                settings.Spacing = .1f;
                settings.Maximum = 12;
                for (int seed = 0; seed < 20; seed++)
                {
                    var layout = InteractiveObjectSpawner.Create(grid, nav, null, new[] { definition }, settings, seed);
                    var again = InteractiveObjectSpawner.Create(grid, nav, null, new[] { definition }, settings, seed);
                    Check(
                        layout.Objects.Count > 0 && layout.Objects.Count == again.Objects.Count,
                        "Crowded floor still produces deterministic placements"
                    );
                    placed += layout.Objects.Count;
                    for (int i = 0; i < layout.Objects.Count; i++)
                    {
                        var p = layout.Objects[i].Position;
                        Check(p == again.Objects[i].Position, "Repeated seed keeps positions");
                        foreach (var h in nav.Holes)
                            Check(
                                !VisualFootprint.Overlaps(p, radius, h, settings.HoleVisualRadius, .079f),
                                "Wide model overlaps hole"
                            );
                        foreach (var o in nav.Obstacles)
                            Check(
                                !VisualFootprint.Overlaps(p, radius, o, nav.ObstacleRadius, .079f),
                                "Wide model overlaps obstacle"
                            );
                        for (int j = 0; j < i; j++)
                            Check(
                                !VisualFootprint.Overlaps(p, radius, layout.Objects[j].Position, radius, .079f),
                                "Wide models overlap despite small centre-spacing setting"
                            );
                    }
                }
                return new
                {
                    passed = checks,
                    seeds = 20,
                    objects = placed,
                };
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }
    }
}
