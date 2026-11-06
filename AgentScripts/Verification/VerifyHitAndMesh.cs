using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using Object=UnityEngine.Object;
public static class VerifyHitAndMesh
{
 public static object Run()
 {
  var settings=AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
  var monster=settings.testBoss.CreateRuntimeCopy();var owned=new List<Object>();var checks=new List<string>();
  void Check(bool ok,string label){if(!ok)throw new Exception(label);checks.Add(label);}
  try {
   var body=monster.combatProfile.parts.First(p=>p.part==BossPart.Body);
   BossBattle New()=>new BossBattle(monster.BuildRules(settings.playerBattle),1,settings.attackSpells.BuildCatalog());
   foreach(float multiplier in new[]{0f,.001f,1f}) {
    body.multiplier=multiplier;body.interruptsAttack=true;var battle=New();battle.Add(HandSign.Rock);battle.Attack(BossPart.Body);
    Check(battle.LastHitPart==BossPart.Body && BattleHud.AttackResultText(battle)==battle.LastDamage+" 피해","Hit display for multiplier "+multiplier);
    battle.Tick(10,DodgeDirection.Centre);Check(battle.Interrupted&&battle.Phase==BattlePhase.BossResult,"Hit interrupts at multiplier "+multiplier);
   }
   var miss=New();miss.Add(HandSign.Rock);miss.Attack(BossPart.Miss);
   Check(miss.LastHitPart==BossPart.Miss && BattleHud.AttackResultText(miss)=="MISS" && !miss.Interrupted,"Miss remains distinct and does not interrupt");
   var saved=miss.LastHitPart;Check(!miss.Attack(BossPart.Head)&&miss.LastHitPart==saved,"Rejected attack preserves previous hit");
   foreach(bool skinned in new[]{false,true}) {
    var root=new GameObject("Mesh validation model");owned.Add(root);var child=new GameObject("HitSurface");child.transform.SetParent(root.transform,false);
    MeshFilter filter=null;SkinnedMeshRenderer skin=null;
    if(skinned)skin=child.AddComponent<SkinnedMeshRenderer>();else{child.AddComponent<MeshRenderer>();filter=child.AddComponent<MeshFilter>();}
    void Set(Mesh mesh){if(skin)skin.sharedMesh=mesh;else filter.sharedMesh=mesh;}
    var profile=monster.combatProfile;profile.prefab=root;profile.movement=new MonsterMotion{animation=MonsterModelAnimation.Procedural};profile.surfaces=new[]{new MonsterSurface{rendererPath="HitSurface",part=BossPart.Body}};
    foreach(string kind in new[]{"missing","empty","verticesOnly","triangles"}) {
     Mesh mesh=null;
     if(kind!="missing"){mesh=new Mesh();owned.Add(mesh);if(kind!="empty")mesh.vertices=new[]{Vector3.zero,Vector3.up,Vector3.right};if(kind=="triangles")mesh.triangles=new[]{0,1,2};}Set(mesh);
     var errors=profile.ValidationErrors().ToArray();bool valid=kind=="triangles";
     Check(valid ? errors.Length==0 : errors.Any(e=>e.Contains("HitSurface")),(skinned?"Skinned":"Static")+" mesh "+kind);
     bool blocked=false;try{monster.BuildRules(settings.playerBattle);}catch(InvalidOperationException e){blocked=e.Message.Contains(monster.displayName)&&e.Message.Contains("HitSurface");}
     Check(blocked!=valid,"BuildRules validation "+skinned+" "+kind);
    }
   }
   return new{passed=checks.Count,checks};
  } finally {foreach(var obj in owned)if(obj)Object.DestroyImmediate(obj);Object.DestroyImmediate(monster.combatProfile);if(monster.huntProfile)Object.DestroyImmediate(monster.huntProfile);Object.DestroyImmediate(monster);}
 }
 public static object Runtime()
 {
  var app=Object.FindAnyObjectByType<PrototypeBootstrap>();app.ReturnToOpening();var original=app.settings.testBoss;var monster=original.CreateRuntimeCopy();var root=new GameObject("Missing mesh model");var surface=new GameObject("HitSurface");surface.transform.SetParent(root.transform,false);surface.AddComponent<MeshRenderer>();surface.AddComponent<MeshFilter>();int passed=0;
  try {
   var p=monster.combatProfile;p.prefab=root;p.movement=new MonsterMotion{animation=MonsterModelAnimation.Procedural};p.surfaces=new[]{new MonsterSurface{rendererPath="HitSurface",part=BossPart.Body}};app.settings.testBoss=monster;
   bool blocked=false;try{app.Boss.Begin();}catch(InvalidOperationException e){blocked=e.Message.Contains("HitSurface");}
   if(!blocked||app.Boss.Active||!app.Opening)throw new Exception("Invalid mesh changed game state");passed++;
   app.settings.testBoss=original;app.Boss.Begin();if(!app.Boss.Active)throw new Exception("Valid start failed");passed++;
   app.Boss.Retry();if(!app.Boss.Active)throw new Exception("Valid retry failed");passed++;
   app.Boss.Exit();if(!app.Opening||app.Boss.Active)throw new Exception("Exit failed");passed++;
   return new{passed};
  } finally {if(app.Boss.Active)app.Boss.Exit();app.settings.testBoss=original;monster.ReleaseRuntimeCopy();Object.DestroyImmediate(root);app.ReturnToOpening();}
 }
}
