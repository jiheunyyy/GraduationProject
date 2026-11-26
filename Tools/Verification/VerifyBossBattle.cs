using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using MoleHunt.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyBossBattle
{
    public static Task<object> MovingUi() =>
        VerificationScope.RunAsync(async scope =>
        {
            var checks = new List<string>();
            void Check(bool value, string label)
            {
                if (!value)
                    throw new Exception(label);
                checks.Add(label);
            }
            var app = Object.FindAnyObjectByType<HuntSession>();
            app.ReturnToOpening();
            await Task.Delay(100);
            app.Boss.SendMessage("OnApplicationFocus", true);
            app.Boss.Begin();
            await Task.Delay(100);
            var c = app.Boss;
            var v = Object.FindAnyObjectByType<BossModelView>();
            // The procedural motion offsets the boss in root-local space, so only the hierarchy is fixed, not the local offset.
            Check(
                v.transform.parent == c.BattleRoot
                    && c.BattleRoot.name == "Battle root"
                    && c.BattleRoot.childCount == 1
                    && v.transform.localPosition.magnitude < 1,
                "Boss is the single child of its battle root (anchor-ready hierarchy)"
            );
            Check(!c.Anchored, "Editor has no AR anchors: world placement is kept");
            c.Recognize(HandSign.Rock);
            c.Recognize(HandSign.Rock);
            c.Recognize(HandSign.Scissors);
            Check(c.ComboText == "주먹 → 가위", "Duplicate observations are silently omitted from displayed combo");
            Check(c.Battle.Combo.Count == 2, "Repeated recognition does not duplicate combo token");
            c.Recognize(HandSign.Paper);
            Check(c.Battle.CanAttack && c.Battle.SpellName == "지진", "Third valid pose shows completed spell");
            var p = v.transform.position;
            var r = v.transform.rotation;
            await Task.Delay(250);
            Check(
                Vector3.Distance(p, v.transform.position) > .005f && Quaternion.Angle(r, v.transform.rotation) > .1f,
                "Boss continuously translates and turns"
            );
            c.SendMessage("OnApplicationPause", true);
            p = v.transform.position;
            await Task.Delay(100);
            Check(v.transform.position == p, "Movement pauses with battle");
            c.SendMessage("OnApplicationPause", false);
            c.ResetCombo();
            Check(c.Battle.Combo.Count == 0 && c.ComboText == "", "Reset clears displayed combo");
            foreach (
                var sign in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper, HandSign.Rock, HandSign.Scissors }
            )
                c.Recognize(sign);
            UnityEditor
                .EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"))
                .Focus();
            System.IO.Directory.CreateDirectory("Temp/Boss");
            await Task.Delay(150);
            ScreenCapture.CaptureScreenshot("Temp/Boss/moving-ui.png");
            await Task.Delay(200);
            c.SendMessage("OnApplicationFocus", true);
            // Exact surface queries must still find every limb after multiple animation poses.
            for (int frame = 0; frame < 3; frame++)
            {
                v.Advance(.7f);
                v.Pick(c.Camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out _, true);
                var hits = new HashSet<BossPart>();
                for (int y = 0; y < 100; y++)
                for (int x = 0; x < 100; x++)
                    hits.Add(v.Pick(c.Camera.ViewportPointToRay(new Vector3(x / 99f, y / 99f, 0)), out _));
                Check(
                    hits.Contains(BossPart.Head)
                        && hits.Contains(BossPart.Body)
                        && hits.Contains(BossPart.Hand)
                        && hits.Contains(BossPart.Foot),
                    "Moving pose keeps all four hit regions " + frame
                );
            }
            var root = c.BattleRoot.gameObject;
            c.Exit();
            await Task.Delay(50);
            Check(
                !root && c.BattleRoot == null && !Object.FindAnyObjectByType<BossModelView>(),
                "Exit destroys the battle root and boss view"
            );
            return new { passed = checks.Count, checks };
        });

    public static Task<object> Review() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = Object.FindAnyObjectByType<HuntSession>();
            app.ReturnToOpening();
            UnityEditor
                .EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"))
                .Focus();
            System.IO.Directory.CreateDirectory("Temp/Boss");
            await Task.Delay(200);
            ScreenCapture.CaptureScreenshot("Temp/Boss/opening.png");
            await Task.Delay(200);
            app.Boss.SendMessage("OnApplicationFocus", true);
            app.Boss.Begin();
            await Task.Delay(200);
            foreach (var s in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
                app.Boss.Battle.Add(s);
            ScreenCapture.CaptureScreenshot("Temp/Boss/combo.png");
            await Task.Delay(200);
            if (!app.Boss.Attack())
                throw new Exception("Review attack failed");
            await Task.Delay(850);
            ScreenCapture.CaptureScreenshot("Temp/Boss/dodge.png");
            await Task.Delay(200);
            var phase = app.Boss.Battle.Phase;
            for (int i = 0; i < 100 && app.Boss.Battle.Phase != BattlePhase.PlayerTurn; i++)
            {
                app.Boss.SendMessage("OnApplicationFocus", true);
                await Task.Delay(50);
            }
            if (app.Boss.Battle.Phase != BattlePhase.PlayerTurn)
                throw new Exception("Real time turn did not return");
            ScreenCapture.CaptureScreenshot("Temp/Boss/next-turn.png");
            await Task.Delay(200);
            return new
            {
                tell = phase.ToString(),
                app.Boss.Battle.Turn,
                app.Boss.Battle.PlayerHealth,
            };
        });

    public static object Core()
    {
        var checks = new List<string>();
        void Check(bool yes, string text)
        {
            if (!yes)
                throw new Exception(text);
            checks.Add(text);
        }
        var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<GameSettings>(
            MoleHunt.Editor.MoleHuntSceneSetup.SettingsPath
        );
        var rules = settings.testBoss.BuildRules(settings.playerBattle);
        var catalog = UnityEditor
            .AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHunt.Editor.MoleHuntSceneSetup.SettingsPath)
            .attackSpells.BuildCatalog();
        BossBattle New() => new BossBattle(rules, 17, catalog);
        void Ready(BossBattle b)
        {
            b.Add(HandSign.Scissors);
            b.Add(HandSign.Rock);
            b.Add(HandSign.Paper);
        }
        var battle = New();
        Check(!battle.Attack(BossPart.Head), "Cannot attack with empty combo");
        Check(
            battle.Add(HandSign.Scissors) && !battle.Add(HandSign.Scissors) && battle.Combo.Count == 1,
            "Repeated pose does not add a token"
        );
        Check(!battle.Add(HandSign.None), "Unknown gesture ignored");
        Check(battle.CanAttack && battle.SpellName == "자르기", "One pose selects its own attack");
        battle.Add(HandSign.Rock);
        Check(battle.CanAttack && battle.SpellName == "관통 펀치", "Two poses replace the one-pose attack");
        battle.Add(HandSign.Scissors);
        Check(battle.CanAttack && battle.Spell.Id == "ATK-001", "First and third may match");
        Check(
            battle.PreviewDamage == battle.Spell.Damage && battle.SpellName == "바람 칼날",
            "Three-pose spell has its own fixed damage and name"
        );
        battle.Add(HandSign.Paper);
        Check(
            battle.Spell == null && !battle.CanAttack && battle.PreviewDamage == 0 && !battle.Attack(BossPart.Head),
            "Undefined four-pose sequence cannot reuse or strengthen three-pose spell"
        );
        battle.Add(HandSign.Rock);
        Check(
            battle.Spell == null && !battle.CanAttack && battle.PreviewDamage == 0 && !battle.Attack(BossPart.Head),
            "Undefined five-pose sequence cannot attack"
        );
        var future = new AttackSpell(
            "TEST",
            "Test only",
            10,
            HandSign.Scissors,
            HandSign.Rock,
            HandSign.Paper,
            HandSign.Scissors
        );
        Check(
            future.Matches(new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper, HandSign.Scissors })
                && !future.Matches(new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
                && !future.Matches(new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper, HandSign.Rock }),
            "Future spell matches its entire sequence including length"
        );
        Check(!battle.Add(HandSign.Paper) && battle.Combo.Count == 5, "Combo cap enforced");
        Check(battle.Phase == BattlePhase.PlayerTurn, "No automatic cast while building combo");
        battle.ClearCombo();
        Check(
            battle.Combo.Count == 0 && battle.Add(HandSign.Rock) && battle.Combo.Count == 1,
            "Reset starts blank: the pose held before the reset re-enters as the first token"
        );
        var keys = new HashSet<string>();
        foreach (var a in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
        {
            var single = New();
            single.Add(a);
            Check(
                single.CanAttack
                    && keys.Add(single.Spell.Id)
                    && single.Attack(BossPart.Body)
                    && single.BossHealth == rules.bossHealth - single.LastDamage,
                "One-pose attack applies damage " + a
            );
            foreach (var b in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
            {
                if (a == b)
                    continue;
                var pair = New();
                pair.Add(a);
                pair.Add(b);
                Check(
                    pair.CanAttack
                        && keys.Add(pair.Spell.Id)
                        && pair.Attack(BossPart.Body)
                        && pair.BossHealth == rules.bossHealth - pair.LastDamage,
                    "Distinct two-pose attack applies damage " + a + b
                );
            }
        }
        foreach (var a in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
        foreach (var b in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
        foreach (var c in new[] { HandSign.Scissors, HandSign.Rock, HandSign.Paper })
        {
            if (a == b || b == c)
                continue;
            var s = catalog.Find(new[] { a, b, c });
            Check(s != null && keys.Add(s.Id), "Unique spell " + a + b + c);
        }
        var damages = new List<int>();
        foreach (var part in new[] { BossPart.Head, BossPart.Body, BossPart.Hand, BossPart.Foot })
        {
            var b = New();
            Ready(b);
            b.Attack(part);
            damages.Add(b.LastDamage);
            Check(b.BossHealth == rules.bossHealth - b.LastDamage, "Health applies " + part);
        }
        Check(
            damages[0] > damages[1] && damages[1] > damages[2] && damages[2] > damages[3],
            "Distinct damage by body part; head strongest"
        );
        foreach (var part in new[] { BossPart.Hand, BossPart.Foot })
        {
            var b = New();
            Ready(b);
            b.Attack(part);
            b.Tick(10, DodgeDirection.Centre);
            Check(b.Phase == BattlePhase.BossResult && b.PlayerHealth == 100, "Limb skips boss counterattack " + part);
            b.Tick(10, DodgeDirection.Centre);
            Check(
                b.Phase == BattlePhase.PlayerTurn && b.Combo.Count == 0 && !b.Interrupted,
                "New turn clears interruption " + part
            );
            Ready(b);
            b.Attack(BossPart.Body);
            b.Tick(10, DodgeDirection.Centre);
            Check(b.Phase == BattlePhase.BossTell, "Interruption lasts exactly one counterattack " + part);
        }
        var miss = New();
        Ready(miss);
        Check(
            miss.Attack(BossPart.Miss) && miss.BossHealth == 400 && miss.LastDamage == 0,
            "Miss consumes turn but no boss HP"
        );
        Check(
            !miss.Attack(BossPart.Head) && !miss.Add(HandSign.Rock),
            "Cannot double attack or input during boss turn"
        );
        miss.Tick(10, DodgeDirection.Centre);
        Check(
            miss.Phase == BattlePhase.BossTell && miss.Remaining == rules.attacks[0].tellSeconds,
            "Tell receives full reaction time"
        );
        miss.Tick(10, miss.BossDirection);
        Check(miss.PlayerHealth == 75, "Matching direction takes damage");
        miss.Tick(10, DodgeDirection.Centre);
        Check(miss.Turn == 2 && miss.Phase == BattlePhase.PlayerTurn, "Turn loop returns to player");
        Ready(miss);
        miss.Attack(BossPart.Miss);
        miss.Tick(10, DodgeDirection.Centre);
        miss.Tick(10, (DodgeDirection)(((int)miss.BossDirection + 1) % 3));
        Check(miss.PlayerHealth == 75, "Different direction dodges");
        Check(
            BossBattle.Direction(-16, 15) == DodgeDirection.Left
                && BossBattle.Direction(16, 15) == DodgeDirection.Right
                && BossBattle.Direction(0, 15) == DodgeDirection.Centre,
            "Camera yaw maps to three lanes"
        );
        Check(
            BossBattle.Direction(Mathf.DeltaAngle(359, 1), 15) == DodgeDirection.Centre,
            "Yaw wraps across 360 degrees"
        );
        var loss = New();
        for (int i = 0; i < 4; i++)
        {
            Ready(loss);
            loss.Attack(BossPart.Miss);
            loss.Tick(10, DodgeDirection.Centre);
            loss.Tick(10, loss.BossDirection);
            loss.Tick(10, DodgeDirection.Centre);
        }
        Check(
            loss.Phase == BattlePhase.Lost && loss.PlayerHealth == 0 && !loss.Add(HandSign.Rock),
            "Zero player health ends battle"
        );
        var winRules = settings.testBoss.BuildRules(settings.playerBattle);
        winRules.bossHealth = 1;
        var win = new BossBattle(winRules, 1, catalog);
        Ready(win);
        win.Attack(BossPart.Head);
        win.Tick(10, DodgeDirection.Centre);
        Check(
            win.Phase == BattlePhase.Won && win.BossHealth == 0 && win.PlayerHealth == 100,
            "Killing blow prevents counterattack"
        );
        var directions = new HashSet<DodgeDirection>();
        for (int i = 0; i < 40; i++)
        {
            var b = new BossBattle(rules, i, catalog);
            Ready(b);
            b.Attack(BossPart.Miss);
            b.Tick(10, DodgeDirection.Centre);
            directions.Add(b.BossDirection);
        }
        Check(directions.Count == 3, "Random attacks cover all directions");
        return new { passed = checks.Count, checks };
    }

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            if (!Application.isPlaying)
                throw new Exception("Enter Play mode first");
            var checks = new List<string>();
            void Check(bool yes, string text)
            {
                if (!yes)
                    throw new Exception(text);
                checks.Add(text);
            }
            var app = Object.FindAnyObjectByType<HuntSession>();
            if (app.BossActive)
            {
                app.Boss.Exit();
                await Task.Delay(100);
            }
            app.ReturnToOpening();
            // The batch-mode editor has no OS focus. Simulate focus for the runtime input test.
            app.Boss.SendMessage("OnApplicationFocus", true);
            int frame = Time.frameCount;
            await Task.Delay(200);
            Check(Time.frameCount > frame, "Player loop advances");
            app.Boss.Begin();
            await Task.Delay(200);
            var control = app.Boss;
            var view = Object.FindAnyObjectByType<BossModelView>();
            Check(
                app.BossActive && !app.hud.enabled && !app.boardRoot.gameObject.activeSelf,
                "Boss mode isolates hunt view and HUD"
            );
            Check(view && view.Bounds.size.y > 1, "Boss model larger than one metre");
            // Refresh the pose once, then pick and fire without yielding to moving animation.
            view.Pick(control.Camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out _, true);
            var hits = new Dictionary<BossPart, int>();
            Vector3 firstHit = default;
            float best = 100;
            for (int y = 0; y < 100; y++)
            for (int x = 0; x < 100; x++)
            {
                var ray = control.Camera.ViewportPointToRay(new Vector3(x / 99f, y / 99f, 0));
                var part = view.Pick(ray, out var point);
                if (!hits.ContainsKey(part))
                    hits[part] = 0;
                hits[part]++;
                float score = Mathf.Abs(x - 50) + Mathf.Abs(y - 60);
                if (part == BossPart.Head && score < best)
                {
                    firstHit = point;
                    best = score;
                }
            }
            foreach (var part in new[] { BossPart.Head, BossPart.Body, BossPart.Hand, BossPart.Foot, BossPart.Miss })
                Check(hits.ContainsKey(part), "Visible silhouette can select " + part);
            control.Camera.transform.LookAt(firstHit);
            control.Battle.Add(HandSign.Scissors);
            control.Battle.Add(HandSign.Rock);
            control.Battle.Add(HandSign.Paper);
            Check(control.Attack() && control.Battle.LastDamage > 0, "Attack button ray hits actual model");
            Check(!control.Attack(), "Controller prevents double attack");
            var gestureEvent = typeof(ArHandForeground).GetField(
                "GestureRecognized",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );
            var emit = (Action<HandSign>)gestureEvent.GetValue(app.HandForeground);
            emit(HandSign.Paper);
            Check(control.Battle.Combo.Count == 0, "Gesture events ignored outside player turn");
            control.Retry();
            emit(HandSign.Scissors);
            emit(HandSign.Rock);
            emit(HandSign.Paper);
            Check(
                control.Battle.Combo.Count == 3 && control.Battle.CanAttack,
                "Stable gesture event connects to battle combo"
            );
            control.SendMessage("OnApplicationPause", true);
            emit(HandSign.Rock);
            Check(!control.Attack() && control.Battle.Combo.Count == 3, "Pause blocks attacks and gesture events");
            control.SendMessage("OnApplicationPause", false);
            control.SendMessage("OnApplicationFocus", false);
            emit(HandSign.Rock);
            Check(!control.Attack() && control.Battle.Combo.Count == 3, "Lost focus blocks attacks and gesture events");
            control.SendMessage("OnApplicationFocus", true);
            control.Retry();
            control.Camera.transform.rotation = Quaternion.LookRotation(Vector3.up);
            control.Battle.Add(HandSign.Scissors);
            control.Battle.Add(HandSign.Rock);
            control.Battle.Add(HandSign.Paper);
            Check(control.Attack() && control.Battle.LastDamage == 0, "Crosshair outside model misses");
            control.Exit();
            await Task.Delay(150);
            Check(
                !app.BossActive && app.Opening && app.FloorScanner.enabled && app.Depth.enabled,
                "Exit restores opening and scanner lifecycle"
            );
            app.FlowHud.StartGame();
            await Task.Delay(100);
            Check(!app.Opening && app.hud.enabled, "Normal game still starts after boss exit");
            app.ReturnToOpening();
            app.Boss.Begin();
            await Task.Delay(100);
            Check(app.Boss.Battle.BossHealth == app.settings.testBoss.combatProfile.health, "Reentry resets health");
            return new
            {
                passed = checks.Count,
                checks,
                hits = hits.ToDictionary(p => p.Key.ToString(), p => p.Value),
            };
        });
}
