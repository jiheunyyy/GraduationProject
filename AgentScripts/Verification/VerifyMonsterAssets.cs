using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class VerifyMonsterAssets
{
    public static object Core()
    {
        var checks=new List<string>();
        void Check(bool value,string label) { if(!value) throw new Exception(label); checks.Add(label); }
        var s=AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
        var m=s.testBoss.CreateRuntimeCopy();
        try
        {
            Check(!m.ValidationErrors().Any(),"Migrated monster is valid");
            var old=m.BuildRules(s.playerBattle);
            m.combatProfile.health=777;
            m.combatProfile.parts.First(p=>p.part==BossPart.Head).multiplier=3;
            m.combatProfile.parts.First(p=>p.part==BossPart.Head).interruptsAttack=true;
            m.combatProfile.parts.First(p=>p.part==BossPart.Hand).interruptsAttack=false;
            m.combatProfile.attacks[0].damage=7; m.combatProfile.attacks[0].tellSeconds=.4f; m.combatProfile.attacks[0].dodgeAngle=28; m.combatProfile.attacks[0].resultSeconds=.3f;
            m.combatProfile.attacks[0].leftWeight=0; m.combatProfile.attacks[0].centreWeight=0; m.combatProfile.attacks[0].rightWeight=1;
            Check(old.bossHealth==400 && old.parts.First(p=>p.part==BossPart.Head).multiplier==2 && old.attacks[0].damage==25,"Existing battle rules remain isolated from asset edits");
            BossBattle New() => new BossBattle(m.BuildRules(s.playerBattle),1,s.attackSpells.BuildCatalog());
            var b=New(); b.Add(HandSign.Rock); b.Attack(BossPart.Head);
            Check(b.MaximumBossHealth==777 && b.LastDamage==48 && b.BossHealth==729,"Monster HP and head multiplier drive damage");
            b.Tick(10,DodgeDirection.Centre);
            Check(b.Phase==BattlePhase.BossResult,"Head can interrupt through data");
            b=New(); b.Add(HandSign.Rock); b.Attack(BossPart.Hand); b.Tick(10,DodgeDirection.Centre);
            Check(b.Phase==BattlePhase.BossTell,"Hand interruption can be disabled through data");
            Check(b.Remaining==.4f && b.DodgeAngle==28 && b.BossDirection==DodgeDirection.Right,"Attack timing, angle and direction weights drive tell");
            b.Tick(.4f,DodgeDirection.Right);
            Check(b.PlayerHealth==93 && b.Remaining==.3f,"Attack damage and result time come from selected pattern");
            m.combatProfile.attacks=new[]{new MonsterAttackRule{name="Second pattern",damage=13,tellSeconds=.8f,dodgeAngle=40}};
            b=New(); b.Add(HandSign.Rock); b.Attack(BossPart.Miss); b.Tick(10,DodgeDirection.Centre);
            Check(b.AttackName=="Second pattern" && b.Remaining==.8f && b.DodgeAngle==40,"Replacing attack pattern requires no controller edit");
            m.combatProfile.parts.First(p=>p.part==BossPart.Body).multiplier=0;
            b=New(); b.Add(HandSign.Rock); b.Attack(BossPart.Body);
            Check(b.LastDamage==0 && b.BossHealth==777,"Zero part multiplier grants immunity");
            m.combatProfile.surfaces[0].rendererPath="missing";
            Check(m.ValidationErrors().Any(),"Invalid renderer binding is rejected");
            bool blocked=false; try {m.BuildRules(s.playerBattle);} catch(InvalidOperationException){blocked=true;}
            Check(blocked,"Invalid monster cannot start a battle");
            Check(!s.testBoss.ValidationErrors().Any() && s.testBoss.combatProfile.health==400,"Tests preserve authored monster asset");
            return new {passed=checks.Count,checks};
        }
        finally {Object.DestroyImmediate(m.combatProfile);if(m.huntProfile)Object.DestroyImmediate(m.huntProfile);Object.DestroyImmediate(m);}
    }
    public static async Task<object> Runtime()
    {
        var checks=new List<string>();
        void Check(bool value,string label) { if(!value) throw new Exception(label); checks.Add(label); }
        var app=Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.ReturnToOpening(); await Task.Delay(100);
        var original=app.settings.testBoss;
        var m=original.CreateRuntimeCopy();
        try
        {
            m.displayName="Data test boss"; m.combatProfile.health=888; m.combatProfile.height=2; m.combatProfile.spawnDistance=4; m.combatProfile.movement.enabled=false;
            m.combatProfile.headHeightFraction=0;
            app.settings.testBoss=m;
            app.Boss.SendMessage("OnApplicationFocus",true);
            var cameraPosition=app.Boss.Camera.transform.position;
            app.Boss.Begin(); await Task.Delay(100);
            var view=Object.FindAnyObjectByType<BossMoleView>();
            Check(view.name==m.displayName && app.Boss.Battle.BossHealth==888,"Controller uses selected monster name and health");
            Check(Mathf.Abs(view.Bounds.size.y-2)<.05f,"Model height follows monster asset");
            Check(Mathf.Abs(Vector3.ProjectOnPlane(view.transform.position-cameraPosition,Vector3.up).magnitude-4)<.01f,"Placement distance follows monster asset");
            Check(Mathf.Abs(view.transform.position.y-(cameraPosition.y-m.combatProfile.cameraHeightOffset))<.01f,"Placement floor offset follows monster asset");
            var position=view.transform.position; var rotation=view.transform.rotation;
            await Task.Delay(150);
            Check(view.transform.position==position && view.transform.rotation==rotation,"Movement can be disabled in data");
            m.combatProfile.health=999; m.combatProfile.height=1; m.combatProfile.movement.enabled=true;
            Check(app.Boss.Battle.BossHealth==888 && Mathf.Abs(view.Bounds.size.y-2)<.05f,"Active model and battle retain start snapshot");
            app.Boss.Retry(); await Task.Delay(100);
            view=Object.FindAnyObjectByType<BossMoleView>();
            Check(app.Boss.Battle.BossHealth==999 && view.Bounds.size.y<1.1f,"Retry recreates model and rules from updated asset");
            position=view.transform.position; await Task.Delay(150);
            Check(Vector3.Distance(position,view.transform.position)>.001f,"Retry applies changed movement settings");
            return new {passed=checks.Count,checks};
        }
        finally {app.Boss.Exit(); app.settings.testBoss=original; m.ReleaseRuntimeCopy();}
    }
}
