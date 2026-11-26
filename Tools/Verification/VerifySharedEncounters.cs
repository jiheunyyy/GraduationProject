using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySharedEncounters
{
    public static object Core()
    {
        var s = AssetDatabase.LoadAssetAtPath<GameSettings>(
            "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
        );
        var checks = new List<string>();
        void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception(text);
            checks.Add(text);
        }
        var catalog = s.attackSpells.BuildCatalog();
        var normal = s.huntTarget.BuildRules(s.playerBattle, true);
        var boss = s.testBoss.BuildRules(s.playerBattle);
        Check(s.huntTarget.huntProfile && !s.testBoss.huntProfile, "Only huntable species has a hunt profile");
        Check(
            s.huntTarget.prefab != s.testBoss.prefab && s.huntTarget.combatProfile != s.testBoss.combatProfile,
            "Independent normal and boss models and combat profiles"
        );
        Check(
            !normal.counterattacks && normal.attacks.Length == 0 && boss.counterattacks && boss.attacks.Length > 0,
            "Normal profiles do not require attack patterns"
        );
        var battle = new BossBattle(normal, 1, catalog);
        int hp = battle.PlayerHealth;
        foreach (var part in new[] { BossPart.Miss, BossPart.Hand, BossPart.Foot, BossPart.Body })
        {
            battle.Add(HandSign.Rock);
            battle.Attack(part);
            battle.Tick(10, DodgeDirection.Centre);
            Check(
                battle.Phase == BattlePhase.PlayerTurn && battle.PlayerHealth == hp && !battle.Interrupted,
                "Captured target never counters: " + part
            );
        }
        var accidental = s.testBoss.BuildRules(s.playerBattle, true);
        battle = new BossBattle(accidental, 1, catalog);
        battle.Add(HandSign.Rock);
        battle.Attack(BossPart.Body);
        battle.Tick(10, DodgeDirection.Centre);
        Check(battle.Phase == BattlePhase.PlayerTurn, "Captured encounter suppresses even a configured boss pattern");
        battle = new BossBattle(boss, 1, catalog);
        battle.Add(HandSign.Rock);
        battle.Attack(BossPart.Miss);
        battle.Tick(10, DodgeDirection.Centre);
        Check(battle.Phase == BattlePhase.BossTell, "Boss still counterattacks after player miss");
        var second = new BossBattle(normal, 1, catalog);
        second.Add(HandSign.Scissors);
        second.Add(HandSign.Rock);
        second.Add(HandSign.Paper);
        battle = new BossBattle(boss, 1, catalog);
        battle.Add(HandSign.Scissors);
        battle.Add(HandSign.Rock);
        battle.Add(HandSign.Paper);
        Check(
            second.Spell.Id == battle.Spell.Id && second.PreviewDamage == battle.PreviewDamage,
            "Normal and boss share exact combo catalog and spell damage"
        );
        var encounter = new MonsterEncounter(s.huntTarget, EncounterMode.Captured, "source-round");
        try
        {
            Check(
                encounter.Monster != s.huntTarget
                    && encounter.Monster.combatProfile != s.huntTarget.combatProfile
                    && encounter.SourceRoundId == "source-round",
                "Encounter keeps independent species and source-round snapshot"
            );
            Check(
                encounter.Complete(EncounterOutcome.Won) && !encounter.Complete(EncounterOutcome.Abandoned),
                "Encounter completion is one-shot"
            );
        }
        finally
        {
            Object.DestroyImmediate(encounter.Monster.huntProfile);
            Object.DestroyImmediate(encounter.Monster.combatProfile);
            Object.DestroyImmediate(encounter.Monster);
        }
        return new { passed = checks.Count, checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = Object.FindAnyObjectByType<HuntSession>();
            var checks = new List<string>();
            void Check(bool ok, string text)
            {
                if (!ok)
                    throw new Exception(text);
                checks.Add(text);
            }
            bool phonePreview = app.hud.PhonePreview;
            var originalStore = app.Records;
            var target = app.settings.huntTarget;
            var alternative = target.CreateRuntimeCopy();
            alternative.id = "other-species";
            var records = typeof(HuntSession).GetProperty("Records");
            int completions = 0;
            void Completed(BattleCompletion value)
            {
                completions++;
            }
            app.Boss.Completed += Completed;
            try
            {
                records.SetValue(
                    app,
                    new RecordStore(
                        System.IO.Path.GetFullPath("Temp/SharedEncounterRecords/" + Guid.NewGuid().ToString("N"))
                    )
                );
                app.ReturnToOpening();
                app.hud.PhonePreview = true;
                app.BeginScanning();
                app.Restart();
                Check(app.StartRound(), "Normal hunt starts");
                string source = app.Round.RoundId;
                string species = app.ActiveHuntMonster.id;
                Check(
                    !app.Boss.BeginCaptured(app.ActiveHuntMonster, source),
                    "Cannot enter captured combat before capture"
                );
                // Simulate the existing capture system's completion; its navigation/thresholds have separate tests.
                typeof(HuntRound)
                    .GetMethod("Finish", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(app.Round, new object[] { true });
                // Selection changes after capture cannot replace the individual being fought.
                app.settings.huntTarget = alternative;
                await Task.Delay(150);
                app.Boss.SendMessage("OnApplicationFocus", true);
                Check(app.Boss.Active && app.Boss.Captured, "Capture automatically transitions into combat");
                Check(
                    app.Boss.Encounter.SourceRoundId == source && app.Boss.Encounter.Monster.id == species,
                    "Captured individual survives selection change"
                );
                app.settings.huntTarget = target;
                Check(
                    !app.hud.enabled
                        && !app.boardRoot.gameObject.activeSelf
                        && !app.Depth.enabled
                        && !app.FloorScanner.enabled,
                    "Hunt input and rendering are isolated during combat"
                );
                var view = Object.FindAnyObjectByType<BossModelView>();
                var position = view.transform.position;
                await Task.Delay(150);
                Check(view.transform.position == position, "Captured target stays restrained");
                var c = app.Boss;
                var camera = c.Camera;
                camera.transform.LookAt(view.Bounds.center);
                c.Recognize(HandSign.Rock);
                Check(
                    c.Attack() && c.Battle.LastDamage > 0,
                    "Captured target accepts shared gesture and aimed spell attack"
                );
                int playerHP = c.Battle.PlayerHealth;
                c.Battle.Tick(10, DodgeDirection.Centre);
                Check(
                    c.Battle.Phase == BattlePhase.PlayerTurn && c.Battle.PlayerHealth == playerHP,
                    "Captured combat returns to input without a counterattack"
                );
                c.SendMessage("OnApplicationPause", true);
                c.Recognize(HandSign.Paper);
                Check(!c.Attack() && c.Battle.Combo.Count == 0, "Pause blocks captured battle input");
                c.SendMessage("OnApplicationPause", false);
                System.IO.Directory.CreateDirectory("Temp/SharedEncounters");
                UnityEditor
                    .EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"))
                    .Focus();
                ScreenCapture.CaptureScreenshot("Temp/SharedEncounters/captured.png");
                await Task.Delay(150);
                c.SendMessage("OnApplicationFocus", true);
                for (int i = 0; i < 30 && !c.Battle.Finished; i++)
                {
                    c.Recognize(HandSign.Rock);
                    c.Attack();
                    c.Battle.Tick(10, DodgeDirection.Centre);
                }
                await Task.Delay(100);
                Check(
                    c.Battle.Phase == BattlePhase.Won && completions == 1 && c.LastResult.sourceRoundId == source,
                    "Normal victory resolves exactly once with source identity"
                );
                c.Exit(false);
                await Task.Delay(100);
                Check(
                    !app.BossActive && !app.Opening && app.Round.Phase == RoundPhase.Won && app.hud.enabled,
                    "Return to hunt result after combat"
                );
                Check(
                    !app.TryBeginCapturedBattle()
                        && !c.BeginCaptured(app.ActiveHuntMonster, source)
                        && completions == 1,
                    "Result screen cannot reopen or repay same captured encounter"
                );
                app.ReturnToOpening();
                app.BeginScanning();
                app.Restart();
                app.StartRound();
                typeof(HuntRound)
                    .GetMethod("Finish", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(app.Round, new object[] { false });
                await Task.Delay(100);
                Check(!app.BossActive, "Failed hunt does not start combat");
                app.ReturnToOpening();
                c.SendMessage("OnApplicationFocus", true);
                c.Begin();
                await Task.Delay(100);
                Check(
                    !c.Captured && c.Encounter.Monster.id == app.settings.testBoss.id && c.Battle.Counterattacks,
                    "Boss button starts independent boss encounter"
                );
                return new { passed = checks.Count, checks };
            }
            finally
            {
                app.settings.huntTarget = target;
                app.Boss.Completed -= Completed;
                app.hud.PhonePreview = phonePreview;
                if (app.BossActive)
                    app.Boss.Exit();
                app.ReturnToOpening();
                records.SetValue(app, originalStore);
                alternative.ReleaseRuntimeCopy();
            }
        });
}
