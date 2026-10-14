using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class ImpactVerification
    {
        static readonly List<string> checks = new List<string>();
        static void Check(bool value, string label)
        { if (!value) throw new Exception("FAILED: " + label); checks.Add(label); }
        static void Feed(ImpactDetector d, ref double t, float rms, int blocks)
        { for (int i = 0; i < blocks; i++) { d.MicrophoneSample(rms, t, .01f); t += .01; } }
        static ImpactDetector Warm(out double t, int count = 2)
        { var d = new ImpactDetector(new ImpactRules { RequiredImpacts = count }); t = 0; Feed(d, ref t, .001f, 120); return d; }
        static void Hit(ImpactDetector d, ref double t, float rms = .04f)
        { Feed(d, ref t, rms, 3); Feed(d, ref t, .001f, 15); }
        static void Tap(ImpactDetector d, double t, Vector3 axis)
        { d.MotionSample(axis, t, .01f); d.MotionSample(Vector3.zero, t + .02, .01f); }
        public static object Run()
        {
            checks.Clear(); double t; var d = Warm(out t);
            Check(d.MicrophoneEvents == 0, "ambient/warmup produces no event");
            Hit(d, ref t); Check(d.MicrophoneEvents == 0, "first stomp waits");
            Hit(d, ref t); Check(d.MicrophoneEvents == 1, "two impulses produce one stomp without motion");
            Hit(d, ref t); Check(d.MicrophoneEvents == 1, "third impulse starts new pair");
            Feed(d, ref t, .001f, 60); Hit(d, ref t);
            Check(d.MicrophoneEvents == 1, "expired pair does not count");
            d = Warm(out t, 1); Hit(d, ref t); Check(d.MicrophoneEvents == 1, "single impact mode");
            d = Warm(out t, 1); Feed(d, ref t, .08f, 80); Feed(d, ref t, .001f, 15);
            Check(d.MicrophoneEvents == 0, "sustained loud sound rejected");
            d = Warm(out t, 1); Hit(d, ref t, .006f); Check(d.MicrophoneEvents == 0, "weak sound without motion rejected");
            d = Warm(out t, 1); d.MotionSample(Vector3.up * .2f, t, .01f); Hit(d, ref t, .006f);
            Check(d.MicrophoneEvents == 1, "motion assists weak impulse");
            d = Warm(out t, 1); Feed(d, ref t, .006f, 3); d.MotionSample(Vector3.up * .2f, t, .01f); Feed(d, ref t, .001f, 15);
            Check(d.MicrophoneEvents == 1, "slightly later motion assists impulse");
            d = Warm(out t, 1); d.MotionSample(Vector3.up * .2f, t - .3, .01f); Hit(d, ref t, .006f);
            Check(d.MicrophoneEvents == 0, "old motion is not evidence");
            d = Warm(out t); Tap(d, 2, Vector3.forward); Tap(d, 2.3, Vector3.forward);
            Check(d.BackEvents == 1 && d.MicrophoneEvents == 0, "back pair is independent of microphone");
            d = Warm(out t); Tap(d, 2, Vector3.right); Tap(d, 2.3, Vector3.right);
            Check(d.BackEvents == 0, "lateral movement rejected by back axis");
            d = Warm(out t); Tap(d, 2, Vector3.forward); Tap(d, 2.7, Vector3.forward);
            Check(d.BackEvents == 0, "back pair expires");
            d = Warm(out t); for (int i = 0; i < 30; i++) d.MotionSample(Vector3.forward, 2 + i * .01, .01f);
            d.MotionSample(Vector3.zero, 2.4, .01f); Check(d.BackImpacts == 0, "sustained back motion rejected");
            d = Warm(out t); Feed(d, ref t, .02f, 3000);
            Check(d.Ambient > .018f && d.MicrophoneEvents == 0, "ambient adapts to continuous noise");
            d = Warm(out t, 1); Hit(d, ref t); float noise = d.Ambient;
            Check(noise < .002f, "isolated impulse does not poison ambient floor");
            bool bad = false; try { new ImpactDetector(new ImpactRules { Sensitivity = 0 }); } catch (ArgumentException) { bad = true; }
            Check(bad, "invalid configuration rejected");
            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
            settings.CreateImpactRules(settings.stompSensitivity, settings.stompRequiredImpacts).Validate();
            Check(true, "shared Inspector settings valid");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        public static object Preview()
        {
            var app = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            if (!Application.isPlaying || !app) throw new Exception("Enter Play first");
            app.hud.enabled = false;
            var ui = app.GetComponent<PhoneTestHud>(); if (!ui) ui = app.gameObject.AddComponent<PhoneTestHud>(); ui.app = app; ui.hapticTab = false; ui.depthTab = false; ui.torchTab = false;
            return "Phone HUD preview using desktop rendering; physical sensors/AR not simulated.";
        }
        public static object SaveSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>(PrototypeSceneSetup.SettingsPath);
            EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings); return "Saved sensor defaults";
        }
        public static object LiveDelivery()
        {
            checks.Clear();
            var app = UnityEngine.Object.FindFirstObjectByType<PrototypeBootstrap>();
            if (!Application.isPlaying || !app) throw new Exception("Enter Play first");
            app.Restart(); app.StartRound(); app.Round.Tick(3.01f);
            var sensor = app.Sensors;
            sensor.Configure(StompInputMode.BackDoubleTap, 1, 2); sensor.StartSensors(); sensor.Poll();
            double now = Time.realtimeSinceStartupAsDouble;
            Tap(sensor.Detector, now - .22, Vector3.forward); Tap(sensor.Detector, now - .04, Vector3.forward);
            sensor.Poll();
            Check(sensor.Accepted == 1 && sensor.Delivered == 0, "sensor-only mode counts without game delivery");
            sensor.ResetTrial(); sensor.FreezeGame = false;
            Tap(sensor.Detector, now - .22, Vector3.forward); Tap(sensor.Detector, now - .04, Vector3.forward);
            sensor.Poll(); app.Round.Tick(0);
            Check(sensor.Accepted == 1 && sensor.Delivered == 1 && app.Round.Stomps == 1, "back tap delivers one common stomp");
            Check(app.Round.LastInput.Source == PrototypeInputSource.BackTap, "back-tap source is preserved");
            sensor.Poll(); app.Round.Tick(0);
            Check(app.Round.Stomps == 1, "delivered sensor event is not replayed");
            sensor.StopSensors(); sensor.Configure(StompInputMode.MicrophoneWithMotion, 1, 2);
            Check(sensor.Accepted == 0 && sensor.Detector.BackEvents == 0, "mode change clears old recognition state");
            app.Restart(); sensor.FreezeGame = true;
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
