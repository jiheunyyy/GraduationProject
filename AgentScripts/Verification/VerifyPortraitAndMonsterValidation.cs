using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using Object=UnityEngine.Object;
public static class VerifyPortraitAndMonsterValidation
{
 public static object Run()
 {
  var checks=new List<string>();void Check(bool ok,string label){if(!ok)throw new Exception(label);checks.Add(label);}
  var settings=AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
  var monster=settings.testBoss.CreateRuntimeCopy();var profile=monster.combatProfile;
  var previous=MolePortrait.Instance;var prefab=GameObject.CreatePrimitive(PrimitiveType.Cube);prefab.transform.localScale=new Vector3(2,3,4);
  var anchor=new GameObject("Face");anchor.transform.SetParent(prefab.transform,false);anchor.transform.localPosition=Vector3.up;
  var owner=new GameObject("Portrait verification");var portrait=owner.AddComponent<MolePortrait>();
  const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
  try
  {
   var framing=new MonsterPortraitSettings{customFraming=true,anchorPath="Face",localOffset=new Vector3(.1f,.2f,0),halfHeight=.25f,distance=6,cameraEuler=new Vector3(10,150,0)};
   portrait.Initialize(prefab,framing);portrait.Use();
   var model=(Transform)typeof(MolePortrait).GetField("model",flags).GetValue(portrait);
   var camera=(Camera)typeof(MolePortrait).GetField("portraitCamera",flags).GetValue(portrait);
   void Tick()=>typeof(MolePortrait).GetMethod("LateUpdate",flags).Invoke(portrait,null);
   Tick();Check(model.localScale==prefab.transform.localScale,"Original nonuniform scale preserved");
   var point=model.Find("Face").TransformPoint(framing.localOffset);
   Check(Vector3.Distance(camera.WorldToViewportPoint(point),new Vector3(.5f,.5f,6))<.002f,"Face anchor and offset centred at authored distance");
   Check(camera.orthographicSize==.25f && portrait.DisplaySpread==1,"Face framing uses authored size without UI enlargement");
   Check(Quaternion.Angle(camera.transform.rotation,Quaternion.Euler(framing.cameraEuler))<.01f,"Authored camera angle applied");
   model.Find("Face").localPosition+=Vector3.up;Tick();point=model.Find("Face").TransformPoint(framing.localOffset);
   Check(Mathf.Abs(camera.WorldToViewportPoint(point).y-.5f)<.001f,"Moving head anchor tracked");
   framing.halfHeight=99;Tick();Check(camera.orthographicSize==.25f,"Portrait snapshots settings");
   portrait.Calm=true;portrait.Still=true;Tick();Check(model.localScale==prefab.transform.localScale,"Frozen portrait keeps original scale");
   bool bad=false;try{new MonsterPortraitSettings{customFraming=true,anchorPath="Missing"}.Validate(prefab);}catch(ArgumentException){bad=true;}Check(bad,"Invalid face anchor rejected");
   Check(!profile.ValidationErrors().Any(),"Existing boss remains valid");
   var motion=profile.movement;profile.movement=null;Check(profile.ValidationErrors().Any(x=>x.Contains("movement")),"Missing movement rejected");profile.movement=motion;
   var left=motion.leftArmPath;motion.leftArmPath="Missing/Arm";Check(profile.ValidationErrors().Any(x=>x.Contains("leftArmPath")),"Invalid left arm rejected");motion.leftArmPath=left;
   var right=motion.rightArmPath;motion.rightArmPath="Missing/Arm";Check(profile.ValidationErrors().Any(x=>x.Contains("rightArmPath")),"Invalid right arm rejected");motion.rightArmPath=right;
   var animation=motion.animation;motion.animation=(MonsterModelAnimation)999;Check(profile.ValidationErrors().Any(x=>x.Contains("animation")),"Invalid animation rejected");motion.animation=animation;
   motion.leftArmPath="";motion.rightArmPath="";Check(!profile.ValidationErrors().Any(),"Optional arm paths allowed");motion.leftArmPath=left;motion.rightArmPath=right;
   foreach(var field in new[]{"weight","dodgeAngle","leftWeight","centreWeight","rightWeight"})
   foreach(var value in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity})
   {
    var info=typeof(MonsterAttackRule).GetField(field);var original=info.GetValue(profile.attacks[0]);info.SetValue(profile.attacks[0],value);
    Check(profile.ValidationErrors().Any(x=>x.Contains(field)),field+" rejects "+value);info.SetValue(profile.attacks[0],original);
   }
   var attack=profile.attacks[0];attack.leftWeight=attack.centreWeight=attack.rightWeight=float.MaxValue;
   Check(!profile.ValidationErrors().Any(),"Large finite direction weights allowed");
   var directions=new HashSet<DodgeDirection>();for(int seed=0;seed<30;seed++){var battle=new BossBattle(monster.BuildRules(settings.playerBattle),seed,settings.attackSpells.BuildCatalog());battle.Add(HandSign.Rock);battle.Attack(BossPart.Miss);battle.Tick(10,DodgeDirection.Centre);directions.Add(battle.BossDirection);}
   Check(directions.Count==3,"Large direction weight sum does not overflow into fixed direction");
   return new{passed=checks.Count,checks};
  }
  finally {Object.DestroyImmediate(owner);Object.DestroyImmediate(prefab);typeof(MolePortrait).GetProperty("Instance").SetValue(null,previous);Object.DestroyImmediate(monster.combatProfile);if(monster.huntProfile)Object.DestroyImmediate(monster.huntProfile);Object.DestroyImmediate(monster);}
 }
 public static object Runtime()
 {
  var app=Object.FindAnyObjectByType<PrototypeBootstrap>();app.ReturnToOpening();var original=app.settings.testBoss;var monster=original.CreateRuntimeCopy();int passed=0;
  try {
   app.settings.testBoss=monster;
   foreach(var invalid in new[]{0,1,2}) {
    var motion=monster.combatProfile.movement;var angle=monster.combatProfile.attacks[0].dodgeAngle;
    if(invalid==0)monster.combatProfile.movement=null;
    if(invalid==1)monster.combatProfile.movement.leftArmPath="Missing";
    if(invalid==2)monster.combatProfile.attacks[0].dodgeAngle=float.NaN;
    bool blocked=false;try{app.Boss.Begin();}catch(InvalidOperationException e){blocked=e.Message.Contains(monster.displayName);}
    if(!blocked||app.Boss.Active||!app.Opening)throw new Exception("Invalid battle changed app state: "+invalid);passed++;
    monster.combatProfile.movement=motion;monster.combatProfile.movement.leftArmPath=original.combatProfile.movement.leftArmPath;monster.combatProfile.attacks[0].dodgeAngle=angle;
   }
   app.Boss.Begin();if(!app.Boss.Active)throw new Exception("Valid begin failed");passed++;
   app.Boss.Retry();if(!app.Boss.Active)throw new Exception("Retry failed");passed++;
   app.Boss.Exit();if(!app.Opening||app.Boss.Active)throw new Exception("Exit failed");passed++;
   return new{passed};
  } finally {if(app.Boss.Active)app.Boss.Exit();app.settings.testBoss=original;monster.ReleaseRuntimeCopy();app.ReturnToOpening();}
 }
 public static object Serialize()
 {
  var paths=AssetDatabase.FindAssets("t:MonsterDefinition").Select(AssetDatabase.GUIDToAssetPath).ToArray();AssetDatabase.ForceReserializeAssets(paths);return new{serialized=paths.Length};
 }
}
