using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyHandAndModelIsolation
{
    sealed class ProbeDisposable : IDisposable
    {
        readonly bool throws;
        public int Attempts;
        public bool Disposed;

        public ProbeDisposable(bool throws)
        {
            this.throws = throws;
        }

        public void Dispose()
        {
            Attempts++;
            if (throws)
                throw new InvalidOperationException("Probe dispose failure");
            Disposed = true;
        }
    }

    public static async Task<object> Runtime()
    {
        var checks = new List<string>();
        void Check(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            checks.Add(message);
        }
        var app = Object.FindAnyObjectByType<HuntSession>();
        bool oldMask = app.settings.handForeground;
        app.settings.handForeground = true;
        var owned = new List<Object>();
        GameObject New(string name)
        {
            var go = new GameObject(name);
            owned.Add(go);
            return go;
        }
        try
        {
            int frame = Time.frameCount;
            await Task.Delay(120);
            Check(Time.frameCount > frame, "Player loop advances");
            var camera = New("Isolation test camera").AddComponent<Camera>();
            camera.enabled = false;
            var view = New("Isolation test hand mask").AddComponent<HandForegroundView>();
            view.Initialize(camera);
            var hand = New("Isolation test hand input").AddComponent<ArHandForeground>();
            hand.app = app;
            hand.view = view;
            hand.gestures = new HandGestureInput(.5f, 0, 0, 1);
            int count = 0;
            hand.GestureRecognized += sign => count++;
            ArHandForeground.Result Result(int cameraRevision, int gestureRevision, double time, bool mask = true) =>
                new ArHandForeground.Result
                {
                    generation = cameraRevision,
                    gestureGeneration = gestureRevision,
                    capturedAt = time,
                    width = 2,
                    height = 2,
                    mask = mask ? new byte[] { 255, 255, 255, 255 } : null,
                    hand = mask,
                    centre = new Vector2(.5f, .5f),
                    category = "Closed_Fist",
                    confidence = 1f,
                };
            void Consume(ArHandForeground.Result result, double now) => hand.Consume(result, now, .5);
            bool maskVisibleAtFirstInput = true;
            void FirstInput(HandSign sign)
            {
                maskVisibleAtFirstInput = hand.HasMask;
            }
            hand.GestureRecognized += FirstInput;
            Consume(Result(0, 0, 10), 10);
            hand.GestureRecognized -= FirstInput;
            Check(!maskVisibleAtFirstInput, "A new camera sign is delivered before its foreground is drawn");
            Check(hand.HasMask && count == 1, "Valid result renders mask and emits gesture");
            hand.ResetGestureInput();
            Check(
                hand.HasMask && hand.LastSign == HandSign.None,
                "Combo reset preserves visible mask and clears gesture"
            );
            Consume(Result(0, 0, 10.1), 10.1);
            Check(
                hand.HasMask && count == 1 && hand.LastSign == HandSign.None,
                "Pending pre-reset result refreshes mask without feeding combo"
            );
            Consume(Result(0, 1, 10.2), 10.2);
            Check(hand.HasMask && count == 2, "Post-reset capture accepts new gesture");
            hand.GestureRecognized += sign => hand.ResetGestureInput();
            hand.ResetGestureInput();
            Consume(Result(0, 2, 10.3), 10.3);
            Check(
                hand.HasMask && hand.LastSign == HandSign.None && count == 3,
                "Gesture listener can reset combo without hiding mask"
            );
            hand.Invalidate();
            Check(!hand.HasMask, "Camera invalidation hides mask");
            Consume(Result(0, 3, 10.4), 10.4);
            Check(!hand.HasMask && count == 3, "Old camera result cannot restore invalidated mask");
            Consume(Result(1, 4, 10.5), 10.5);
            Check(hand.HasMask && count == 4, "New camera capture restores rendering and input");
            Consume(Result(1, 5, 10.6, false), 10.6);
            Check(hand.HasMask, "One missed observation preserves the last good mask");
            void Show(ArHandForeground.Result result, double now) => hand.PresentMask(result, now, .3);
            Show(Result(1, 5, 10.65), 10.65);
            Show(Result(1, 5, 10.7, false), 10.7);
            Check(hand.HasMask, "A fresh mask resets the miss count");
            Show(Result(1, 5, 10.75, false), 10.75);
            Check(!hand.HasMask, "A second consecutive miss clears the mask");
            Show(Result(1, 5, 11), 11);
            Show(Result(1, 5, 11.28, false), 11.31);
            Check(!hand.HasMask, "A miss never extends the 300ms limit from capture");
            ArHandForeground.Result NearEdge(double t, float x)
            {
                var r = Result(1, 5, t);
                r.centre = new Vector2(x, .5f);
                return r;
            }
            Show(NearEdge(11.5, .86f), 11.5);
            Show(NearEdge(11.6, .97f), 11.6);
            Show(Result(1, 5, 11.68, false), 11.68);
            Check(!hand.HasMask, "Outward motion through the screen edge clears on the first miss");
            Consume(Result(1, 6, 10.7), 11.3);
            Check(!hand.HasMask && count == 6, "Late capture hides the stale mask but still feeds gesture input");
            var slow = new HandGestureInput(.5f, .25, 0, 1);
            hand.gestures = slow;
            hand.ResetGestureInput();
            int slowRevision = hand.gestureGeneration;
            int beforeSlow = count;
            for (int i = 0; i < 4; i++)
                Consume(Result(1, slowRevision, 12 + i * .1, false), 12.7 + i * .1); // every result 0.7 s late
            Check(count == beforeSlow + 1, "Consistently late results still accumulate hold time and emit once");
            hand.gestures = new HandGestureInput(.5f, 0, 0, 1);

            int prior = count;
            app.settings.handForeground = false;
            hand.ResetGestureInput();
            int revision = hand.generation;
            int gestureRevision = hand.gestureGeneration;
            Consume(Result(revision, gestureRevision, 20), 20);
            Check(!hand.HasMask && count == prior + 1, "Mask disabled still accepts gesture and hides a pending mask");
            hand.ResetGestureInput();
            gestureRevision = hand.gestureGeneration;
            Consume(Result(revision, gestureRevision, 20.1, false), 20.1);
            Check(!hand.HasMask && count == prior + 2, "Gesture-only worker result is accepted without a mask");
            app.settings.handForeground = true;
            hand.ResetGestureInput();
            gestureRevision = hand.gestureGeneration;
            Consume(Result(revision, gestureRevision, 20.2), 20.2);
            Check(hand.HasMask && count == prior + 3, "Re-enabling mask restores rendering without losing input");
            // Drive the same recognition-to-job-to-render path as the AR player.
            hand.ResetGestureInput();
            var masked = Result(revision, hand.gestureGeneration, Time.realtimeSinceStartupAsDouble, false);
            masked.hand = true;
            masked.points = new Vector2[21];
            hand.frame = new Unity.Collections.NativeArray<byte>(12, Unity.Collections.Allocator.Persistent);
            hand.frameWidth = 2;
            hand.frameHeight = 2;
            hand.frameMask = true;
            int beforeJob = count;
            Consume(masked, Time.realtimeSinceStartupAsDouble);
            Check(
                count == beforeJob + 1 && ReferenceEquals(hand.masking, masked),
                "Camera sign arrives while its mask has yet to be presented"
            );
            hand.FinishMask();
            Check(
                count == beforeJob + 1 && hand.masking == null,
                "Finishing the mask cannot emit the same input twice"
            );
            hand.frameMask = false;
            // Worker retirement bookkeeping with a controllable task and disposable:
            // running task → counted; its dispose succeeds → released; its dispose fails → stays counted;
            // completed task whose dispose fails → counted; completed task whose dispose succeeds → unchanged.
            int Outstanding() => hand.AbandonedWorkers;
            // Completion runs on the thread pool: wait for the observable effect with a deadline instead of a fixed delay.
            async Task Until(Func<bool> condition, string what)
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while (!condition() && DateTime.UtcNow < deadline)
                    await Task.Delay(10);
                if (!condition())
                    throw new Exception("Timed out waiting: " + what);
            }
            var good = new ProbeDisposable(false);
            var running = new TaskCompletionSource<int>();
            hand.RetireWorker(good, running.Task);
            Check(Outstanding() == 1 && !good.Disposed, "Running task is counted while it has not returned");
            running.SetResult(0);
            await Until(() => Outstanding() == 0 && good.Disposed, "returned worker release");
            Check(Outstanding() == 0 && good.Disposed, "Returned task releases its worker and the count");
            var bad = new ProbeDisposable(true);
            var stuck = new TaskCompletionSource<int>();
            hand.RetireWorker(bad, stuck.Task);
            stuck.SetResult(0);
            await Until(() => bad.Attempts == 1, "failed dispose attempt");
            Check(Outstanding() == 1 && bad.Attempts == 1, "Failed dispose after return keeps the worker counted");
            hand.RetireWorker(new ProbeDisposable(true), Task.CompletedTask);
            Check(Outstanding() == 2, "Failed dispose of a completed worker is counted too");
            hand.RetireWorker(new ProbeDisposable(false), Task.CompletedTask);
            Check(Outstanding() == 2, "Successful dispose of a completed worker leaves the count unchanged");
            hand.abandonedWorkers = 0;
            // Abandoned-worker limit: two workers that never returned block any further worker and release mask and input.
            Consume(Result(revision, hand.gestureGeneration, 20.3), 20.3);
            Check(hand.HasMask, "Mask shown before the abandoned-worker probe");
            hand.abandonedWorkers = 2;
            hand.Fail("probe", null, true);
            Check(
                hand.stopped && !hand.HasMask && hand.LastSign == HandSign.None && hand.Status.Contains("중단"),
                "Abandoned worker limit stops recognition and releases mask and input"
            );
            hand.abandonedWorkers = 0;
            hand.stopped = false;
            hand.failures = 0;
            // Failures alone never end recognition for the session: it keeps retrying, reads as unavailable meanwhile, and a new battle clears the count.
            for (int i = 0; i < 4; i++)
                hand.Fail("probe", null, false);
            Check(
                !hand.stopped && hand.Status.Contains("재시도") && !hand.InputAvailable,
                "Repeated failures keep retrying; hand input reads as unavailable meanwhile"
            );
            hand.Rearm();
            Check(hand.failures == 0 && !hand.stopped, "A new battle clears the failure count");

            var root = New("Isolation model root");
            var model = New("Isolation model");
            model.transform.SetParent(root.transform, false);
            var independent = model.AddComponent<HandForegroundView>();
            var hunt = model.AddComponent<BurrowCharacterMotion>();
            var neck = New("Neck").transform;
            neck.SetParent(model.transform, false);
            var head = New("Head").transform;
            head.SetParent(neck, false);
            hunt.neck = neck;
            hunt.head = head;
            hunt.useGazeRestPose = true;
            hunt.gazeNeckRest = Quaternion.Euler(10, 0, 0);
            hunt.gazeHeadRest = Quaternion.Euler(0, 20, 0);
            var settings = new MonsterMotion();
            var motion = MonsterModelMotion.Create(root.transform, model, settings);
            Check(
                !hunt.enabled && independent.enabled && Quaternion.Angle(neck.localRotation, hunt.gazeNeckRest) < .01f,
                "Mole adapter applies rest pose and disables only hunt motion"
            );
            motion.Advance(.4f);
            Check(root.transform.position.sqrMagnitude > 0, "Existing procedural translation still advances");
            var position = root.transform.position;
            settings.enabled = false;
            motion.Advance(1);
            Check(root.transform.position == position, "Movement setting freezes procedural motion");

            var animated = New("Animated model");
            var bone = New("Bone");
            bone.transform.SetParent(animated.transform, false);
            var animator = animated.AddComponent<Animator>();
            var clip = new AnimationClip();
            owned.Add(clip);
            clip.SetCurve("Bone", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Linear(0, 0, 1, 1));
            var controller = new AnimatorController();
            owned.Add(controller);
            controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            owned.Add(machine);
            var state = machine.AddState("Move");
            owned.Add(state);
            state.motion = clip;
            machine.defaultState = state;
            animator.runtimeAnimatorController = controller;
            var animatedSettings = new MonsterMotion { animation = MonsterModelAnimation.PrefabAnimator };
            var animation = MonsterModelMotion.Create(animated.transform, animated, animatedSettings);
            float before = bone.transform.localPosition.x;
            animation.Advance(.25f);
            Check(bone.transform.localPosition.x > before + .1f, "Prefab Animator drives authored bones");
            float held = bone.transform.localPosition.x;
            await Task.Delay(150);
            Check(
                Mathf.Abs(bone.transform.localPosition.x - held) < .001f,
                "Animator does not advance outside battle tick"
            );
            animatedSettings.enabled = false;
            animation.Advance(.2f);
            Check(
                Mathf.Abs(bone.transform.localPosition.x - held) < .001f,
                "Movement setting also freezes authored animation"
            );
            animation.Advance(0);
            Check(
                Mathf.Abs(bone.transform.localPosition.x - held) < .001f,
                "Zero delta leaves authored pose unchanged"
            );
            return new { passed = checks.Count, checks };
        }
        finally
        {
            app.settings.handForeground = oldMask;
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i])
                    Object.DestroyImmediate(owned[i]);
        }
    }
}
