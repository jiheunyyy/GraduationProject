using System;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;
public static class VerifySensorLoop
{
    static void Check(bool value,string message) { if(!value) throw new Exception(message); }
    public static async Task<object> Run()
    {
        var app=UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        var host=new GameObject("Sensor loop verification");
        var audio=host.AddComponent<PrototypeAudioOutput>(); audio.Initialize(app.settings);
        audio.Listener=app.desktopInput.playerCamera.transform;
        try {
            var field=new SensorField(SensorRules.Default); var events=new RoundEventLog();
            var sensor=field.Add(Vector2.zero,Vector2.zero); field.DetectInitialPresence(sensor,0,events);
            audio.PresentSensors(app.Frame,field,true);
            var source=audio.SensorSource(sensor.Id);
            Check(source && source.isPlaying && source.loop,"Inside must start looping");
            Check(source.clip==app.settings.sensorClip,"Wrong sensor sound");
            // Seek near the clip end and allow it to wrap; repeated presentation must not restart it.
            source.time=Mathf.Max(0,source.clip.length-.15f);
            await Task.Delay(350);
            audio.PresentSensors(app.Frame,field,true);
            Check(source.isPlaying && source.time<source.clip.length-.1f,"Clip did not loop past its end");
            Check(field.Detections==1,"Loop added detections");
            sensor.Sync(new Vector2(1.1f,0)); audio.PresentSensors(app.Frame,field,true);
            Check(source.isPlaying,"Boundary hysteresis was lost");
            sensor.Sync(new Vector2(1.3f,0)); audio.PresentSensors(app.Frame,field,true);
            Check(!source.isPlaying,"Leaving must stop immediately");
            sensor.Sync(Vector2.zero); audio.PresentSensors(app.Frame,field,true);
            Check(source.isPlaying,"Reentry must restart");
            audio.PresentSensors(app.Frame,field,false); Check(!source.isPlaying,"Pause/tracking gate did not stop");
            audio.PresentSensors(app.Frame,field,true); Check(source.isPlaying,"Resume did not restart");
            var other=field.Add(new Vector2(.4f,0),Vector2.zero); audio.PresentSensors(app.Frame,field,true);
            var otherSource=audio.SensorSource(other.Id);
            Check(otherSource && otherSource.isPlaying && otherSource!=source,"Overlapping sensors need independent loops");
            Check(Vector3.Distance(source.transform.position,app.Frame.ToWorld(sensor.Position,.05f))<.001f,"Sound moved away from sensor");
            field.Remove(sensor.Id); audio.PresentSensors(app.Frame,field,true);
            Check(!source.isPlaying && audio.SensorSource(sensor.Id)==null && otherSource.isPlaying,"Removal stopped wrong source");
            audio.PauseOutputs(); Check(!otherSource.isPlaying,"PauseOutputs leaked loop");
            audio.PresentSensors(app.Frame,field,true);
            audio.Silence(); Check(!otherSource.isPlaying && audio.SensorSource(other.Id)==null,"Restart leaked loop");
            audio.PresentSensors(app.Frame,field,true);
            var finalSource=audio.SensorSource(other.Id); audio.enabled=false;
            Check(!finalSource.isPlaying,"Disable leaked loop");
            return new {loopWrap=true,exit=true,reentry=true,pauseResume=true,independentSensors=true,removal=true,restart=true,disable=true,noExtraDetections=true};
        } finally { UnityEngine.Object.Destroy(host); }
    }
}
