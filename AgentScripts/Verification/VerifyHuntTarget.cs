using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class VerifyHuntTarget
{
    public static object Core()
    {
        var original=AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
        var settings=Object.Instantiate(original);var target=original.huntTarget.CreateRuntimeCopy();
        try
        {
            settings.huntTarget=target;target.hunt.normalSpeed=.27f;target.hunt.fullBreathSeconds=60;target.hunt.stompRange=1.1f;
            target.hunt.emergenceSeconds=1.2f;target.hunt.recoveredBreath=.8f;
            var rules=settings.CreateHuntRules(4);var round=settings.CreateRoundRules();
            if(rules.Speed!=.27f||rules.BreathSeconds!=60||rules.StompRange!=1.1f||round.Emergence!=1.2f||round.RestoredBreath!=.8f)throw new Exception("Target settings did not reach gameplay rules");
            if(original.huntTarget==original.testBoss || original.huntTarget.prefab==original.testBoss.prefab)throw new Exception("Hunt and boss configuration are not independently selected");
            target.hunt.normalSpeed=.5f;if(rules.Speed!=.27f)throw new Exception("Active rules changed after data edit");
            return new{passed=3};
        }
        finally{Object.DestroyImmediate(settings);Object.DestroyImmediate(target.combatProfile);Object.DestroyImmediate(target.huntProfile);Object.DestroyImmediate(target);}
    }
    public static async Task<object> Runtime()
    {
        var app=Object.FindAnyObjectByType<PrototypeBootstrap>();app.ReturnToOpening();app.hud.PhonePreview=true;app.BeginScanning();app.Restart();
        if(!app.StartRound())throw new Exception("Round did not start");
        int frame=Time.frameCount; await Task.Delay(100);if(Time.frameCount<=frame)throw new Exception("Frames not advancing");
        if(app.boardView.molePrefab!=app.settings.huntTarget.prefab)throw new Exception("Scene model did not use hunt target");
        System.IO.Directory.CreateDirectory("Temp/HuntTarget");
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        app.Sensors.FreezeGame=true;
        ScreenCapture.CaptureScreenshot("Temp/HuntTarget/confirmation.png");await Task.Delay(200);
        var target=app.settings.huntTarget.CreateRuntimeCopy();var prefab=GameObject.CreatePrimitive(PrimitiveType.Cube);prefab.name="Alternative target";
        var owner=new GameObject("Alternative target test");
        try
        {
            target.prefab=prefab;target.hunt.clipToBurrow=false;target.hunt.modelReferenceDiameter=1;
            target.hunt.modelScaleMultiplier=2;target.hunt.surfaceHeight=.3f;target.hunt.emergenceStretch=Vector3.zero;
            var view=owner.AddComponent<PrototypeBoardView>();
            foreach(var field in typeof(PrototypeBoardView).GetFields()) if(field.FieldType==typeof(Material))field.SetValue(view,field.GetValue(app.boardView));
            view.ConfigureTarget(target);view.Initialize(app.Grid,false,target.hunt.contactShadowDiameter);
            view.SetHoles(app.Simulation.Navigation.Holes,0,.1f);
            view.Present(app.Simulation,true,app.settings.obstacleRadius,1,true,false,RoundPhase.Confirming);
            var model=(GameObject)typeof(PrototypeBoardView).GetField("surface",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
            if(!model.name.StartsWith("Alternative target")||model.GetComponent<BurrowCharacterMotion>())throw new Exception("Alternative model not used");
            if(Mathf.Abs(model.transform.localScale.x-.4f)>.001f||Mathf.Abs(model.transform.localPosition.y-.12f)>.001f)throw new Exception("Non-mole model ignores scale or emergence offset");
            view.Present(app.Simulation,true,app.settings.obstacleRadius,0);
            if(model.activeSelf)throw new Exception("Alternative target did not hide underground");
            return new{passed=5,capture="Temp/HuntTarget/confirmation.png"};
        }
        finally{Object.Destroy(owner);Object.Destroy(prefab);target.ReleaseRuntimeCopy();app.Sensors.FreezeGame=false;app.ReturnToOpening();}
    }
}
