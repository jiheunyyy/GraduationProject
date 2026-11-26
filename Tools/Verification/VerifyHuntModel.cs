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

public static class VerifyHuntModel
{
    public static object Core() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                var checks = new List<string>();
                void Check(bool ok, string text)
                {
                    if (!ok)
                        throw new Exception(text);
                    checks.Add(text);
                }
                var original = VerificationScope.Settings;
                var settings = scope.Own(Object.Instantiate(original));
                var target = scope.CopyMonster(original.huntTarget);

                settings.huntTarget = target;
                target.hunt.normalSpeed = .27f;
                target.hunt.fullBreathSeconds = 60;
                target.hunt.stompRange = 1.1f;
                target.hunt.emergenceSeconds = 1.2f;
                target.hunt.recoveredBreath = .8f;
                var rules = settings.CreateHuntRules(4);
                var round = settings.CreateRoundRules();
                Check(
                    rules.Speed == .27f
                        && rules.BreathSeconds == 60
                        && rules.StompRange == 1.1f
                        && round.Emergence == 1.2f
                        && round.RestoredBreath == .8f,
                    "Target settings reach gameplay rules"
                );
                Check(
                    original.huntTarget != original.testBoss && original.huntTarget.prefab != original.testBoss.prefab,
                    "Hunt and boss configuration are independently selected"
                );
                target.hunt.normalSpeed = .5f;
                Check(rules.Speed == .27f, "Active rules do not change after data edit");
                return new { passed = checks.Count, checks };
            }
        );

    public static Task<object> Target() =>
        VerificationScope.RunAsync(async scope =>
        {
            var checks = new List<string>();
            void Check(bool ok, string text)
            {
                if (!ok)
                    throw new Exception(text);
                checks.Add(text);
            }
            var app = scope.App;
            app.hud.PhonePreview = true;
            scope.StartHunt();
            int frame = Time.frameCount;
            await Task.Delay(100);
            Check(Time.frameCount > frame, "Frames advance");
            Check(app.boardView.molePrefab == app.settings.huntTarget.prefab, "Scene model uses hunt target");
            app.Sensors.FreezeGame = true;
            await VerificationScope.Capture("Temp/HuntTarget/confirmation.png");
            var target = scope.CopyMonster(app.settings.huntTarget);
            var prefab = scope.Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            prefab.name = "Alternative target";
            var owner = scope.Own(new GameObject("Alternative target test"));

            target.prefab = prefab;
            target.hunt.clipToBurrow = false;
            target.hunt.modelReferenceDiameter = 1;
            target.hunt.modelScaleMultiplier = 2;
            target.hunt.surfaceHeight = .3f;
            target.hunt.emergenceStretch = Vector3.zero;
            var view = owner.AddComponent<BoardView>();
            foreach (var field in typeof(BoardView).GetFields())
                if (field.FieldType == typeof(Material))
                    field.SetValue(view, field.GetValue(app.boardView));
            view.ConfigureTarget(target);
            view.Initialize(app.Grid, false, target.hunt.contactShadowDiameter);
            view.SetHoles(app.Simulation.Navigation.Holes, 0, .1f);
            view.Present(app.Simulation, true, app.settings.obstacleRadius, 1, true, false, RoundPhase.Confirming);
            var model = (GameObject)
                typeof(BoardView).GetField("surface", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            Check(
                model.name.StartsWith("Alternative target") && !model.GetComponent<BurrowCharacterMotion>(),
                "Alternative model used"
            );
            Check(
                Mathf.Abs(model.transform.localScale.x - .4f) <= .001f
                    && Mathf.Abs(model.transform.localPosition.y - .12f) <= .001f,
                "Non-mole model applies scale and emergence offset"
            );
            view.Present(app.Simulation, true, app.settings.obstacleRadius, 0);
            Check(!model.activeSelf, "Alternative target hides underground");
            return new
            {
                passed = checks.Count,
                checks,
                capture = "Temp/HuntTarget/confirmation.png",
            };
        });

    public static Task<object> Facing() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            if (!Application.isPlaying || !app)
                throw new Exception("Play mode required");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var viewer = scope.Own(new GameObject("Facing verification viewer"));
            var view = app.boardView;
            var creature = (HuntCreatureSettings)typeof(BoardView).GetField("creature", flags).GetValue(view);
            var original = creature.modelEuler;
            var originalViewer = (Transform)typeof(BoardView).GetField("viewer", flags).GetValue(view);
            scope.Defer(() =>
            {
                creature.modelEuler = original;
                view.SetViewer(originalViewer);
            });
            var checks = new List<string>();
            void Check(bool ok, string text)
            {
                if (!ok)
                    throw new Exception(text);
                checks.Add(text);
            }

            scope.StartHunt();
            var model = (GameObject)typeof(BoardView).GetField("surface", flags).GetValue(view);
            var pivot = model.transform.parent;
            var motion = model.GetComponent<BurrowCharacterMotion>();
            float speed = motion.bodyTurnSpeed;
            view.SetViewer(viewer.transform);
            foreach (var correction in new[] { Vector3.zero, new Vector3(15, 90, 10) })
            {
                creature.modelEuler = correction;
                pivot.localRotation = Quaternion.identity;
                await Task.Delay(40);
                viewer.transform.position = model.transform.position + Vector3.right * 3 + Vector3.up;
                int frame = Time.frameCount;
                var start = pivot.rotation;
                await Task.Delay(500);
                Check(
                    Time.frameCount > frame + 2 && model.activeInHierarchy,
                    "Live surfaced model advances frames: " + correction
                );
                Check(
                    Quaternion.Angle(start, pivot.rotation) > 20,
                    "Facing accumulates while board presenter stays active: " + correction
                );
                Check(
                    Quaternion.Angle(model.transform.localRotation, Quaternion.Euler(correction)) < .01f,
                    "Model-axis correction remains intact: " + correction
                );
                var wanted = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(viewer.transform.position - motion.head.position, Vector3.up)
                );
                float before = Quaternion.Angle(pivot.rotation, wanted);
                await Task.Delay(400);
                wanted = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(viewer.transform.position - motion.head.position, Vector3.up)
                );
                Check(
                    Quaternion.Angle(pivot.rotation, wanted) < before,
                    "Body continues converging toward viewer: " + correction
                );
            }
            var location = model.transform.position;
            view.Present(app.Simulation, true, app.settings.obstacleRadius, 0);
            Check(!model.activeSelf, "Going underground still hides model");
            view.Present(app.Simulation, true, app.settings.obstacleRadius, 1);
            Check(
                model.activeSelf
                    && Quaternion.Angle(model.transform.localRotation, Quaternion.Euler(creature.modelEuler)) < .01f,
                "Re-emergence preserves model correction"
            );
            view.SetHoles(
                app.Simulation.Navigation.Holes,
                app.Simulation.TrapHole,
                app.settings.otherHoleAvoidanceRadius
            );
            Check(
                Quaternion.Angle(pivot.localRotation, Quaternion.identity) < .01f,
                "New hole layout resets facing once"
            );
            return new { passed = checks.Count, checks };
        });

    public static object Presentation() =>
        VerificationScope.Run(scope =>
        {
            var app = scope.App;
            if (!Application.isPlaying || !app)
                throw new Exception("Play required");
            var target = scope.CopyMonster(app.settings.huntTarget);
            var owned = new List<GameObject>();
            scope.Defer(() =>
            {
                foreach (var go in owned)
                    if (go)
                        Object.DestroyImmediate(go);
            });
            var checks = new List<string>();
            void Check(bool ok, string text)
            {
                if (!ok)
                    throw new Exception(text);
                checks.Add(text);
            }
            float originalVolume = app.settings.lureCueVolume;
            var originalListener = app.audioOutput.Listener;
            string audioLog = null;
            void Log(string message, string trace, LogType kind)
            {
                if (message.StartsWith("[Audio] one-shot:"))
                    audioLog = message;
            }
            scope.Defer(() =>
            {
                Application.logMessageReceived -= Log;
                app.settings.lureCueVolume = originalVolume;
                app.audioOutput.Listener = originalListener;
            });
            Application.logMessageReceived += Log;

            scope.StartHunt();
            app.Round.Tick(app.settings.confirmationSeconds + .01f);
            float priorScale = 0;
            foreach (float diameter in new[] { .168f, .336f })
            {
                var root = new GameObject("Hunt presentation verification");
                owned.Add(root);
                var view = root.AddComponent<BoardView>();
                foreach (var f in typeof(BoardView).GetFields())
                    if (f.FieldType == typeof(Material))
                        f.SetValue(view, f.GetValue(app.boardView));
                view.burrowPrefab = app.boardView.burrowPrefab;
                view.trapPrefab = app.boardView.trapPrefab;
                target.hunt.contactShadowDiameter = diameter;
                view.ConfigureTarget(target);
                view.Initialize(app.Grid, false, target.hunt.contactShadowDiameter);
                view.SetHoles(app.Simulation.Navigation.Holes, 0, .1f);
                view.Present(app.Simulation, true, app.settings.obstacleRadius, 1);
                var model = (GameObject)
                    typeof(BoardView)
                        .GetField("surface", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(view);
                // The shadow hangs under the target's facing root, not under the board itself: found by name wherever it is.
                var shadow = root.GetComponentsInChildren<Transform>(true)
                    .Last(t => t.name == "Contact shadow")
                    .GetComponent<MeshFilter>()
                    .sharedMesh;
                Check(
                    Mathf.Abs(shadow.bounds.size.x - diameter) < .0001f,
                    "Shadow mesh uses actual authored diameter: " + diameter
                );
                if (priorScale > 0)
                    Check(
                        Mathf.Abs(model.transform.localScale.x - priorScale) < .0001f,
                        "Changing shadow diameter does not resize model"
                    );
                priorScale = model.transform.localScale.x;
                var holders = root.GetComponentsInChildren<Transform>()
                    .Where(t => t.name == "Preinstalled wooden trap")
                    .ToArray();
                var holder = holders.Last();
                Check(
                    Mathf.Abs(holder.localScale.x - 1 / .75f) < .0001f
                        && holder.GetChild(0).localPosition == new Vector3(.12f, 0, .12f),
                    "Legacy trap defaults preserved"
                );
                view.trapPresentation.referenceBurrowDiameter = 1.5f;
                view.trapPresentation.localOffset = new Vector3(.2f, .03f, -.1f);
                view.trapPresentation.eulerOffset = new Vector3(10, 40, 20);
                view.SetHoles(app.Simulation.Navigation.Holes, 0, .1f);
                holder = root.GetComponentsInChildren<Transform>().Last(t => t.name == "Preinstalled wooden trap");
                Check(
                    Mathf.Abs(holder.localScale.x - 1 / 1.5f) < .0001f
                        && holder.GetChild(0).localPosition == view.trapPresentation.localOffset,
                    "Authored trap size and position reach model"
                );
                var expected =
                    Quaternion.LookRotation(-root.transform.forward)
                    * Quaternion.Euler(view.trapPresentation.eulerOffset);
                Check(Quaternion.Angle(holder.rotation, expected) < .001f, "Authored trap rotation reaches holder");
            }
            var listener = new GameObject("Lure volume listener");
            owned.Add(listener);
            listener.transform.position = app.Frame.ToWorld(app.Simulation.Motion.Position, 0);
            app.audioOutput.Listener = listener.transform;
            foreach (float volume in new[] { 0f, .8f })
            {
                app.settings.lureCueVolume = volume;
                typeof(HuntSimulation).GetProperty("LureCount").SetValue(app.Simulation, app.Simulation.LureCount + 1);
                audioLog = null;
                app.audioOutput.PresentCues(app.Round, app.Frame);
                Check(
                    audioLog != null && audioLog.EndsWith("volume " + volume.ToString("F2")),
                    "Lure cue reaches playback with authored volume: " + volume
                );
            }
            var invalid = new TrapPresentationSettings { referenceBurrowDiameter = 0 };
            bool rejected = false;
            try
            {
                invalid.Validate();
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            Check(rejected, "Invalid trap reference diameter rejected");
            return new { passed = checks.Count, checks };
        });

    public static async Task<object> Runtime() =>
        new
        {
            target = await Target(),
            facing = await Facing(),
            presentation = Presentation(),
        };
}
