using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyResultAndCombo
{
    // Inside VerificationScope: records are isolated and, in the Signal Hunter scene, progress writes are suppressed
    // (StartRound would otherwise spend AP and record codex entries in the real progress file).
    public static Task<object> Runtime() => ArHunt.Editor.VerificationScope.RunAsync(Body);

    static async Task<object> Body(ArHunt.Editor.VerificationScope scope)
    {
        var checks = new List<string>();
        void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception(text);
            checks.Add(text);
        }
        var app = scope.App;
        var database = ScriptableObject.CreateInstance<AttackSpellDatabase>();
        var spell = ScriptableObject.CreateInstance<AttackSpellDefinition>();
        var data = ScriptableObject.CreateInstance<QuestDefinition>();
        bool preview = app.hud.PhonePreview;
        var oldDatabase = app.settings.attackSpells;
        int oldLimit = app.settings.playerBattle.maximumCombo;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var hud = app.hud;
        var scroll = typeof(HuntHud).GetField("resultScroll", flags);
        try
        {
            spell.id = "six";
            spell.displayName = "6콤보 검증";
            spell.sequence = new[]
            {
                HandSign.Rock,
                HandSign.Paper,
                HandSign.Rock,
                HandSign.Paper,
                HandSign.Rock,
                HandSign.Paper,
            };
            database.spells = new[] { spell };
            Check(database.ValidationErrors().Count == 0, "Six signs form a valid independent spell asset");
            Check(
                database.ValidationErrors(5).Any(e => e.Contains("6콤보 검증") && e.Contains("5")),
                "Compatibility error identifies spell and input limit"
            );
            bool rejected = false;
            try
            {
                database.BuildCatalog(5);
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "Unreachable spell rejected at catalog construction");
            Check(database.ValidationErrors(0).Count > 0, "Nonpositive combo limit rejected");
            var catalog = database.BuildCatalog(6);
            var rules = app.settings.testBoss.BuildRules(app.settings.playerBattle);
            rules.maximumCombo = 6;
            var battle = new BossBattle(rules, 1, catalog);
            foreach (var sign in spell.sequence)
                Check(battle.Add(sign), "Expanded combo accepts sign " + battle.Combo.Count);
            Check(battle.CanAttack && battle.Spell.Id == "six", "Expanded limit allows exact six-sign spell");
            app.ReturnToOpening();
            app.settings.attackSpells = database;
            app.settings.playerBattle.maximumCombo = 5;
            rejected = false;
            try
            {
                app.Boss.Begin();
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(
                rejected && !app.Boss.Active && app.Opening && app.Boss.Encounter == null,
                "Invalid catalog leaves boss entry and environment unchanged"
            );
            app.settings.attackSpells = oldDatabase;
            app.settings.playerBattle.maximumCombo = oldLimit;
            foreach (float height in new[] { 1000f, 1500f, 2200f })
            {
                var layout = new ResultPanelLayout(650, height, 40, 50, 5000);
                Check(
                    layout.Card.yMin >= 40
                        && layout.Card.yMax <= height - 50
                        && layout.FooterY + CozyGui.Touch <= height - 50
                        && layout.List.yMax < layout.RetryY,
                    "Long results retain visible navigation at height " + height
                );
            }
            var shortLayout = new ResultPanelLayout(650, 1500, 40, 50, 80);
            Check(Mathf.Abs(shortLayout.List.height - 80) < .01f, "Short result list retains natural height");
            app.BeginScanning();
            app.Restart();
            app.StartRound();
            typeof(HuntRound).GetMethod("Finish", flags).Invoke(app.Round, new object[] { false });
            hud.PhonePreview = true;
            int frame = Time.frameCount;
            await Task.Delay(200);
            data.id = "long";
            data.displayName = string.Concat(Enumerable.Repeat("긴 퀘스트 이름 검증 ", 8));
            data.description = "검증";
            var quests = Enumerable
                .Range(0, 30)
                .Select(i => new QuestProgress
                {
                    Quest = new Quest(QuestKind.CleverHunter, data: data),
                    Achieved = true,
                })
                .ToArray();
            var settlement = typeof(HuntSession).GetField("settlement", flags).GetValue(app);
            typeof(RoundSettlement).GetProperty("LastScore").SetValue(settlement, new RoundScore(false, quests));
            typeof(HuntHud).GetField("resultShownAt", flags).SetValue(hud, Time.unscaledTime - 100);
            typeof(HuntHud).GetField("revealSkipped", flags).SetValue(hud, true);
            await Task.Delay(150);
            Check(
                Time.frameCount > frame && typeof(HuntHud).GetField("resultRound", flags).GetValue(hud) == app.Round,
                "Long result is rendered by live phone HUD"
            );
            var drag = typeof(HuntHud).GetMethod("HandleResultDrag", flags);
            var view = new Rect(20, 350, 500, 250);
            drag.Invoke(
                hud,
                new object[]
                {
                    new Event { type = EventType.MouseDown, mousePosition = new Vector2(50, 400) },
                    view,
                    5000f,
                }
            );
            drag.Invoke(
                hud,
                new object[]
                {
                    new Event { type = EventType.MouseDrag, delta = new Vector2(0, -180) },
                    view,
                    5000f,
                }
            );
            Check(((Vector2)scroll.GetValue(hud)).y == 180, "Finger drag scrolls result content");
            drag.Invoke(
                hud,
                new object[]
                {
                    new Event { type = EventType.MouseUp },
                    view,
                    5000f,
                }
            );
            drag.Invoke(
                hud,
                new object[]
                {
                    new Event { type = EventType.MouseDrag, delta = new Vector2(0, -180) },
                    view,
                    5000f,
                }
            );
            Check(((Vector2)scroll.GetValue(hud)).y == 180, "Released drag no longer changes scroll");
            EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
            await Task.Delay(300);
            System.IO.Directory.CreateDirectory("Temp/ResultCombo");
            ScreenCapture.CaptureScreenshot("Temp/ResultCombo/long-results.png");
            await Task.Delay(250);
            app.Restart();
            app.StartRound();
            typeof(HuntRound).GetMethod("Finish", flags).Invoke(app.Round, new object[] { false });
            await Task.Delay(150);
            Check(((Vector2)scroll.GetValue(hud)) == Vector2.zero, "New round clears old result scroll");
            return new { passed = checks.Count, checks };
        }
        finally
        {
            app.settings.attackSpells = oldDatabase;
            app.settings.playerBattle.maximumCombo = oldLimit;
            app.ReturnToOpening();
            hud.PhonePreview = preview;
            Object.DestroyImmediate(database);
            Object.DestroyImmediate(spell);
            Object.DestroyImmediate(data);
        }
    }
}
