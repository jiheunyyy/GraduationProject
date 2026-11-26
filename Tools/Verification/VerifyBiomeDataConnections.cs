using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyBiomeDataConnections
{
    public static object Run()
    {
        var checks = new List<string>();
        void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception(text);
            checks.Add(text);
        }
        var root = new GameObject("Biome data verification");
        var view = root.AddComponent<BiomeView>();
        view.Initialize();
        var prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        prefab.transform.localScale = Vector3.one * .02f;
        var definition = ScriptableObject.CreateInstance<BiomeDefinition>();
        definition.decorations = new[] { prefab };
        definition.decorationSpacing = 1;
        try
        {
            var builder = new FloorGridBuilder(.1f);
            for (int x = 0; x < 20; x++)
            for (int z = 0; z < 20; z++)
                builder.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var grid = builder.Freeze(0, 0);
            var layout = BiomeLayout.Manual(grid, Enumerable.Range(0, grid.Count), 0, new[] { definition });
            var rules = new BiomeDecorationSettings
            {
                maximumTotal = 100,
                minimumSpacing = 0,
                footprintGap = 0,
            };
            int Show()
            {
                view.Show(grid, layout, 0, true, .02f, null, rules);
                return view.DecorationCount;
            }
            Check(Show() == 12, "Default per-biome cap remains twelve");
            definition.maximumDecorations = 3;
            Check(Show() == 3, "Per-biome cap controls spawned count");
            definition.maximumDecorations = 100;
            definition.decorationsPerSquareMetre = .5f;
            Check(
                Show() == Mathf.CeilToInt(grid.Count * grid.CellSize * grid.CellSize * .5f),
                "Area density controls spawned count"
            );
            definition.decorationsPerSquareMetre = 100;
            rules.maximumTotal = 2;
            Check(Show() == 2, "Global cap controls spawned count");
            rules.maximumTotal = 0;
            Check(Show() == 0, "Zero global cap disables decorations");
            rules.maximumTotal = 100;
            definition.decorationsPerSquareMetre = 0;
            Check(Show() == 0, "Zero density disables decorations");
            definition.decorationsPerSquareMetre = 100;
            int baseline = Show();
            rules.minimumSpacing = 1;
            int sparse = Show();
            Check(sparse < baseline && sparse > 0, "Authored minimum spacing reduces decoration density");
            rules.minimumSpacing = 0;
            rules.footprintGap = 1;
            Check(Show() < baseline, "Authored footprint gap affects placement");
            view.Show(grid, layout, 0, true, .01f, null, rules);
            var tile = root.GetComponentsInChildren<MeshRenderer>()
                .Last(r => r.sharedMaterial && r.sharedMaterial.name.StartsWith("Biome tile"));
            Check(
                Mathf.Abs(tile.sharedMaterial.GetFloat("_Feather") - .1f) < .001f,
                "Feather width reaches shader in cell units"
            );
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
            );
            Check(
                Mathf.Abs(settings.biomeFeatherWidth - .02f) < .001f,
                "Renamed feather setting preserves serialized value"
            );
            Check(
                settings.SearchSettings(6, 4).SampleAttempts == settings.holeSampleAttempts,
                "Runtime layout uses the remaining sample-attempt setting"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(definition);
        }
    }

    public static object Regression() =>
        new
        {
            foundation = ArHunt.Editor.FoundationVerification.Rules(),
            spacing = ArHunt.Editor.VisualSpacingVerification.Run(),
        };
}
