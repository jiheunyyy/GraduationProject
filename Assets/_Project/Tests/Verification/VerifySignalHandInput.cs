using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using SignalHunter;
using UnityEngine;

public static class VerifySignalHandInput
{
    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            var front = app.GetComponent<SignalHunterApp>();
            if (!front || !app.Platform.HasPointer)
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
            string key = GameIdentity.KeyOf(app.gameIdentity, "ManualSigns");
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
            void CameraSign(HandSign sign) => hand.Deliver(sign);
            front.ManualSigns = false;
            CameraSign(HandSign.Rock);
            Check(
                battle.Battle.Combo.Count == 1 && battle.Battle.Combo[0] == HandSign.Rock,
                "Camera mode accepts a recognized sign"
            );
            battle.ResetCombo();
            int beforeSwitch = hand.gestureGeneration;
            front.ManualSigns = true;
            Check(hand.gestureGeneration > beforeSwitch, "Changing mode invalidates pending gesture results");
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
            var policy = app.Rules;
            try
            {
                app.Rules = null;
                CameraSign(HandSign.Rock);
                Check(battle.Battle.Combo.Count == 1, "Shared games without a policy retain camera input");
            }
            finally
            {
                app.Rules = policy;
            }

            // Desktop recognition is disabled. Simulate failure bookkeeping without running native tasks;
            // the real Retry path must rearm, and still respect the outstanding-worker limit.
            Check(!hand.enabled, "Retry probe cannot start camera workers on desktop");
            int savedFailures = hand.failures,
                savedAbandoned = hand.abandonedWorkers;
            double savedRetryAt = hand.retryAt;
            bool savedStopped = hand.stopped;
            var savedModel = hand.modelBytes;
            var savedWorker = hand.worker;
            string savedStatus = hand.Status;
            scope.Defer(() =>
            {
                if (!ReferenceEquals(hand.worker, savedWorker))
                    hand.worker?.Dispose();
                hand.failures = savedFailures;
                hand.retryAt = savedRetryAt;
                hand.stopped = savedStopped;
                hand.abandonedWorkers = savedAbandoned;
                hand.modelBytes = savedModel;
                hand.worker = savedWorker;
                hand.Status = savedStatus;
            });
            var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
            Check(model, "Recognition model is present");
            hand.modelBytes = model.bytes;
            hand.failures = 4;
            hand.retryAt = double.PositiveInfinity;
            hand.stopped = true;
            hand.abandonedWorkers = 2;
            string encounter = battle.Encounter.Id;
            battle.Retry();
            Check(battle.Encounter.Id != encounter, "Retry starts a new encounter");
            Check(
                hand.stopped && hand.AbandonedWorkers == 2,
                "Retry does not bypass the outstanding-worker limit"
            );
            hand.abandonedWorkers = 0;
            hand.failures = 4;
            hand.retryAt = double.PositiveInfinity;
            battle.Retry();
            Check(
                !hand.stopped && hand.worker != null,
                "Retry restarts recognition after outstanding workers are released"
            );
            Check(
                hand.failures == 0 && double.IsNegativeInfinity(hand.retryAt),
                "Retry clears failure count and cooldown"
            );
            return new { passed = checks.Count, checks };
        });
}
