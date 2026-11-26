using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyObjectPresentationData
{
    public static async Task<object> Run()
    {
        var checks = new List<string>();
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            checks.Add(label);
        }
        var biome = ScriptableObject.CreateInstance<BiomeDefinition>();
        var a = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
        var b = ScriptableObject.CreateInstance<InteractiveObjectDefinition>();
        var owner = new GameObject("Object data verification");
        try
        {
            int frame = Time.frameCount;
            await Task.Delay(100);
            Check(Time.frameCount > frame, "Play frames advance");
            biome.id = "new-test-region";
            biome.displayName = "새 지역";
            var definitions = new[] { biome };
            var set = QuestSet.Select(
                new QuestCapabilities { BiomeIds = new[] { biome.Id }, BiomeDefinitions = definitions },
                1,
                10,
                AssetDatabase
                    .LoadAssetAtPath<GameSettings>("Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset")
                    .questDatabase
            );
            var quest = set.Quests.First(q => q.Kind == QuestKind.AllAsPlanned);
            Check(
                quest.BiomeNames == "새 지역" && quest.ToString().Contains("새 지역"),
                "New biome name flows through selected quest"
            );
            biome.displayName = "바뀐 지역";
            var log = new RoundEventLog("name-test");
            Check(
                QuestJudge.Evaluate(quest, log, false).Detail.Contains("바뀐 지역"),
                "Quest progress follows renamed asset"
            );
            log.Record(1, RoundEventKind.BiomeEntered, RoundEventSource.System, -1, Vector2.zero, biome.Id);
            Check(QuestJudge.Evaluate(quest, log, false).Achieved, "Rename preserves ID-based visit judgement");
            Check(
                QuestCatalog.BiomeNames(new[] { biome.Id }, definitions) == "바뀐 지역",
                "Saved record IDs resolve current asset name"
            );
            Check(
                QuestCatalog.BiomeName("removed", definitions) == "알 수 없는 지역",
                "Missing biome has safe fallback"
            );
            biome.displayName = "";
            Check(QuestCatalog.BiomeName(biome.Id, definitions) == biome.Id, "Blank display name falls back to ID");
            var view = owner.AddComponent<InteractiveObjectView>();
            view.Initialize();
            a.id = "a";
            b.id = "b";
            a.height = b.height = 1;
            var placements = new List<InteractiveObjectPlacement>
            {
                new InteractiveObjectPlacement(Vector2.zero, 0, "real:Wood", true),
                new InteractiveObjectPlacement(Vector2.right * 2, 1, "real:Wood", true),
            };
            var layout = new InteractiveObjectLayout(placements, new[] { a, b }, 1, "");
            foreach (
                var kind in new[]
                {
                    InteractiveAnimation.Ring,
                    InteractiveAnimation.Wobble,
                    InteractiveAnimation.Topple,
                    InteractiveAnimation.Jump,
                    InteractiveAnimation.DropFruit,
                    InteractiveAnimation.SpillFood,
                }
            )
            {
                a.animation = b.animation = kind;
                a.presentation = new ObjectPresentationSettings();
                b.presentation = new ObjectPresentationSettings();
                b.presentation.ringAngle = 0;
                b.presentation.wobbleAngle = 0;
                b.presentation.toppleAngle = 0;
                b.presentation.jumpHeightRatio = 0;
                b.presentation.crouchScale = Vector3.zero;
                b.presentation.shakeAngle = 0;
                b.presentation.foodVisibleSeconds = .05f;
                view.Show(layout, 0, true);
                // Clear() defers Destroy; locate the two current roots by their live handles at the end.
                var first = owner
                    .GetComponentsInChildren<InteractiveObjectHandle>(true)
                    .Last(h => h.Index == 0)
                    .transform;
                var second = owner
                    .GetComponentsInChildren<InteractiveObjectHandle>(true)
                    .Last(h => h.Index == 1)
                    .transform;
                var states = new[] { new InteractiveObjectState(a), new InteractiveObjectState(b) };
                view.Present(states, 0);
                var rest = second.GetChild(0).localRotation;
                states[0].Touch(1, 0);
                states[1].Touch(1, 0);
                view.Present(states, 0);
                view.Present(states, .2f);
                if (kind == InteractiveAnimation.Jump)
                    Check(
                        first.GetChild(0).localPosition.y > second.GetChild(0).localPosition.y + .1f,
                        "Per-object jump height drives actual transform"
                    );
                else if (kind == InteractiveAnimation.DropFruit || kind == InteractiveAnimation.SpillFood)
                    Check(
                        first.GetChild(1).gameObject.activeSelf && !second.GetChild(1).gameObject.activeSelf,
                        "Per-object food lifetime drives visibility: " + kind
                    );
                else
                    Check(
                        Quaternion.Angle(first.GetChild(0).localRotation, rest) > .1f
                            && Quaternion.Angle(second.GetChild(0).localRotation, rest) < .01f,
                        "Per-object angle drives actual rotation: " + kind
                    );
            }
            var p = new ObjectPresentationSettings
            {
                spillSeconds = 2,
                spillArcMinimumHeight = 0,
                spillArcHeightRatio = 2,
            };
            Check(
                InteractiveObjectView.FoodArc(Vector3.zero, Vector3.right, 1, 1, p) == new Vector3(.5f, 2, 0),
                "Spill time and arc height are data-driven"
            );
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
            );
            Check(
                settings.objectDefinitions.All(d =>
                    d.presentation != null
                    && d.presentation.foodVisibleSeconds == 3
                    && d.presentation.ringSeconds == 1.2f
                ),
                "Existing object assets retain original presentation values"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            Object.Destroy(owner);
            Object.Destroy(a);
            Object.Destroy(b);
            Object.Destroy(biome);
        }
    }

    public static object Motions()
    {
        if (!Application.isPlaying)
            throw new Exception("Play mode required");
        int checks = 0,
            count = 0;
        void Check(bool valid, string message)
        {
            if (!valid)
                throw new Exception(message);
            checks++;
        }
        foreach (
            var guid in AssetDatabase.FindAssets(
                "t:InteractiveObjectDefinition",
                new[] { "Assets/_Project/Games/MoleHunt/Settings/Objects" }
            )
        )
        {
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var owner = new GameObject("Motion verification");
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
                root.localRotation = Quaternion.identity;
                var model = root.GetChild(0);
                var food = root.GetChild(1);
                var position = model.localPosition;
                var rotation = model.localRotation;
                var scale = model.localScale;
                var state = new InteractiveObjectState(d);
                var states = new[] { state };
                view.Present(states, 0);
                Check(!food.gameObject.activeSelf, d.Id + ": unused food hidden");
                Transform target = model
                    .GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == d.motionTarget);
                Quaternion targetRotation = target ? target.localRotation : Quaternion.identity;
                for (int use = 0; use < d.usesPerRound; use++)
                {
                    Check(state.Touch(use * 20, 0), d.Id + ": repeat use accepted");
                    view.Present(states, 0);
                    view.Present(states, .12f);
                    if (d.animation == InteractiveAnimation.Ring)
                    {
                        Check(
                            target && Quaternion.Angle(target.localRotation, targetRotation) > 1,
                            "Bell hanging part moves"
                        );
                        Check(
                            model.localPosition == position && Quaternion.Angle(model.localRotation, rotation) < .001f,
                            "Bell frame stays fixed"
                        );
                    }
                    if (d.animation == InteractiveAnimation.Wobble)
                        Check(
                            model.localPosition == position && Quaternion.Angle(model.localRotation, rotation) < 8,
                            d.Id + ": grounded gentle wobble"
                        );
                    var pausedPosition = model.localPosition;
                    var pausedRotation = model.localRotation;
                    view.Present(states, 0);
                    Check(
                        model.localPosition == pausedPosition
                            && Quaternion.Angle(model.localRotation, pausedRotation) < .001f,
                        d.Id + ": pause holds pose"
                    );
                    view.Present(
                        states,
                        1.2f,
                        null,
                        d.effect == InteractiveEffect.Lure ? Vector2.zero : (Vector2?)null
                    );
                    Check(
                        model.localPosition == position
                            && Quaternion.Angle(model.localRotation, rotation) < .001f
                            && model.localScale == scale,
                        d.Id + ": settles upright at original size"
                    );
                    if (d.effect == InteractiveEffect.Lure)
                    {
                        var b = Bounds(food.gameObject);
                        Check(food.gameObject.activeSelf && b.min.y >= -.002f, d.Id + ": food rests above floor");
                        Check(
                            food.localPosition.x
                                >= VisualFootprint.PrefabRadius(d.prefab) + VisualFootprint.FoodRadius(d),
                            d.Id + ": food clears object"
                        );
                        Check(
                            VisualFootprint.ObjectRadius(d) + .00001f
                                >= food.localPosition.x + VisualFootprint.FoodRadius(d),
                            d.Id + ": placement reserves food space"
                        );
                        view.Present(states, 0);
                        Check(!food.gameObject.activeSelf, d.Id + ": lure cancellation hides food");
                    }
                    state.Tick(d.cooldownSeconds + 1);
                    view.Present(states, d.cooldownSeconds + 1);
                }
                Check(state.Status == InteractiveObjectStatus.Depleted, d.Id + ": final use depleted");
                state.Reset();
                view.ResetClocks();
                view.Present(states, 0);
                Check(
                    state.Uses == 0
                        && model.localPosition == position
                        && Quaternion.Angle(model.localRotation, rotation) < .001f
                        && !food.gameObject.activeSelf,
                    d.Id + ": restart clears pose and food"
                );
                if (target)
                    Check(Quaternion.Angle(target.localRotation, targetRotation) < .001f, "Bell bone resets");
                state.Block();
                view.Present(states, 0);
                Check(!root.gameObject.activeSelf, d.Id + ": blocked object hidden");
                state.Unblock();
                view.Present(states, 0);
                Check(root.gameObject.activeSelf, d.Id + ": unblocked object restored");
                count++;
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }
        return new { objects = count, passed = checks };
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
