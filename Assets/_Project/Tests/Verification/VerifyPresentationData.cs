using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyPresentationData
{
    public static object Core()
    {
        var checks = new List<string>();
        var root = new GameObject("Presentation verification");
        var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
        model.transform.SetParent(root.transform, false);
        var profile = ScriptableObject.CreateInstance<MonsterCombatProfile>();
        void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            checks.Add(name);
        }
        try
        {
            var p = new ObjectPresentationSettings();
            model.transform.localScale = new Vector3(2, .1f, .3f);
            model.transform.localPosition = new Vector3(.4f, .05f, .2f);
            var b = ContactShadow.ModelFootprint(root, model, p);
            Check(
                Vector3.Distance(b.size, new Vector3(2, 0, .3f)) < .001f,
                "Wide low model uses horizontal dimensions"
            );
            Check(Vector3.Distance(b.center, new Vector3(.4f, 0, .2f)) < .001f, "Model offset is retained");
            root.transform.rotation = Quaternion.Euler(0, 40, 0);
            root.transform.localScale = Vector3.one * 2;
            Check(
                Vector3.Distance(ContactShadow.ModelFootprint(root, model, p).size, b.size) < .001f,
                "Root transform does not inflate local footprint"
            );
            model.transform.localScale = new Vector3(.1f, 2, .1f);
            Check(
                ContactShadow.ModelFootprint(root, model, p).size.x < .11f,
                "Tall narrow model does not use height for shadow width"
            );
            p.automaticShadowBounds = false;
            p.shadowSize = new Vector2(.6f, .2f);
            p.shadowCenter = new Vector2(.1f, .3f);
            p.shadowScale = 2;
            b = ContactShadow.ModelFootprint(root, model, p);
            Check(
                b.size == new Vector3(1.2f, 0, .4f) && b.center == new Vector3(.1f, 0, .3f),
                "Manual size centre and scale applied"
            );
            p.shadowSize = Vector2.zero;
            bool rejected = false;
            try
            {
                ContactShadow.ModelFootprint(root, model, p);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            Check(rejected, "Invalid manual shadow rejected");
            profile.prefab = model;
            profile.parts = new[] { new MonsterPartRule { part = BossPart.Body } };
            profile.surfaces = new[]
            {
                new MonsterSurface { rendererPath = "", part = BossPart.Body },
            };
            var attack = new MonsterAttackRule { tellSeconds = .1f, resultSeconds = .05f };
            profile.attacks = new[] { attack };
            profile.interruptedSeconds = .05f;
            var player = new PlayerBattleSettings { attackSeconds = .05f };
            Check(!profile.ValidationErrors().Any(), "Exact timing minima accepted");
            var battle = new BossBattle(
                profile.BuildRules(player),
                1,
                new AttackSpellCatalog(new[] { new AttackSpell("t", "t", 1, HandSign.Rock) })
            );
            battle.Add(HandSign.Rock);
            battle.Attack(BossPart.Body);
            Check(battle.Remaining == .05f, "Player attack duration matches data");
            battle.Tick(.05f, DodgeDirection.Centre);
            Check(battle.Phase == BattlePhase.BossTell && battle.Remaining == .1f, "Tell duration matches data");
            battle.Tick(.1f, DodgeDirection.Centre);
            Check(battle.Phase == BattlePhase.BossResult && battle.Remaining == .05f, "Result duration matches data");
            foreach (float bad in new[] { .01f, float.NaN, float.PositiveInfinity })
            {
                attack.tellSeconds = bad;
                Check(profile.ValidationErrors().Any(), "Invalid tell rejected: " + bad);
                attack.tellSeconds = .1f;
                attack.resultSeconds = bad;
                Check(profile.ValidationErrors().Any(), "Invalid result rejected: " + bad);
                attack.resultSeconds = .05f;
                profile.interruptedSeconds = bad;
                Check(profile.ValidationErrors().Any(), "Invalid interruption rejected: " + bad);
                profile.interruptedSeconds = .05f;
                player.attackSeconds = bad;
                rejected = false;
                try
                {
                    profile.BuildRules(player);
                }
                catch (ArgumentException)
                {
                    rejected = true;
                }
                Check(rejected, "Invalid player duration rejected: " + bad);
                player.attackSeconds = .05f;
            }
            var paths = AssetDatabase
                .FindAssets("t:InteractiveObjectDefinition")
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToArray();
            foreach (var path in paths)
            {
                var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(path);
                Check(
                    d.presentation.touchVolume == .6f
                        && d.presentation.effectVolume == .6f
                        && d.presentation.unavailableVolume == .25f,
                    "Existing volume defaults: " + d.name
                );
            }
            return new { passed = checks.Count, checks };
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(profile);
        }
    }
}
