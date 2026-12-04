using System;
using System.Collections.Generic;
using System.Linq;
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
        var originalQuests = app.settings.questDatabase;
        bool questsEnabled = app.settings.questsEnabled;
        var originalHold = app.Capture.Hold;
        bool preview = app.hud.PhonePreview;
        var oldDatabase = app.settings.attackSpells;
        int oldLimit = app.settings.playerBattle.maximumCombo;
        var hud = app.hud;
        var screen = hud.ResultScreen;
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
            var rules = new BossBattleRules(app.settings.testBoss.BuildRules(app.settings.playerBattle))
            {
                MaximumCombo = 6,
            };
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
            var longList = scope.Own(ScriptableObject.CreateInstance<QuestDatabase>());
            longList.questsPerRound = 30;
            longList.quests = Enumerable.Range(0, longList.questsPerRound).Select(i =>
            {
                var quest = scope.Own(ScriptableObject.CreateInstance<QuestDefinition>());
                quest.id = "long-" + i;
                quest.condition = QuestKind.PerfectHunt;
                quest.displayName = string.Concat(Enumerable.Repeat("긴 퀘스트 이름 검증 ", 8));
                quest.description = "검증";
                return quest;
            }).ToArray();
            app.settings.questDatabase = longList;
            app.settings.questsEnabled = true;
            app.Capture.Hold = _ => true;
            app.BeginScanning();
            app.Restart();
            Check(app.ShuffleLayout(), "A fresh field selects quests from the long result fixture");
            Check(app.Quests?.Quests.Length == 30, $"Selected {app.Quests?.Quests.Length} fixture quests");
            void PlayToResult()
            {
                Check(app.StartRound(), "Round starts");
                for (int i = 0; i < 2400 && !app.Round.Finished; i++)
                    app.Round.Tick(.25f);
                Check(app.Round.Finished, "Round settles through normal gameplay");
            }
            PlayToResult();
            hud.PhonePreview = true;
            int frame = Time.frameCount;
            await Task.Delay(1950);
            Check(app.Settlement.LastScore?.Quests.Length == longList.questsPerRound, $"Settlement produced {app.Settlement.LastScore?.Quests.Length} result rows");
            Check(Time.frameCount > frame && screen.Round == app.Round, "Finished round reaches the phone result screen");
            screen.SkipReveal();
            var view = new Rect(20, 350, 500, 250);
            void Drag(Event e) => screen.HandleResultDrag(e, view, 5000);
            Drag(new Event { type = EventType.MouseDown, mousePosition = new Vector2(50, 400) });
            Drag(new Event { type = EventType.MouseDrag, delta = new Vector2(0, -180) });
            Check(screen.Scroll.y == 180, "Finger drag scrolls result content");
            Drag(new Event { type = EventType.MouseUp });
            Drag(new Event { type = EventType.MouseDrag, delta = new Vector2(0, -180) });
            Check(screen.Scroll.y == 180, "Released drag no longer changes scroll");
            EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
            await Task.Delay(300);
            System.IO.Directory.CreateDirectory("Temp/ResultCombo");
            ScreenCapture.CaptureScreenshot("Temp/ResultCombo/long-results.png");
            await Task.Delay(250);
            app.Restart();
            PlayToResult();
            await Task.Delay(150);
            Check(screen.Scroll == Vector2.zero, "New round clears old result scroll");
            return new { passed = checks.Count, checks };
        }
        finally
        {
            app.settings.questDatabase = originalQuests;
            app.settings.questsEnabled = questsEnabled;
            app.Capture.Hold = originalHold;
            app.settings.attackSpells = oldDatabase;
            app.settings.playerBattle.maximumCombo = oldLimit;
            app.ReturnToOpening();
            hud.PhonePreview = preview;
            Object.DestroyImmediate(database);
            Object.DestroyImmediate(spell);

        }
    }
}
