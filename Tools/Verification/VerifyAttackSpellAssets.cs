using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyAttackSpellAssets
{
    public static object Run()
    {
        var checks = new List<string>();
        var temporary = new List<Object>();
        void Check(bool condition, string label)
        {
            if (!condition)
                throw new Exception(label);
            checks.Add(label);
        }
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);
        var source = settings.attackSpells;
        Check(source && source.ValidationErrors().Count == 0, "Settings reference a valid spell database");
        Check(
            source.spells.Length == 21 && source.spells.All(EditorUtility.IsPersistent),
            "All 21 spells are persistent independent assets"
        );
        var catalog = source.BuildCatalog();
        Check(
            catalog.All.Count(s => s.Sequence.Count == 1) == 3
                && catalog.All.Count(s => s.Sequence.Count == 2) == 6
                && catalog.All.Count(s => s.Sequence.Count == 3) == 12,
            "Migrated 1/2/3-pose spell distribution"
        );
        try
        {
            var definition = Object.Instantiate(source.spells.First(s => s.sequence.Length == 1));
            temporary.Add(definition);
            var database = ScriptableObject.CreateInstance<AttackSpellDatabase>();
            temporary.Add(database);
            database.spells = new[] { definition };
            var original = database.BuildCatalog();
            int oldDamage = definition.damage;
            string oldName = definition.displayName;
            definition.damage = 77;
            definition.displayName = "Edited asset";
            var edited = database.BuildCatalog();
            Check(
                original.All[0].Damage == oldDamage && original.All[0].Name == oldName,
                "In-progress snapshot stays unchanged by asset edits"
            );
            Check(
                edited.All[0].Damage == 77 && edited.All[0].Name == "Edited asset",
                "New battle reads edited name and damage"
            );
            var battle = new BossBattle(settings.testBoss.BuildRules(settings.playerBattle), 1, edited);
            battle.Add(definition.sequence[0]);
            battle.Attack(BossPart.Body);
            Check(
                battle.LastDamage == 77 && battle.LastSpell == "Edited asset",
                "Combat uses asset-authored damage and name"
            );
            definition.sequence[0] = HandSign.Paper;
            Check(
                original.All[0].Sequence[0] != HandSign.Paper,
                "Runtime sequence is copied, not shared with asset array"
            );

            var future = ScriptableObject.CreateInstance<AttackSpellDefinition>();
            temporary.Add(future);
            future.id = "test-four";
            future.displayName = "Test four";
            future.damage = 51;
            future.sequence = new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper, HandSign.Scissors };
            database.spells = source.spells.Concat(new[] { future }).ToArray();
            var extended = database.BuildCatalog();
            Check(
                extended.Find(future.sequence).Id == "test-four"
                    && extended.Find(future.sequence.Take(3).ToArray()).Id == "ATK-002",
                "New four-pose asset is independent from its three-pose prefix"
            );
            battle = new BossBattle(settings.testBoss.BuildRules(settings.playerBattle), 1, extended);
            foreach (var sign in future.sequence)
                battle.Add(sign);
            battle.Attack(BossPart.Body);
            Check(
                battle.LastDamage == 51 && battle.LastSpell == "Test four",
                "New length needs no changes to combat logic"
            );
            future.id = source.spells[0].id;
            Check(database.ValidationErrors().Any(e => e.Contains("중복 기술 ID")), "Duplicate IDs rejected");
            future.id = "test-four";
            future.sequence = (HandSign[])source.spells[0].sequence.Clone();
            Check(database.ValidationErrors().Any(e => e.Contains("중복 입력 조합")), "Duplicate sequences rejected");
            future.sequence = new[] { HandSign.Rock, HandSign.Rock };
            Check(future.ValidationErrors().Count > 0, "Repeated adjacent pose rejected");
            future.sequence = new[] { HandSign.None };
            Check(future.ValidationErrors().Count > 0, "None pose rejected");
            future.sequence = new HandSign[0];
            Check(future.ValidationErrors().Count > 0, "Empty sequence rejected");
            future.sequence = new[] { HandSign.Rock };
            future.damage = 0;
            Check(future.ValidationErrors().Count > 0, "Nonpositive damage rejected");
            database.spells = new AttackSpellDefinition[] { null };
            Check(database.ValidationErrors().Count > 0, "Missing asset rejected");
            bool blocked = false;
            try
            {
                database.BuildCatalog();
            }
            catch (InvalidOperationException)
            {
                blocked = true;
            }
            Check(blocked, "Invalid database cannot silently start combat");
            Check(
                source.ValidationErrors().Count == 0 && source.BuildCatalog().All.Count == 21,
                "Tests leave real assets unchanged"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            foreach (var value in temporary)
                Object.DestroyImmediate(value);
        }
    }
}
