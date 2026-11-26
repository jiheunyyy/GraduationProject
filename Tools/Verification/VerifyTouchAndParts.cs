using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyTouchAndParts
{
    public static object Core()
    {
        var checks = new List<string>();
        var owned = new List<Object>();
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks.Add(message);
        }
        T Own<T>(T value)
            where T : Object
        {
            owned.Add(value);
            return value;
        }
        try
        {
            var root = Own(new GameObject("Touch test root"));
            var model = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = new Vector3(2, .1f, .3f);
            model.transform.localPosition = new Vector3(.2f, .05f, 0);
            var data = Own(ScriptableObject.CreateInstance<InteractiveObjectDefinition>());
            data.touchPadding = .02f;
            var bounds = ObjectTouchBounds.Calculate(root.transform, model, data);
            Check(
                Vector3.Distance(bounds.size, new Vector3(2.04f, .14f, .34f)) < .001f,
                "Low wide model gets wide touch box without oversized height"
            );
            Check(
                Vector3.Distance(bounds.center, model.transform.localPosition) < .001f,
                "Offset model centre is preserved"
            );
            root.transform.SetPositionAndRotation(new Vector3(4, 0, 7), Quaternion.Euler(0, 43, 0));
            root.transform.localScale = Vector3.one * 1.7f;
            var rotated = ObjectTouchBounds.Calculate(root.transform, model, data);
            Check(
                Vector3.Distance(bounds.size, rotated.size) < .001f
                    && Vector3.Distance(bounds.center, rotated.center) < .001f,
                "Root rotation and scale do not inflate local touch bounds"
            );
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            var box = ObjectTouchBounds.Attach(root, model, data);
            Physics.SyncTransforms();
            Check(!model.GetComponent<Collider>().enabled, "Prefab collider cannot bypass configured touch region");
            Check(
                box.Raycast(new Ray(new Vector3(1.15f, 1, 0), Vector3.down), out _, 2),
                "Wide object's visible edge is touchable"
            );
            Check(
                !box.Raycast(new Ray(new Vector3(1.5f, 1, 0), Vector3.down), out _, 2),
                "Outside the touch box misses"
            );
            model.transform.localScale = new Vector3(.1f, 2, .1f);
            bounds = ObjectTouchBounds.Calculate(root.transform, model, data);
            Check(
                bounds.size.x < .15f && bounds.size.y > 2,
                "Tall model does not get a height-sized horizontal radius"
            );
            data.automaticTouchBounds = false;
            data.touchCenter = new Vector3(.3f, .2f, 0);
            data.touchSize = new Vector3(.4f, .5f, .6f);
            bounds = ObjectTouchBounds.Calculate(root.transform, model, data);
            Check(
                bounds.center == data.touchCenter && bounds.size == data.touchSize,
                "Authored centre and size override automatic bounds"
            );
            data.touchSize = Vector3.zero;
            bool rejected = false;
            try
            {
                ObjectTouchBounds.Calculate(root.transform, model, data);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            Check(rejected, "Invalid authored size is rejected");

            var profile = Own(ScriptableObject.CreateInstance<MonsterCombatProfile>());
            profile.prefab = model;
            profile.counterattacks = false;
            profile.parts = new[]
            {
                new MonsterPartRule { part = BossPart.Body, multiplier = 1 },
            };
            profile.surfaces = new[]
            {
                new MonsterSurface { rendererPath = "", part = BossPart.Body },
            };
            Check(
                !profile.ValidationErrors().Any(),
                "Body-only monster is valid without head, hand or foot placeholders"
            );
            var rules = profile.BuildRules(new PlayerBattleSettings());
            var spell = new AttackSpell("test", "test", 10, HandSign.Rock);
            var battle = new BossBattle(rules, 1, new AttackSpellCatalog(new[] { spell }));
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Body);
            Check(
                battle.LastDamage == 10 && battle.BossHealth == profile.health - 10,
                "Body-only monster receives damage through common combat"
            );
            profile.surfaces[0].splitHead = true;
            Check(profile.ValidationErrors().Any(), "Split-head surface requires head damage rule");
            profile.parts = new[]
            {
                new MonsterPartRule { part = BossPart.Body },
                new MonsterPartRule { part = BossPart.Head },
            };
            Check(!profile.ValidationErrors().Any(), "Head split works with only body and head rules");
            profile.surfaces[0].part = BossPart.Foot;
            Check(profile.ValidationErrors().Any(), "Referenced surface part must have a damage rule");
            profile.surfaces[0].part = BossPart.Body;
            profile.parts = new[]
            {
                new MonsterPartRule { part = BossPart.Body },
                new MonsterPartRule { part = BossPart.Body },
            };
            Check(profile.ValidationErrors().Any(), "Duplicate part rules are rejected");
            profile.surfaces[0].splitHead = false;
            profile.parts = new[] { new MonsterPartRule { part = (BossPart)999 } };
            Check(profile.ValidationErrors().Any(), "Unknown part identifiers are rejected");
            profile.parts = new[]
            {
                new MonsterPartRule { part = BossPart.Body, multiplier = float.NaN },
            };
            Check(profile.ValidationErrors().Any(), "Nonfinite part damage is rejected");
            profile.parts = new[] { new MonsterPartRule { part = BossPart.Body } };
            profile.surfaces = Array.Empty<MonsterSurface>();
            Check(profile.ValidationErrors().Any(), "Empty hit surface configuration is rejected");
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
            );
            Check(
                !settings.testBoss.combatProfile.ValidationErrors().Any()
                    && !settings.huntTarget.combatProfile.ValidationErrors().Any(),
                "Existing boss and captured profiles remain valid"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i])
                    Object.DestroyImmediate(owned[i]);
        }
    }
}
