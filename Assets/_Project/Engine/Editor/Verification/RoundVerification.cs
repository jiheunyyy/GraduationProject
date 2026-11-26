using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class RoundVerification
    {
        static readonly Vector2[] Holes =
        {
            new Vector2(-1, -1),
            new Vector2(1, -1),
            new Vector2(-1, 1),
            new Vector2(1, 1),
        };
        static GameSettings Settings => AssetDatabase.LoadAssetAtPath<GameSettings>(MoleHuntSceneSetup.SettingsPath);

        static void Check(bool value, string label, List<string> checks)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        static HuntRound Create(out HuntInputQueue queue, int lights = 2, Vector2[] holes = null)
        {
            var settings = Settings;
            queue = new HuntInputQueue();
            var rules = settings.CreateRoundRules();
            rules.LightUses = lights;
            return new HuntRound(
                DesktopFloorProvider.Create(settings),
                holes ?? Holes,
                settings.CreateHuntRules(4),
                rules,
                queue,
                1
            );
        }

        static void Send(HuntRound round, HuntInputQueue queue, HuntInputKind kind, PlayerPose pose)
        {
            queue.Submit(new HuntInput(kind, HuntInputSource.Desktop, pose.Ground, pose, round.Elapsed));
            round.Tick(0);
        }

        static PlayerPose Aim(HuntRound round, float height = 1.6f, float behind = .7f)
        {
            var h = round.Simulation.Navigation.Holes[round.Simulation.CurrentHole];
            Vector3 target = new Vector3(h.x, 0, h.y),
                position = target + new Vector3(0, height, -behind);
            return new PlayerPose(position, Quaternion.LookRotation(target - position), true);
        }

        static void Until(HuntRound round, RoundPhase target)
        {
            for (int i = 0; i < 2400 && round.Phase != target && !round.Finished; i++)
                round.Tick(.05f);
            if (round.Phase != target)
                throw new Exception($"Did not reach {target}: {round.Phase}");
        }

        static void Begin(HuntRound round)
        {
            round.Start();
            round.Tick(Settings.confirmationSeconds);
        }

        static void Stomp(HuntRound round, HuntInputQueue queue, Vector2 position)
        {
            Send(
                round,
                queue,
                HuntInputKind.Stomp,
                new PlayerPose(new Vector3(position.x, 1.6f, position.y), Quaternion.identity, true)
            );
        }

        [MenuItem("AR Hunt/Verify Stage 3 Round")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            var checks = new List<string>();
            var ready = Create(out var queue);
            Check(
                ready.CanStart && ready.Phase == RoundPhase.Ready && ready.Simulation == null,
                "Ready screen does not run the mole",
                checks
            );
            Send(ready, queue, HuntInputKind.Stomp, new PlayerPose(Vector3.zero, Quaternion.identity, true));
            ready.Tick(10);
            Check(ready.Elapsed == 0 && ready.Stomps == 0, "Pre-start time and input are excluded", checks);
            Check(ready.Start() && !ready.Start(), "Start is accepted exactly once", checks);
            Vector2 start = ready.Simulation.Motion.Position;
            Check(
                ready.SurfaceAmount == 1 && ready.Simulation.TrapHole != ready.Simulation.CurrentHole,
                "Start mole is visible in a different hole from trap",
                checks
            );
            ready.Tick(8);
            Check(ready.SurfaceAmount == 1, "Mole stays visible for first eight seconds", checks);
            ready.Tick(1);
            Check(Mathf.Abs(ready.SurfaceAmount - .5f) < .001f, "Mole dives during last two seconds", checks);
            ready.Tick(.99f);
            Check(
                ready.Phase == RoundPhase.Confirming
                    && ready.Elapsed == 0
                    && ready.Simulation.Breath == 1
                    && ready.Simulation.Motion.Position == start,
                "Ten-second confirmation freezes motion, breath and timer",
                checks
            );
            ready.Tick(.02f);
            Check(
                ready.Phase == RoundPhase.Playing && ready.Elapsed > 0 && ready.Elapsed < .02f,
                "Only time after countdown counts",
                checks
            );
            ready.Tick(200);
            Check(
                ready.Phase == RoundPhase.Lost
                    && ready.Result.HasValue
                    && !ready.Result.Value.Won
                    && ready.Simulation.CurrentHole != ready.Simulation.TrapHole,
                "No-input complete round ends in failure, never automatic success",
                checks
            );
            float finalTime = ready.Elapsed;
            Send(ready, queue, HuntInputKind.Stomp, Aim(ready));
            ready.Tick(10);
            Check(
                ready.Elapsed == finalTime && ready.Stomps == 0 && ready.LightsUsed == 0,
                "Result and statistics freeze after ending",
                checks
            );

            var rescue = Create(out queue);
            Begin(rescue);
            Until(rescue, RoundPhase.AwaitingLight);
            Check(
                rescue.Remaining > 4.9f && !rescue.Audible && rescue.SurfaceAmount == 1,
                "Non-trap arrival opens five-second light window with movement muted",
                checks
            );
            var hit = Aim(rescue);
            Check(rescue.CanHitLight(hit), "Camera aimed at nearby hole passes centre and distance checks", checks);
            Check(
                !rescue.CanHitLight(Aim(rescue, 1.6f, 2)),
                "Light rejects a centred hole outside real camera-to-hole range",
                checks
            );
            Check(
                !rescue.CanHitLight(new PlayerPose(hit.Position, hit.Rotation * Quaternion.Euler(0, 180, 0), true)),
                "Light rejects a hole behind the camera",
                checks
            );
            Check(
                !rescue.CanHitLight(new PlayerPose(hit.Position, hit.Rotation * Quaternion.Euler(0, 45, 0), true)),
                "Light rejects a nearby off-centre hole",
                checks
            );
            Check(
                !rescue.CanHitLight(new PlayerPose(hit.Position, hit.Rotation, false)),
                "Untracked camera cannot pass light check",
                checks
            );
            Check(
                rescue.IsLightInRange(Aim(rescue, Settings.flashRange, 0))
                    && !rescue.IsLightInRange(Aim(rescue, Settings.flashRange + .01f, 0)),
                "Light range includes the boundary and includes camera height",
                checks
            );
            var offCentre = new PlayerPose(hit.Position, hit.Rotation * Quaternion.Euler(0, 180, 0), true);
            Check(
                rescue.IsLightInRange(offCentre) && !rescue.CanHitLight(offCentre),
                "In-range button eligibility does not require aim",
                checks
            );
            int eventsBefore = rescue.Events.Count;
            Send(rescue, queue, HuntInputKind.FlashRequested, Aim(rescue, 1.6f, 2));
            Send(rescue, queue, HuntInputKind.FlashRequested, new PlayerPose(hit.Position, hit.Rotation, false));
            Check(
                rescue.LightsRemaining == 2
                    && rescue.LightsUsed == 0
                    && rescue.Phase == RoundPhase.AwaitingLight
                    && rescue.Events.Count == eventsBefore,
                "Out-of-range and untracked inputs spend no use and emit no flash event",
                checks
            );
            Send(rescue, queue, HuntInputKind.FlashRequested, hit);
            Check(
                rescue.Phase == RoundPhase.Submerging && rescue.LightsUsed == 1 && rescue.LightsRemaining == 1,
                "Successful light consumes exactly one use and starts submergence",
                checks
            );
            rescue.Tick(Settings.submergeSeconds);
            Check(
                rescue.Phase == RoundPhase.Playing
                    && Mathf.Abs(rescue.Simulation.Breath - .6f) < .0001f
                    && rescue.Simulation.Cause == ExhaustionCause.None
                    && !rescue.Simulation.Surfaced,
                "Rescue sets breath to 60 percent and resets exhaustion cause",
                checks
            );
            Check(
                rescue.Simulation.Destination != rescue.Simulation.TrapHole
                    && rescue.Simulation.Destination != rescue.Simulation.CurrentHole,
                "Rescue resumes normal destination rules",
                checks
            );
            Until(rescue, RoundPhase.AwaitingLight);
            Send(rescue, queue, HuntInputKind.FlashRequested, Aim(rescue));
            rescue.Tick(Settings.submergeSeconds);
            Check(
                rescue.LightsRemaining == 0 && !rescue.LightEnabled && rescue.Phase == RoundPhase.Playing,
                "Last successful light continues play but disables further light",
                checks
            );
            Send(rescue, queue, HuntInputKind.FlashRequested, Aim(rescue));
            Check(rescue.LightsUsed == 2, "Zero light count cannot go negative or count another use", checks);
            Until(rescue, RoundPhase.Emerging);
            Check(rescue.Remaining > 1.4f, "Zero-light arrival uses the short 1.5-second emergence", checks);
            rescue.Tick(1.5f);
            Check(
                rescue.Phase == RoundPhase.Lost && rescue.Result.Value.Lights == 2,
                "Zero-light arrival fails without a new waiting window",
                checks
            );

            var miss = Create(out queue, 1);
            Begin(miss);
            Until(miss, RoundPhase.AwaitingLight);
            var nearMiss = Aim(miss);
            Send(
                miss,
                queue,
                HuntInputKind.FlashRequested,
                new PlayerPose(nearMiss.Position, nearMiss.Rotation * Quaternion.Euler(0, 180, 0), true)
            );
            Check(
                miss.Phase == RoundPhase.Lost && miss.LightsUsed == 1,
                "Last missed light is consumed and ends the round",
                checks
            );
            var early = Create(out queue);
            Begin(early);
            Send(early, queue, HuntInputKind.FlashRequested, new PlayerPose(Vector3.zero, Quaternion.identity, true));
            Check(
                !early.LightEnabled
                    && early.Phase == RoundPhase.Playing
                    && early.LightsRemaining == 2
                    && early.LightsUsed == 0,
                "Light is disabled underground and a press there spends nothing",
                checks
            );
            Until(early, RoundPhase.AwaitingLight);
            Check(early.LightEnabled, "Light becomes available once the mole waits at a non-trap hole", checks);
            var reveal = Create(out queue);
            Begin(reveal);
            Until(reveal, RoundPhase.Emerging);
            Check(!reveal.LightEnabled, "Light button is disabled during the emergence reveal", checks);
            Send(reveal, queue, HuntInputKind.FlashRequested, Aim(reveal));
            Check(
                reveal.Phase == RoundPhase.Emerging && reveal.LightsUsed == 0,
                "Light pressed during the emergence reveal is not consumed",
                checks
            );

            var guided = Create(out queue, 2, new[] { new Vector2(-1, 0), new Vector2(-1, 1), new Vector2(1.2f, 0) });
            // Reach the same 1.5m lure position when the configured movement speed changes.
            Begin(guided);
            Stomp(guided, queue, new Vector2(-1.6f, 0)); // within the arm-reach stomp range
            guided.Tick(Settings.startledPauseSeconds + 1.5f / Settings.normalSpeed);
            Stomp(guided, queue, guided.Simulation.Motion.Position - Vector2.right * .6f);
            guided.Tick(2.5f);
            Stomp(guided, queue, guided.Simulation.Motion.Position - Vector2.right * .6f);
            guided.Tick(2.5f);
            // Four scares cross the threshold even with the longer natural-breath duration.
            Stomp(guided, queue, guided.Simulation.Motion.Position - Vector2.right * .6f);
            guided.Tick(20);
            Check(
                guided.Phase == RoundPhase.Won
                    && guided.Result.Value.Won
                    && guided.Result.Value.Stomps == 4
                    && guided.Result.Value.Lights == 0,
                "Guided complete round wins at trap and records correct stats",
                checks
            );

            var once = Create(out _);
            var pieces = Create(out _);
            Begin(once);
            Begin(pieces);
            once.Tick(100);
            for (int i = 0; i < 1000; i++)
                pieces.Tick(.1f);
            Check(
                once.Phase == pieces.Phase && Mathf.Abs(once.Elapsed - pieces.Elapsed) < .02f,
                "Whole-round timing is stable across large and small frame steps",
                checks
            );
            var blocked = new HuntRound(
                DesktopFloorProvider.Create(Settings),
                null,
                Settings.CreateHuntRules(0),
                Settings.CreateRoundRules(),
                new HuntInputQueue(),
                1
            );
            Check(
                !blocked.CanStart && !blocked.Start() && blocked.Simulation == null,
                "Invalid placement keeps Start disabled",
                checks
            );
            return new { passed = checks.Count, checks };
        }

        static Task<object> live;
        static float savedTimeScale;
        static bool previewPaused;

        public static string PreviewLightWindow()
        {
            if (!EditorApplication.isPlaying)
                throw new Exception("Enter Play first");
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!previewPaused)
                savedTimeScale = Time.timeScale;
            previewPaused = true;
            Time.timeScale = 0;
            app.Restart();
            app.StartRound();
            app.Round.Tick(app.settings.confirmationSeconds);
            Until(app.Round, RoundPhase.AwaitingLight);
            var pose = Aim(app.Round);
            var camera = app.desktopInput.playerCamera;
            camera.transform.SetPositionAndRotation(
                app.Frame.ToWorld(pose.Position),
                app.Frame.Rotation * pose.Rotation
            );
            Vector3 angles = pose.Rotation.eulerAngles;
            typeof(DesktopInputAdapter)
                .GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(app.desktopInput, angles.x);
            typeof(DesktopInputAdapter)
                .GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(app.desktopInput, angles.y);
            return "Light window prepared; timeScale temporarily zero for screenshot. Use VerifyLiveRescue to restore it.";
        }

        public static object VerifyLiveRescue()
        {
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            var checks = new List<string>();
            try
            {
                Check(
                    app.Round.CanHitLight(app.desktopInput.Pose),
                    "Real PC adapter camera pose passes the shared projection rule",
                    checks
                );
                int remaining = app.Round.LightsRemaining;
                app.SubmitButton(HuntInputKind.FlashRequested);
                app.Round.Tick(0);
                Check(
                    app.Round.Phase == RoundPhase.Submerging && app.Round.LightsRemaining == remaining - 1,
                    "Real HUD button event consumes a light and rescues the mole",
                    checks
                );
                app.Round.Tick(app.settings.submergeSeconds);
                Check(
                    app.Round.Phase == RoundPhase.Playing && Mathf.Abs(app.Simulation.Breath - .6f) < .0001f,
                    "Live rescue resumes the same mole with exactly 60 percent breath",
                    checks
                );
                return new { passed = checks.Count, checks };
            }
            finally
            {
                if (previewPaused)
                    Time.timeScale = savedTimeScale;
                previewPaused = false;
            }
        }

        public static string BeginLive()
        {
            live = Live();
            return "Started";
        }

        public static object LiveStatus() =>
            live == null ? "Not started"
            : !live.IsCompleted ? "Running"
            : live.GetAwaiter().GetResult();

        static async Task<object> Live()
        {
            var checks = new List<string>();
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            if (!EditorApplication.isPlaying)
                throw new Exception("Enter Play first");
            app.Restart();
            Check(
                app.Round.Phase == RoundPhase.Ready && app.Simulation == null,
                "Live restart returns to preparation",
                checks
            );
            app.StartRound();
            int frame = Time.frameCount;
            await Task.Delay(500);
            Check(
                Time.frameCount > frame
                    && app.Round.Phase == RoundPhase.Confirming
                    && !app.audioOutput.Source.isPlaying,
                "Live countdown advances frames with silent movement",
                checks
            );
            double countdownDeadline = Time.realtimeSinceStartupAsDouble + app.settings.confirmationSeconds + 8;
            while (app.Round.Phase == RoundPhase.Confirming && Time.realtimeSinceStartupAsDouble < countdownDeadline)
                await Task.Delay(100);
            Check(
                app.Round.Phase == RoundPhase.Playing && app.audioOutput.Source.isPlaying,
                "Countdown starts real movement and audio",
                checks
            );
            app.Round.Tick(200);
            await Task.Delay(100);
            Check(
                app.Round.Phase == RoundPhase.Lost && !app.audioOutput.Source.isPlaying && app.Round.Result.HasValue,
                "Live no-input run shows a frozen failure result and silences movement",
                checks
            );
            return new { passed = checks.Count, checks };
        }
    }
}
