using System;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;
public static class VerifySensorBlink
{
    public static object Run()
    {
        var app=UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        var host=new GameObject("Sensor blink verification");
        var view=host.AddComponent<DetectionSensorView>(); view.Initialize(app.boardView,null);
        try {
            var field=new SensorField(SensorRules.Default);
            var sensor=field.Add(Vector2.zero,Vector2.zero);
            // No entry timestamp: occupancy restored after a pause must still blink.
            view.Present(field,5.05f,0);
            var line=host.GetComponentInChildren<LineRenderer>(); var yellow=line.sharedMaterial;
            view.Present(field,5.15f,0); var blue=line.sharedMaterial;
            if(yellow==blue) throw new Exception("Occupied sensor did not alternate after 0.6 seconds");
            view.Present(field,20.05f,0);
            if(line.sharedMaterial!=yellow) throw new Exception("Blink stopped during occupancy");
            sensor.Sync(new Vector2(1.3f,0)); view.Present(field,20.05f,0);
            if(line.sharedMaterial!=blue) throw new Exception("Exit did not restore blue");
            sensor.Sync(Vector2.zero); view.Present(field,20.05f,0);
            if(line.sharedMaterial!=yellow) throw new Exception("Reentry did not restore blink");
            if(field.Detections!=0) throw new Exception("Presentation changed detection count");
            return new {continuousBlink=true,exitBlue=true,reentry=true,resync=true,noExtraDetections=true};
        } finally { UnityEngine.Object.DestroyImmediate(host); }
    }
}
