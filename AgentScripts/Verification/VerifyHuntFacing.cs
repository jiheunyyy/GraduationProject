using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using UnityEngine;
using Object=UnityEngine.Object;
public static class VerifyHuntFacing
{
 public static async Task<object> Runtime()
 {
  var app=Object.FindAnyObjectByType<PrototypeBootstrap>();if(!Application.isPlaying || !app)throw new Exception("Play mode required");
  const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var viewer=new GameObject("Facing verification viewer");var view=app.boardView;
  var creature=(HuntCreatureSettings)typeof(PrototypeBoardView).GetField("creature",flags).GetValue(view);var original=creature.modelEuler;
  var checks=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add(text);}
  try
  {
   app.ReturnToOpening();app.BeginScanning();app.Restart();app.StartRound();
   var model=(GameObject)typeof(PrototypeBoardView).GetField("surface",flags).GetValue(view);var pivot=model.transform.parent;
   var motion=model.GetComponent<BurrowCharacterMotion>();float speed=motion.bodyTurnSpeed;
   view.SetViewer(viewer.transform);
   foreach(var correction in new[]{Vector3.zero,new Vector3(15,90,10)})
   {
    creature.modelEuler=correction;pivot.localRotation=Quaternion.identity;
    await Task.Delay(40);viewer.transform.position=model.transform.position+Vector3.right*3+Vector3.up;
    int frame=Time.frameCount;var start=pivot.rotation;await Task.Delay(500);
    Check(Time.frameCount>frame+2 && model.activeInHierarchy,"Live surfaced model advances frames: "+correction);
    Check(Quaternion.Angle(start,pivot.rotation)>20,"Facing accumulates while board presenter stays active: "+correction);
    Check(Quaternion.Angle(model.transform.localRotation,Quaternion.Euler(correction))<.01f,"Model-axis correction remains intact: "+correction);
    var wanted=Quaternion.LookRotation(Vector3.ProjectOnPlane(viewer.transform.position-motion.head.position,Vector3.up));
    float before=Quaternion.Angle(pivot.rotation,wanted);await Task.Delay(400);
    wanted=Quaternion.LookRotation(Vector3.ProjectOnPlane(viewer.transform.position-motion.head.position,Vector3.up));
    Check(Quaternion.Angle(pivot.rotation,wanted)<before,"Body continues converging toward viewer: "+correction);
   }
   var location=model.transform.position;view.Present(app.Simulation,true,app.settings.obstacleRadius,0);
   Check(!model.activeSelf,"Going underground still hides model");
   view.Present(app.Simulation,true,app.settings.obstacleRadius,1);
   Check(model.activeSelf && Quaternion.Angle(model.transform.localRotation,Quaternion.Euler(creature.modelEuler))<.01f,"Re-emergence preserves model correction");
   view.SetHoles(app.Simulation.Navigation.Holes,app.Simulation.TrapHole,app.settings.otherHoleAvoidanceRadius);
   Check(Quaternion.Angle(pivot.localRotation,Quaternion.identity)<.01f,"New hole layout resets facing once");
   return new{passed=checks.Count,checks};
  }
  finally{creature.modelEuler=original;view.SetViewer(app.desktopInput.playerCamera.transform);app.ReturnToOpening();Object.DestroyImmediate(viewer);}
 }
}
