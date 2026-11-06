using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
public static class VerifyHuntPresentation
{
 public static object Migrate()
 {
  int migrated=0;var paths=AssetDatabase.FindAssets("t:MonsterHuntProfile").Select(AssetDatabase.GUIDToAssetPath).ToList();
  foreach(var path in paths)
  {
   var legacy=Regex.Match(File.ReadAllText(path),@"(?m)^\s*moleVisualDiameter:\s*([0-9.eE+-]+)");
   if(!legacy.Success)continue;
   var profile=AssetDatabase.LoadAssetAtPath<MonsterHuntProfile>(path);
   profile.settings.contactShadowDiameter=float.Parse(legacy.Groups[1].Value,CultureInfo.InvariantCulture)*1.2f;
   EditorUtility.SetDirty(profile);migrated++;
  }
  AssetDatabase.SaveAssets();paths.Add("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");AssetDatabase.ForceReserializeAssets(paths);
  return new{migrated};
 }
 public static object Runtime()
 {
  var app=Object.FindAnyObjectByType<PrototypeBootstrap>();if(!Application.isPlaying||!app)throw new Exception("Play required");
  var target=app.settings.huntTarget.CreateRuntimeCopy();var owned=new List<GameObject>();
  var checks=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add(text);}
  float originalVolume=app.settings.lureCueVolume;var originalListener=app.audioOutput.Listener;
  string audioLog=null;
  void Log(string message,string trace,LogType kind){if(message.StartsWith("[Audio] one-shot:"))audioLog=message;}
  Application.logMessageReceived+=Log;
  try
  {
   app.ReturnToOpening();app.BeginScanning();app.Restart();app.StartRound();app.Round.Tick(app.settings.confirmationSeconds+.01f);
   float priorScale=0;
   foreach(float diameter in new[]{.168f,.336f})
   {
    var root=new GameObject("Hunt presentation verification");owned.Add(root);var view=root.AddComponent<PrototypeBoardView>();
    foreach(var f in typeof(PrototypeBoardView).GetFields())if(f.FieldType==typeof(Material))f.SetValue(view,f.GetValue(app.boardView));
    view.burrowPrefab=app.boardView.burrowPrefab;view.trapPrefab=app.boardView.trapPrefab;
    target.hunt.contactShadowDiameter=diameter;view.ConfigureTarget(target);view.Initialize(app.Grid,false,target.hunt.contactShadowDiameter);
    view.SetHoles(app.Simulation.Navigation.Holes,0,.1f);view.Present(app.Simulation,true,app.settings.obstacleRadius,1);
    var model=(GameObject)typeof(PrototypeBoardView).GetField("surface",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
    var shadow=root.transform.Find("Contact shadow").GetComponent<MeshFilter>().sharedMesh;
    Check(Mathf.Abs(shadow.bounds.size.x-diameter)<.0001f,"Shadow mesh uses actual authored diameter: "+diameter);
    if(priorScale>0)Check(Mathf.Abs(model.transform.localScale.x-priorScale)<.0001f,"Changing shadow diameter does not resize model");priorScale=model.transform.localScale.x;
    var holders=root.GetComponentsInChildren<Transform>().Where(t=>t.name=="Preinstalled wooden trap").ToArray();var holder=holders.Last();
    Check(Mathf.Abs(holder.localScale.x-1/.75f)<.0001f && holder.GetChild(0).localPosition==new Vector3(.12f,0,.12f),"Legacy trap defaults preserved");
    view.trapPresentation.referenceBurrowDiameter=1.5f;view.trapPresentation.localOffset=new Vector3(.2f,.03f,-.1f);view.trapPresentation.eulerOffset=new Vector3(10,40,20);
    view.SetHoles(app.Simulation.Navigation.Holes,0,.1f);
    holder=root.GetComponentsInChildren<Transform>().Last(t=>t.name=="Preinstalled wooden trap");
    Check(Mathf.Abs(holder.localScale.x-1/1.5f)<.0001f && holder.GetChild(0).localPosition==view.trapPresentation.localOffset,"Authored trap size and position reach model");
    var expected=Quaternion.LookRotation(-root.transform.forward)*Quaternion.Euler(view.trapPresentation.eulerOffset);
    Check(Quaternion.Angle(holder.rotation,expected)<.001f,"Authored trap rotation reaches holder");
   }
   var listener=new GameObject("Lure volume listener");owned.Add(listener);listener.transform.position=app.Frame.ToWorld(app.Simulation.Motion.Position,0);app.audioOutput.Listener=listener.transform;
   foreach(float volume in new[]{0f,.8f})
   {
    app.settings.lureCueVolume=volume;typeof(HuntSimulation).GetProperty("LureCount").SetValue(app.Simulation,app.Simulation.LureCount+1);
    audioLog=null;app.audioOutput.PresentCues(app.Round,app.Frame);
    Check(audioLog!=null && audioLog.EndsWith("volume "+volume.ToString("F2")),"Lure cue reaches playback with authored volume: "+volume);
   }
   var invalid=new TrapPresentationSettings{referenceBurrowDiameter=0};bool rejected=false;try{invalid.Validate();}catch(ArgumentException){rejected=true;}Check(rejected,"Invalid trap reference diameter rejected");
   return new{passed=checks.Count,checks};
  }
  finally{Application.logMessageReceived-=Log;app.settings.lureCueVolume=originalVolume;app.audioOutput.Listener=originalListener;app.audioOutput.PauseOutputs();foreach(var go in owned)Object.DestroyImmediate(go);target.ReleaseRuntimeCopy();app.ReturnToOpening();}
 }
}
