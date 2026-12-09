using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyMonsterCombat
{
    public static object Data() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                var checks = new List<string>();
                void Check(bool value, string label)
                {
                    if (!value)
                        throw new Exception(label);
                    checks.Add(label);
                }
                var s = VerificationScope.Settings;
                var m = scope.CopyMonster(s.testBoss);

                Check(!m.ValidationErrors().Any(), "Migrated monster is valid");
                var old = m.BuildRules(s.playerBattle);
                m.combatProfile.health = 777;
                m.combatProfile.parts.First(p => p.part == BossPart.Head).multiplier = 3;
                m.combatProfile.parts.First(p => p.part == BossPart.Head).interruptsAttack = true;
                m.combatProfile.parts.First(p => p.part == BossPart.Hand).interruptsAttack = false;
                m.combatProfile.attacks[0].damage = 7;
                m.combatProfile.attacks[0].tellSeconds = .4f;
                m.combatProfile.attacks[0].dodgeAngle = 28;
                m.combatProfile.attacks[0].resultSeconds = .3f;
                m.combatProfile.attacks[0].leftWeight = 0;
                m.combatProfile.attacks[0].centreWeight = 0;
                m.combatProfile.attacks[0].rightWeight = 1;
                Check(
                    old.BossHealth == 400
                        && old.Parts.First(p => p.Part == BossPart.Head).Multiplier == 2
                        && old.Attacks[0].Damage == 25,
                    "Existing battle rules remain isolated from asset edits"
                );
                var copied = new BossBattleRules(old) { BossHealth = 1 };
                Check(copied.BossHealth == 1 && old.BossHealth == 400
                    && copied.Attacks[0].Damage == 25 && copied.Parts.First(p => p.Part == BossPart.Head).Multiplier == 2,
                    "Copying rules can change the new battle without changing the original");
                BossBattle New() => new BossBattle(m.BuildRules(s.playerBattle), 1, s.attackSpells.BuildCatalog());
                var b = New();
                b.Add(HandSign.Rock);
                b.Attack(BossPart.Head);
                Check(
                    b.MaximumBossHealth == 777 && b.LastDamage == 48 && b.BossHealth == 729,
                    "Monster HP and head multiplier drive damage"
                );
                b.Tick(10, DodgeDirection.Centre);
                Check(b.Phase == BattlePhase.BossResult, "Head can interrupt through data");
                b = New();
                b.Add(HandSign.Rock);
                b.Attack(BossPart.Hand);
                b.Tick(10, DodgeDirection.Centre);
                Check(b.Phase == BattlePhase.BossTell, "Hand interruption can be disabled through data");
                Check(
                    b.Remaining == .4f && b.DodgeAngle == 28 && b.BossDirection == DodgeDirection.Right,
                    "Attack timing, angle and direction weights drive tell"
                );
                b.Tick(.4f, DodgeDirection.Right);
                Check(
                    b.PlayerHealth == 93 && b.Remaining == .3f,
                    "Attack damage and result time come from selected pattern"
                );
                m.combatProfile.attacks = new[]
                {
                    new MonsterAttackRule
                    {
                        name = "Second pattern",
                        damage = 13,
                        tellSeconds = .8f,
                        dodgeAngle = 40,
                    },
                };
                b = New();
                b.Add(HandSign.Rock);
                b.Attack(BossPart.Miss);
                b.Tick(10, DodgeDirection.Centre);
                Check(
                    b.AttackName == "Second pattern" && b.Remaining == .8f && b.DodgeAngle == 40,
                    "Replacing attack pattern requires no controller edit"
                );
                m.combatProfile.parts.First(p => p.part == BossPart.Body).multiplier = 0;
                b = New();
                b.Add(HandSign.Rock);
                b.Attack(BossPart.Body);
                Check(b.LastDamage == 0 && b.BossHealth == 777, "Zero part multiplier grants immunity");
                m.combatProfile.surfaces[0].rendererPath = "missing";
                Check(m.ValidationErrors().Any(), "Invalid renderer binding is rejected");
                bool blocked = false;
                try
                {
                    m.BuildRules(s.playerBattle);
                }
                catch (InvalidOperationException)
                {
                    blocked = true;
                }
                Check(blocked, "Invalid monster cannot start a battle");
                Check(
                    !s.testBoss.ValidationErrors().Any() && s.testBoss.combatProfile.health == 400,
                    "Tests preserve authored monster asset"
                );
                return new { passed = checks.Count, checks };
            }
        );

    public static object HitAndMesh() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                var settings = VerificationScope.Settings;
                var monster = scope.CopyMonster(settings.testBoss);
                var owned = new List<Object>();
                scope.Defer(() =>
                {
                    for (int i = owned.Count - 1; i >= 0; i--)
                        if (owned[i])
                            Object.DestroyImmediate(owned[i]);
                });
                var checks = new List<string>();
                void Check(bool ok, string label)
                {
                    if (!ok)
                        throw new Exception(label);
                    checks.Add(label);
                }

                var body = monster.combatProfile.parts.First(p => p.part == BossPart.Body);
                BossBattle New() =>
                    new BossBattle(monster.BuildRules(settings.playerBattle), 1, settings.attackSpells.BuildCatalog());
                foreach (float multiplier in new[] { 0f, .001f, 1f })
                {
                    body.multiplier = multiplier;
                    body.interruptsAttack = true;
                    var battle = New();
                    battle.Add(HandSign.Rock);
                    battle.Attack(BossPart.Body);
                    Check(
                        battle.LastHitPart == BossPart.Body
                            && BattleHud.AttackResultText(settings.text, battle)
                                == string.Format(settings.text.battle.damage, battle.LastDamage),
                        "Hit display for multiplier " + multiplier
                    );
                    battle.Tick(10, DodgeDirection.Centre);
                    Check(
                        battle.Interrupted && battle.Phase == BattlePhase.BossResult,
                        "Hit interrupts at multiplier " + multiplier
                    );
                }
                var miss = New();
                miss.Add(HandSign.Rock);
                miss.Attack(BossPart.Miss);
                Check(
                    miss.LastHitPart == BossPart.Miss
                        && BattleHud.AttackResultText(settings.text, miss) == settings.text.battle.miss
                        && !miss.Interrupted,
                    "Miss remains distinct and does not interrupt"
                );
                var saved = miss.LastHitPart;
                Check(
                    !miss.Attack(BossPart.Head) && miss.LastHitPart == saved,
                    "Rejected attack preserves previous hit"
                );
                foreach (bool skinned in new[] { false, true })
                {
                    var root = new GameObject("Mesh validation model");
                    owned.Add(root);
                    var child = new GameObject("HitSurface");
                    child.transform.SetParent(root.transform, false);
                    MeshFilter filter = null;
                    SkinnedMeshRenderer skin = null;
                    if (skinned)
                        skin = child.AddComponent<SkinnedMeshRenderer>();
                    else
                    {
                        child.AddComponent<MeshRenderer>();
                        filter = child.AddComponent<MeshFilter>();
                    }
                    void Set(Mesh mesh)
                    {
                        if (skin)
                            skin.sharedMesh = mesh;
                        else
                            filter.sharedMesh = mesh;
                    }
                    var profile = monster.combatProfile;
                    profile.prefab = root;
                    profile.movement = new MonsterMotion { animation = MonsterModelAnimation.Procedural };
                    profile.surfaces = new[]
                    {
                        new MonsterSurface { rendererPath = "HitSurface", part = BossPart.Body },
                    };
                    foreach (string kind in new[] { "missing", "empty", "verticesOnly", "triangles" })
                    {
                        Mesh mesh = null;
                        if (kind != "missing")
                        {
                            mesh = new Mesh();
                            owned.Add(mesh);
                            if (kind != "empty")
                                mesh.vertices = new[] { Vector3.zero, Vector3.up, Vector3.right };
                            if (kind == "triangles")
                                mesh.triangles = new[] { 0, 1, 2 };
                        }
                        Set(mesh);
                        var errors = profile.ValidationErrors().ToArray();
                        bool valid = kind == "triangles";
                        Check(
                            valid ? errors.Length == 0 : errors.Any(e => e.Contains("HitSurface")),
                            (skinned ? "Skinned" : "Static") + " mesh " + kind
                        );
                        bool blocked = false;
                        try
                        {
                            monster.BuildRules(settings.playerBattle);
                        }
                        catch (InvalidOperationException e)
                        {
                            blocked = e.Message.Contains(monster.displayName) && e.Message.Contains("HitSurface");
                        }
                        Check(blocked != valid, "BuildRules validation " + skinned + " " + kind);
                    }
                }
                return new { passed = checks.Count, checks };
            }
        );

    public static object Validation() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                var checks = new List<string>();
                void Check(bool ok, string label)
                {
                    if (!ok)
                        throw new Exception(label);
                    checks.Add(label);
                }
                var settings = VerificationScope.Settings;
                var monster = scope.CopyMonster(settings.testBoss);
                var profile = monster.combatProfile;

                Check(!profile.ValidationErrors().Any(), "Existing boss remains valid");
                var motion = profile.movement;
                profile.movement = null;
                Check(profile.ValidationErrors().Any(x => x.Contains("movement")), "Missing movement rejected");
                profile.movement = motion;
                var left = motion.leftArmPath;
                motion.leftArmPath = "Missing/Arm";
                Check(profile.ValidationErrors().Any(x => x.Contains("leftArmPath")), "Invalid left arm rejected");
                motion.leftArmPath = left;
                var right = motion.rightArmPath;
                motion.rightArmPath = "Missing/Arm";
                Check(profile.ValidationErrors().Any(x => x.Contains("rightArmPath")), "Invalid right arm rejected");
                motion.rightArmPath = right;
                var animation = motion.animation;
                motion.animation = (MonsterModelAnimation)999;
                Check(profile.ValidationErrors().Any(x => x.Contains("animation")), "Invalid animation rejected");
                motion.animation = animation;
                motion.leftArmPath = "";
                motion.rightArmPath = "";
                Check(!profile.ValidationErrors().Any(), "Optional arm paths allowed");
                motion.leftArmPath = left;
                motion.rightArmPath = right;
                foreach (var field in new[] { "weight", "dodgeAngle", "leftWeight", "centreWeight", "rightWeight" })
                foreach (var value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    var info = typeof(MonsterAttackRule).GetField(field);
                    var original = info.GetValue(profile.attacks[0]);
                    info.SetValue(profile.attacks[0], value);
                    Check(profile.ValidationErrors().Any(x => x.Contains(field)), field + " rejects " + value);
                    info.SetValue(profile.attacks[0], original);
                }
                var attack = profile.attacks[0];
                attack.leftWeight = attack.centreWeight = attack.rightWeight = float.MaxValue;
                Check(!profile.ValidationErrors().Any(), "Large finite direction weights allowed");
                var directions = new HashSet<DodgeDirection>();
                for (int seed = 0; seed < 30; seed++)
                {
                    var battle = new BossBattle(
                        monster.BuildRules(settings.playerBattle),
                        seed,
                        settings.attackSpells.BuildCatalog()
                    );
                    battle.Add(HandSign.Rock);
                    battle.Attack(BossPart.Miss);
                    battle.Tick(10, DodgeDirection.Centre);
                    directions.Add(battle.BossDirection);
                }
                Check(directions.Count == 3, "Large direction weight sum does not overflow into fixed direction");
                return new { passed = checks.Count, checks };
            }
        );

    public static Task<object> Model() =>
        VerificationScope.RunAsync(async scope =>
        {
            var checks = new List<string>();
            void Check(bool value, string label)
            {
                if (!value)
                    throw new Exception(label);
                checks.Add(label);
            }
            var app = scope.App;
            app.ReturnToOpening();
            await Task.Delay(100);
            var original = app.settings.testBoss;
            var m = scope.CopyMonster(original);

            m.displayName = "Data test boss";
            m.combatProfile.health = 888;
            m.combatProfile.height = 2;
            m.combatProfile.spawnDistance = 4;
            m.combatProfile.movement.enabled = false;
            m.combatProfile.headHeightFraction = 0;
            app.settings.testBoss = m;
            app.Boss.OnApplicationFocus(true);
            var cameraPosition = app.Boss.Camera.transform.position;
            app.Boss.Begin();
            await Task.Delay(100);
            var view = Object.FindAnyObjectByType<BossModelView>();
            Check(
                view.name == m.displayName && app.Boss.Battle.BossHealth == 888,
                "Controller uses selected monster name and health"
            );
            Check(Mathf.Abs(view.Bounds.size.y - 2) < .05f, "Model height follows monster asset");
            Check(
                Mathf.Abs(Vector3.ProjectOnPlane(view.transform.position - cameraPosition, Vector3.up).magnitude - 4)
                    < .01f,
                "Placement distance follows monster asset"
            );
            Check(
                Mathf.Abs(view.transform.position.y - (cameraPosition.y - m.combatProfile.cameraHeightOffset)) < .01f,
                "Placement floor offset follows monster asset"
            );
            var position = view.transform.position;
            var rotation = view.transform.rotation;
            await Task.Delay(150);
            Check(
                view.transform.position == position && view.transform.rotation == rotation,
                "Movement can be disabled in data"
            );
            m.combatProfile.health = 999;
            m.combatProfile.height = 1;
            m.combatProfile.movement.enabled = true;
            Check(
                app.Boss.Battle.BossHealth == 888 && Mathf.Abs(view.Bounds.size.y - 2) < .05f,
                "Active model and battle retain start snapshot"
            );
            app.Boss.Retry();
            await Task.Delay(100);
            view = Object.FindAnyObjectByType<BossModelView>();
            Check(
                app.Boss.Battle.BossHealth == 999 && view.Bounds.size.y < 1.1f,
                "Retry recreates model and rules from updated asset"
            );
            position = view.transform.position;
            await Task.Delay(150);
            Check(
                Vector3.Distance(position, view.transform.position) > .001f,
                "Retry applies changed movement settings"
            );
            return new { passed = checks.Count, checks };
        });

    public static object MeshEntry() =>
        VerificationScope.Run(scope =>
        {
            var app = scope.App;
            app.ReturnToOpening();
            var original = app.settings.testBoss;
            var monster = scope.CopyMonster(original);
            var root = scope.Own(new GameObject("Missing mesh model"));
            var surface = new GameObject("HitSurface");
            surface.transform.SetParent(root.transform, false);
            surface.AddComponent<MeshRenderer>();
            surface.AddComponent<MeshFilter>();
            int passed = 0;

            var p = monster.combatProfile;
            p.prefab = root;
            p.movement = new MonsterMotion { animation = MonsterModelAnimation.Procedural };
            p.surfaces = new[]
            {
                new MonsterSurface { rendererPath = "HitSurface", part = BossPart.Body },
            };
            app.settings.testBoss = monster;
            bool blocked = false;
            try
            {
                app.Boss.Begin();
            }
            catch (InvalidOperationException e)
            {
                blocked = e.Message.Contains("HitSurface");
            }
            if (!blocked || app.Boss.Active || !app.Opening)
                throw new Exception("Invalid mesh changed game state");
            passed++;
            app.settings.testBoss = original;
            app.Boss.Begin();
            if (!app.Boss.Active)
                throw new Exception("Valid start failed");
            passed++;
            app.Boss.Retry();
            if (!app.Boss.Active)
                throw new Exception("Valid retry failed");
            passed++;
            app.Boss.Exit();
            if (!app.Opening || app.Boss.Active)
                throw new Exception("Exit failed");
            passed++;
            return new { passed };
        });

    public static object ValidationEntry() =>
        VerificationScope.Run(scope =>
        {
            var app = scope.App;
            app.ReturnToOpening();
            var original = app.settings.testBoss;
            var monster = scope.CopyMonster(original);
            int passed = 0;

            app.settings.testBoss = monster;
            foreach (var invalid in new[] { 0, 1, 2 })
            {
                var motion = monster.combatProfile.movement;
                var angle = monster.combatProfile.attacks[0].dodgeAngle;
                if (invalid == 0)
                    monster.combatProfile.movement = null;
                if (invalid == 1)
                    monster.combatProfile.movement.leftArmPath = "Missing";
                if (invalid == 2)
                    monster.combatProfile.attacks[0].dodgeAngle = float.NaN;
                bool blocked = false;
                try
                {
                    app.Boss.Begin();
                }
                catch (InvalidOperationException e)
                {
                    blocked = e.Message.Contains(monster.displayName);
                }
                if (!blocked || app.Boss.Active || !app.Opening)
                    throw new Exception("Invalid battle changed app state: " + invalid);
                passed++;
                monster.combatProfile.movement = motion;
                monster.combatProfile.movement.leftArmPath = original.combatProfile.movement.leftArmPath;
                monster.combatProfile.attacks[0].dodgeAngle = angle;
            }
            app.Boss.Begin();
            if (!app.Boss.Active)
                throw new Exception("Valid begin failed");
            passed++;
            app.Boss.Retry();
            if (!app.Boss.Active)
                throw new Exception("Retry failed");
            passed++;
            app.Boss.Exit();
            if (!app.Opening || app.Boss.Active)
                throw new Exception("Exit failed");
            passed++;
            return new { passed };
        });

    public static object Core() =>
        new
        {
            data = Data(),
            hits = HitAndMesh(),
            validation = Validation(),
        };

    public static async Task<object> Runtime() =>
        new
        {
            model = await Model(),
            meshEntry = MeshEntry(),
            validationEntry = ValidationEntry(),
        };
}
