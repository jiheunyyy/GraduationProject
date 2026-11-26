using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEngine;

public static class VerifySignalHandInput
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front || !app.Desktop)
                throw new InvalidOperationException("Signal Hunter desktop Play mode required.");
            var checks = new List<string>();
            void Check(bool ok, string label)
            {
                if (!ok)
                    throw new Exception(label);
                checks.Add(label);
            }
            int frame = Time.frameCount;
            await Task.Delay(120);
            Check(Time.frameCount > frame, "Player loop advances");

            var battle = app.Boss;
            var hand = app.HandForeground;
            string key = app.PreferenceKey("ManualSigns");
            bool hadKey = PlayerPrefs.HasKey(key),
                previousMode = front.ManualSigns;
            int previousPreference = PlayerPrefs.GetInt(key);
            scope.Defer(() =>
            {
                front.ManualSigns = previousMode;
                if (hadKey)
                    PlayerPrefs.SetInt(key, previousPreference);
                else
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            });
            battle.SendMessage("OnApplicationFocus", true);
            battle.SendMessage("OnApplicationPause", false);
            Check(front.BeginStage(1) && battle.Available, "Battle ready in isolated verification mode");

            // Deliver through the real recognizer event so the controller's subscription and product policy are tested.
            var gestureEvent = typeof(ArHandForeground).GetField("GestureRecognized", Private);
            void CameraSign(HandSign sign) => ((Action<HandSign>)gestureEvent.GetValue(hand))?.Invoke(sign);
            front.ManualSigns = false;
            CameraSign(HandSign.Rock);
            Check(
                battle.Battle.Combo.Count == 1 && battle.Battle.Combo[0] == HandSign.Rock,
                "Camera mode accepts a recognized sign"
            );
            battle.ResetCombo();
            var revision = typeof(ArHandForeground).GetField("gestureGeneration", Private);
            int beforeSwitch = (int)revision.GetValue(hand);
            front.ManualSigns = true;
            Check((int)revision.GetValue(hand) > beforeSwitch, "Changing mode invalidates pending gesture results");
            CameraSign(HandSign.Rock);
            Check(battle.Battle.Combo.Count == 0, "Button mode ignores camera signs");
            battle.Recognize(HandSign.Scissors);
            CameraSign(HandSign.Paper);
            Check(
                battle.Battle.Combo.Count == 1 && battle.Battle.Combo[0] == HandSign.Scissors,
                "Button input works without camera signs corrupting its combo"
            );
            battle.ResetCombo();
            front.ManualSigns = false;
            CameraSign(HandSign.Paper);
            Check(
                battle.Battle.Combo.Count == 1 && battle.Battle.Combo[0] == HandSign.Paper,
                "Camera input resumes after disabling button mode"
            );
            battle.ResetCombo();
            var policy = app.CameraSignsAllowed;
            try
            {
                app.CameraSignsAllowed = null;
                CameraSign(HandSign.Rock);
                Check(battle.Battle.Combo.Count == 1, "Shared games without a policy retain camera input");
            }
            finally
            {
                app.CameraSignsAllowed = policy;
            }

            // Desktop recognition is disabled. Simulate failure bookkeeping without running native tasks;
            // the real Retry path must rearm, and still respect the outstanding-worker limit.
            Check(!hand.enabled, "Retry probe cannot start camera workers on desktop");
            var saved = new Dictionary<FieldInfo, object>();
            foreach (
                string name in new[]
                {
                    "failures",
                    "retryAt",
                    "stopped",
                    "abandonedWorkers",
                    "modelBytes",
                    "worker",
                    "<Status>k__BackingField",
                }
            )
            {
                var field = typeof(ArHandForeground).GetField(name, Private);
                saved.Add(field, field.GetValue(hand));
            }
            var workerField = typeof(ArHandForeground).GetField("worker", Private);
            scope.Defer(() =>
            {
                var worker = workerField.GetValue(hand);
                if (!ReferenceEquals(worker, saved[workerField]))
                    (worker as IDisposable)?.Dispose();
                foreach (var pair in saved)
                    pair.Key.SetValue(hand, pair.Value);
            });
            void Set(string name, object value) =>
                typeof(ArHandForeground).GetField(name, Private).SetValue(hand, value);
            T Get<T>(string name) => (T)typeof(ArHandForeground).GetField(name, Private).GetValue(hand);
            var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
            Check(model, "Recognition model is present");
            Set("modelBytes", model.bytes);
            Set("failures", 4);
            Set("retryAt", double.PositiveInfinity);
            Set("stopped", true);
            Set("abandonedWorkers", 2);
            string encounter = battle.Encounter.Id;
            battle.Retry();
            Check(battle.Encounter.Id != encounter, "Retry starts a new encounter");
            Check(
                Get<bool>("stopped") && hand.AbandonedWorkers == 2,
                "Retry does not bypass the outstanding-worker limit"
            );
            Set("abandonedWorkers", 0);
            Set("failures", 4);
            Set("retryAt", double.PositiveInfinity);
            battle.Retry();
            Check(
                !Get<bool>("stopped") && workerField.GetValue(hand) != null,
                "Retry restarts recognition after outstanding workers are released"
            );
            Check(
                Get<int>("failures") == 0 && double.IsNegativeInfinity(Get<double>("retryAt")),
                "Retry clears failure count and cooldown"
            );
            return new { passed = checks.Count, checks };
        });
}
