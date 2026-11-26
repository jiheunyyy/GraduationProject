using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySensorOutput
{
    public static Task<object> Loop() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            var host = scope.Own(new GameObject("Sensor loop verification"));
            var audio = host.AddComponent<AudioOutput>();
            audio.Initialize(app.settings);
            audio.Listener = app.desktopInput.playerCamera.transform;

            var rules = SensorRules.Default;
            var field = new SensorField(rules);
            var events = new RoundEventLog();
            var sensor = field.Add(Vector2.zero, Vector2.zero);
            field.DetectInitialPresence(sensor, 0, events);
            audio.PresentSensors(app.Frame, field, true);
            var source = audio.SensorSource(sensor.Id);
            Check(source && source.isPlaying && source.loop, "Inside must start looping");
            Check(source.clip == app.settings.sensorClip, "Wrong sensor sound");
            // Seek near the clip end and allow it to wrap; repeated presentation must not restart it.
            source.time = Mathf.Max(0, source.clip.length - .15f);
            await Task.Delay(350);
            audio.PresentSensors(app.Frame, field, true);
            Check(source.isPlaying && source.time < source.clip.length - .1f, "Clip did not loop past its end");
            Check(field.Detections == 1, "Loop added detections");
            sensor.Sync(new Vector2((rules.EnterRadius + rules.ExitRadius) * .5f, 0));
            audio.PresentSensors(app.Frame, field, true);
            Check(source.isPlaying, "Boundary hysteresis was lost");
            sensor.Sync(new Vector2(rules.ExitRadius + .1f, 0));
            audio.PresentSensors(app.Frame, field, true);
            Check(!source.isPlaying, "Leaving must stop immediately");
            sensor.Sync(Vector2.zero);
            audio.PresentSensors(app.Frame, field, true);
            Check(source.isPlaying, "Reentry must restart");
            audio.PresentSensors(app.Frame, field, false);
            Check(!source.isPlaying, "Pause/tracking gate did not stop");
            audio.PresentSensors(app.Frame, field, true);
            Check(source.isPlaying, "Resume did not restart");
            var other = field.Add(new Vector2(rules.EnterRadius * .5f, 0), Vector2.zero);
            audio.PresentSensors(app.Frame, field, true);
            var otherSource = audio.SensorSource(other.Id);
            Check(
                otherSource && otherSource.isPlaying && otherSource != source,
                "Overlapping sensors need independent loops"
            );
            Check(
                Vector3.Distance(source.transform.position, app.Frame.ToWorld(sensor.Position, .05f)) < .001f,
                "Sound moved away from sensor"
            );
            field.Remove(sensor.Id);
            audio.PresentSensors(app.Frame, field, true);
            Check(
                !source.isPlaying && audio.SensorSource(sensor.Id) == null && otherSource.isPlaying,
                "Removal stopped wrong source"
            );
            audio.PauseOutputs();
            Check(!otherSource.isPlaying, "PauseOutputs leaked loop");
            audio.PresentSensors(app.Frame, field, true);
            audio.Silence();
            Check(!otherSource.isPlaying && audio.SensorSource(other.Id) == null, "Restart leaked loop");
            audio.PresentSensors(app.Frame, field, true);
            var finalSource = audio.SensorSource(other.Id);
            audio.enabled = false;
            Check(!finalSource.isPlaying, "Disable leaked loop");
            return new
            {
                loopWrap = true,
                exit = true,
                reentry = true,
                pauseResume = true,
                independentSensors = true,
                removal = true,
                restart = true,
                disable = true,
                noExtraDetections = true,
            };
        });

    public static object Blink() =>
        VerificationScope.Run(scope =>
        {
            var app = scope.App;
            var host = scope.Own(new GameObject("Sensor blink verification"));
            var view = host.AddComponent<DetectionSensorView>();
            view.Initialize(app.boardView, null);

            var rules = SensorRules.Default;
            var field = new SensorField(rules);
            var sensor = field.Add(Vector2.zero, Vector2.zero);
            // No entry timestamp: occupancy restored after a pause must still blink.
            view.Present(field, 5.05f);
            var line = host.GetComponentInChildren<LineRenderer>();
            var yellow = line.sharedMaterial;
            view.Present(field, 5.15f);
            var blue = line.sharedMaterial;
            if (yellow == blue)
                throw new Exception("Occupied sensor did not alternate after 0.6 seconds");
            view.Present(field, 20.05f);
            if (line.sharedMaterial != yellow)
                throw new Exception("Blink stopped during occupancy");
            sensor.Sync(new Vector2(rules.ExitRadius + .1f, 0));
            view.Present(field, 20.05f);
            if (line.sharedMaterial != blue)
                throw new Exception("Exit did not restore blue");
            sensor.Sync(Vector2.zero);
            view.Present(field, 20.05f);
            if (line.sharedMaterial != yellow)
                throw new Exception("Reentry did not restore blink");
            if (field.Detections != 0)
                throw new Exception("Presentation changed detection count");
            return new
            {
                continuousBlink = true,
                exitBlue = true,
                reentry = true,
                resync = true,
                noExtraDetections = true,
            };
        });

    static void Check(bool value, string message)
    {
        if (!value)
            throw new Exception(message);
    }

    public static async Task<object> Runtime() => new { loop = await Loop(), blink = Blink() };
}
