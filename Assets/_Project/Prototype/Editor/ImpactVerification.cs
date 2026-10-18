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
        // Each 10 ms microphone block comes with one accelerometer sample (hand tremor by default), as on a phone.
        // motion < 0: no accelerometer sample at all.
        static void Feed(ImpactDetector d, ref double t, float rms, int blocks, float motion = .01f)
        {
            for (int i = 0; i < blocks; i++)
            {
                if (motion >= 0) d.MotionSample(Vector3.up * motion, t, .01f);
                d.MicrophoneSample(rms, t, .01f); t += .01;
            }
        }
        static ImpactDetector Warm(out double t, int count = 2, int motionImpacts = 1, float tremor = .01f)
        {
            var d = new ImpactDetector(new ImpactRules { RequiredImpacts = count, MotionConfirmedImpacts = motionImpacts });
            t = 0; Feed(d, ref t, .001f, 120, tremor); return d;
        }
        // A 30 ms sound; jolt is the phone acceleration at its start (tremor = no jolt).
        static void Hit(ImpactDetector d, ref double t, float rms = .04f, float jolt = .01f, float tremor = .01f)
        { Feed(d, ref t, rms, 1, jolt); Feed(d, ref t, rms, 2, tremor); Feed(d, ref t, .001f, 15, tremor); }
        static void Tap(ImpactDetector d, double t, Vector3 axis)
        { d.MotionSample(axis, t, .01f); d.MotionSample(Vector3.zero, t + .02, .01f); }
        public static object Run()
        {
            checks.Clear(); double t; var d = Warm(out t);
            Check(d.MicrophoneEvents == 0, "ambient/warmup produces no event");
            // Reported problem: two short sounds without any phone movement used to count as one stomp.
            Hit(d, ref t); Hit(d, ref t);
            Check(d.MicrophoneEvents == 0 && d.MicImpacts == 2 && d.Last.Reason.Contains("주변 소음"), "two sounds without phone motion are ambient noise (reported case)");
            d = Warm(out t); Hit(d, ref t, .04f, .3f); Check(d.MicrophoneEvents == 0, "first stomp waits");
            Hit(d, ref t, .04f, .3f); Check(d.MicrophoneEvents == 1, "two sounds with phone jolts produce one stomp");
            Hit(d, ref t, .04f, .3f); Check(d.MicrophoneEvents == 1, "third impulse starts new pair");
            Feed(d, ref t, .001f, 60); Hit(d, ref t, .04f, .3f);
            Check(d.MicrophoneEvents == 1, "expired pair does not count");
            d = Warm(out t); Hit(d, ref t, .04f, .3f); Hit(d, ref t);
            Check(d.MicrophoneEvents == 1, "one jolt in the pair is enough by default (hand-held tolerance)");
            d = Warm(out t, 2, 2); Hit(d, ref t, .04f, .3f); Hit(d, ref t);
            Check(d.MicrophoneEvents == 0, "strict setting needs a jolt on both sounds");
            d = Warm(out t, 2, 0); Hit(d, ref t); Hit(d, ref t);
            Check(d.MicrophoneEvents == 1, "motion requirement 0 restores sound-only behaviour");
            d = Warm(out t); Hit(d, ref t); Hit(d, ref t); Hit(d, ref t, .04f, .3f);
            Check(d.MicrophoneEvents == 1, "a real stomp right after a rejected noise pair still pairs");
            d = Warm(out t); Feed(d, ref t, .001f, 400, .25f); Hit(d, ref t, .04f, .25f, .25f); Hit(d, ref t, .04f, .25f, .25f);
            Check(d.MicrophoneEvents == 0 && d.MotionBaseline > .2f, "sustained shaking (walking) is not a jolt");
            d = Warm(out t, 1); Hit(d, ref t, .04f, .3f); Check(d.MicrophoneEvents == 1, "single impact mode with jolt");
            d = Warm(out t, 1); Hit(d, ref t); Check(d.MicrophoneEvents == 0, "single sound without motion rejected");
            d = Warm(out t, 1); Feed(d, ref t, .08f, 80, .3f); Feed(d, ref t, .001f, 15);
            Check(d.MicrophoneEvents == 0, "sustained loud sound rejected");
            d = Warm(out t, 1); Hit(d, ref t, .006f); Check(d.MicrophoneEvents == 0, "weak sound without motion rejected");
            d = Warm(out t, 1); Hit(d, ref t, .006f, .2f);
            Check(d.MicrophoneEvents == 1, "motion assists weak impulse");
            d = Warm(out t, 1); Feed(d, ref t, .006f, 3); Feed(d, ref t, .001f, 1, .2f); Feed(d, ref t, .001f, 15);
            Check(d.MicrophoneEvents == 1, "slightly later motion assists impulse");
            d = Warm(out t, 1); d.MotionSample(Vector3.up * .2f, t - .3, .01f); Hit(d, ref t, .006f);
            Check(d.MicrophoneEvents == 0, "old motion is not evidence");
            d = Warm(out t, 2, 1, -1); Hit(d, ref t, .04f, -1, -1); Hit(d, ref t, .04f, -1, -1);
            Check(d.MicrophoneEvents == 1 && !d.Last.MotionAvailable && d.Last.Reason.Contains("가속도 없음"), "no accelerometer stream falls back to sound only and says so");
            d = Warm(out t); ImpactRecord? seen = null; d.Recorded += r => seen = r; Hit(d, ref t, .04f, .3f);
            Check(seen.HasValue && seen.Value.Peak > .039f && seen.Value.Threshold > 0 && seen.Value.MotionPeak > .25f
                && seen.Value.MotionAvailable && seen.Value.MotionConfirmed && seen.Value.ToString().Contains("흔들림 최고"),
                "each judgement records sound peak, threshold and motion values");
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
