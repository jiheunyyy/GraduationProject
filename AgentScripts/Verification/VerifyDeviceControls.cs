using MoleHunt.Prototype.Editor;
using System;
using System.Reflection;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;
public static class VerifyDeviceControls
{
    public static async Task<object> Run()
    {
        using var scope = VerificationScope.Runtime();
        var app=UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        app.BeginScanning(); app.Restart(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds+.01f);
        app.hud.PhonePreview=true; app.Sensors.FreezeGame=false;
        var point=app.Simulation.Motion.Position;
        app.Inputs.Submit(new PrototypeInput(PrototypeInputKind.SensorRequested,PrototypeInputSource.PhoneButton,point,app.desktopInput.Pose,Time.realtimeSinceStartupAsDouble));
        await Task.Delay(150);
        if(app.Round.Detection.Count!=1 || app.Round.Detection.Detections!=1) throw new Exception("Initial nearby sensor did not detect exactly once");
        if(!app.audioOutput.SensorSource(app.Round.Detection.Sensors[0].Id) || !app.audioOutput.SensorSource(app.Round.Detection.Sensors[0].Id).isPlaying) throw new Exception("Sensor sound not played");
        int id=app.Round.Detection.Sensors[0].Id;
        var before=app.Round.Detection.Detections;
        app.Round.ResyncTrackers(); app.Round.Tick(0);
        if(app.Round.Detection.Detections!=before) throw new Exception("Duplicate presence detection");
        UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        await Task.Delay(250);
        typeof(PrototypeHud).GetProperty("Releasing").SetValue(app.hud,true);
        var cameraPosition = new Vector3(point.x, 1.2f, point.y - .8f);
        var rotation = Quaternion.LookRotation(new Vector3(point.x, 0, point.y) - cameraPosition);
        app.desktopInput.playerCamera.transform.SetPositionAndRotation(app.Frame.ToWorld(cameraPosition), app.Frame.Rotation * rotation);
        foreach(var axis in new[]{"pitch","yaw"}) typeof(MoleHunt.Prototype.DesktopInputAdapter).GetField(axis,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(app.desktopInput,axis=="pitch" ? rotation.eulerAngles.x : rotation.eulerAngles.y);
        if(PrototypeHud.FindReleaseTarget(app,out bool isSensor,out string label)!=id || !isSensor) throw new Exception("Crosshair did not select installed sensor");
        var savedRotation=app.desktopInput.playerCamera.transform.rotation;
        app.desktopInput.playerCamera.transform.rotation=Quaternion.LookRotation(Vector3.up);
        if(PrototypeHud.FindReleaseTarget(app,out _,out _)!=-1) throw new Exception("Sky aim selected a tool");
        app.desktopInput.playerCamera.transform.rotation=savedRotation;
        float pausedTime=app.Simulation.Elapsed;
        await Task.Delay(200);
        if(!app.GameplayPaused || app.Simulation.Elapsed!=pausedTime) throw new Exception("Release menu did not pause movement");
        await VerificationScope.Capture("Builds/Reviews/release-crosshair.png");
        if(!app.ReleaseSensor(id)) throw new Exception("Release rejected");
        await Task.Delay(150);
        if(app.Round.Detection.Count!=0 || app.SensorView.Count!=0) throw new Exception("Release did not remove sensor and marker");
        typeof(PrototypeHud).GetProperty("Releasing").SetValue(app.hud,false);
        await Task.Delay(150);
        await VerificationScope.Capture("Builds/Reviews/play-controls-fixed.png");
        return new {initialDetection=true,sensorAudio=true,noDuplicate=true,release=true};
    }
}
