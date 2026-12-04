using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyFieldIsolation
{
    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = scope.App;
            if (!Application.isPlaying || !app)
                throw new Exception("Play mode required");
            var checks = new List<string>();
            void Check(bool condition, string label)
            {
                if (!condition)
                    throw new Exception(label);
                checks.Add(label);
            }
            app.ReturnToOpening();
            app.BeginScanning();
            app.Restart();
            var prepared = app.Prepared;
            Check(prepared != null && app.Layers.Shows(prepared) && app.Quests != null, "A field with quests is shown");
            // Exercise the phone's restart with no AR board placed on the editor's prepared field.
            var platform = typeof(HuntSession).GetProperty(nameof(HuntSession.Platform));
            var wasPlatform = app.Platform;
            try
            {
                platform.SetValue(app, new PhonePlatform(app));
                app.Restart();
                Check(
                    app.Round == null && app.Prepared == null && !app.Layers.Shows(prepared)
                        && app.Biomes == null && app.Objects == null && app.Quests == null,
                    "A failed restart clears the displayed field, its layers and quests together"
                );
            }
            finally
            {
                platform.SetValue(app, wasPlatform);
                app.Restart();
            }
            Check(app.Layers.Shows(app.Prepared) && app.Quests != null, "The next playable field has its own quests");
            app.StartRound();
            int frame = Time.frameCount;
            await Task.Delay(100);
            Check(Time.frameCount > frame, "Editor is advancing frames");
            var source = app.settings.CreateHuntSessionCopy();
            scope.Defer(() => source.ReleaseHuntSessionCopy());
            var snapshot = source.CreateHuntSessionCopy();
            scope.Defer(() => snapshot.ReleaseHuntSessionCopy());
            var owner = scope.Own(new GameObject("Board ownership verification"));
            {
                float speed = snapshot.normalSpeed;
                source.HuntTarget.hunt.normalSpeed = speed * 2;
                Check(snapshot.normalSpeed == speed, "Snapshot rules are isolated from source monster edits");
                var bound = snapshot.HuntTarget;
                snapshot.huntTarget = app.settings.testBoss;
                Check(
                    snapshot.HuntTarget == bound && snapshot.CreateHuntRules(4).Speed == speed,
                    "Changing selection cannot mix rules with an already-bound hunt model"
                );
                Check(
                    app.settings.HuntTarget == app.ActiveHuntMonster
                        && app.boardView.molePrefab == app.ActiveHuntMonster.prefab,
                    "Runtime model and rule settings share one hunt identity"
                );
                Check(
                    !UnityEditor.EditorUtility.IsPersistent(app.settings)
                        && !UnityEditor.EditorUtility.IsPersistent(app.ActiveHuntMonster.huntProfile),
                    "Runtime tuning does not write through to settings or monster assets"
                );
                var observations = new FloorObservationProcessor();
                var key = new Vector2Int(1, 1);
                Check(
                    !observations.Admit(key, 1, 2) && !observations.Admit(key, 1, 2),
                    "Duplicate cells in one frame cannot satisfy stability"
                );
                observations.BeginFrame();
                Check(observations.Admit(key, 1.1, 2), "A fresh second frame satisfies two-frame evidence");
                observations.BeginFrame();
                Check(!observations.Admit(key, 3, 2), "A long frame gap discards previous stability");
                observations.ClearEvidence();
                observations.BeginFrame();
                Check(!observations.Admit(key, 3.1, 2), "Scan rebase clears cell evidence");
                observations.Reset(app.settings);
                var pixels = new NativeArray<byte>(27, Allocator.Temp);
                try
                {
                    for (int i = 0; i < 9; i++)
                    {
                        pixels[i * 3] = 90;
                        pixels[i * 3 + 1] = 45;
                        pixels[i * 3 + 2] = 22;
                    }
                    observations.AnalyzeFrame(pixels, 3, 3, false, 0, app.settings);
                    var sample = FloorObservationProcessor.Sample(pixels, 3, 1, 1, out float spread);
                    Check(
                        spread == 0
                            && Mathf.Abs(sample.r - 90f / 255) < .00001f
                            && Mathf.Abs(observations.FrameMeans.y - 45f / 255) < .00001f,
                        "RGB buffer sampling and frame means preserve actual camera colour"
                    );
                    pixels[0] = 255;
                    FloorObservationProcessor.Sample(pixels, 3, 1, 1, out spread);
                    Check(spread > .6f, "Neighbour contrast remains available to reject mixed colour patches");
                    for (int i = 0; i < 27; i++)
                        pixels[i] = 0;
                    observations.AnalyzeFrame(pixels, 3, 3, false, 1, app.settings);
                    observations.AnalyzeFrame(pixels, 3, 3, false, 2 + app.settings.darkWarningSeconds, app.settings);
                    Check(observations.DarkWarning != null, "Sustained dark frames still trigger the delayed warning");
                }
                finally
                {
                    pixels.Dispose();
                }
                var correction = new FloorHeightCorrection(
                    null,
                    () => false,
                    () => true,
                    () => 0,
                    () => 10,
                    _ => { },
                    _ => { }
                );
                for (int i = 0; i < 12; i++)
                    correction.ObserveDepthHeight(.4f);
                correction.MarkFrame(Time.realtimeSinceStartupAsDouble - 20);
                Check(
                    correction.DepthFrames == 12 && correction.FollowReady,
                    "Stable delayed evidence becomes eligible"
                );
                correction.Invalidate();
                Check(
                    correction.DepthFrames == 0 && !correction.FollowReady,
                    "Disabling/resetting correction requires fresh evidence and delay"
                );
                var view = owner.AddComponent<BoardView>();
                foreach (var field in typeof(BoardView).GetFields())
                    if (field.FieldType == typeof(Material))
                        field.SetValue(view, field.GetValue(app.boardView));
                view.ConfigureTarget(app.ActiveHuntMonster);
                view.Initialize(app.Grid, true);
                view.SetHoles(app.Simulation.Navigation.Holes, 0, .1f);
                view.ShowPlacementPreview(Vector2.zero, .2f, true, true);
                view.Present(app.Simulation, true, .2f);
                var scanner = owner.AddComponent<ArFloorScanner>();
                scanner.Initialize(app);
                for (int x = 0; x < 4; x++)
                for (int z = 0; z < 4; z++)
                    scanner.Collected.Observe(new Vector3(x * .1f + .05f, 0, z * .1f + .05f), Color.gray, 1, 1);
                scanner.RefreshSnapshot();
                view.ShowScanProgress(scanner, true);
                Check(
                    owner.transform.Find("Accepted scan dots").GetComponent<MeshFilter>().sharedMesh.vertexCount > 0,
                    "Scan dots render accepted observations through the extracted view"
                );
                Check(
                    owner.transform.Find("Object placement preview").gameObject.activeSelf,
                    "Placement preview is visible"
                );
                view.ClearRound();
                Check(
                    !owner.transform.Find("Object placement preview").gameObject.activeSelf,
                    "Clearing the round hides placement preview"
                );
                view.SetDebug(false);
                view.SetDebug(true);
                var meshes = new List<Mesh>();
                var materials = new List<Material>();
                foreach (
                    var name in new[]
                    {
                        "PC observed floor",
                        "Debug floor cells - observed / movement only / excluded",
                        "Object placement preview",
                        "Accepted scan dots",
                    }
                )
                {
                    Transform part = null;
                    foreach (Transform child in owner.transform)
                        if (child.name == name)
                            part = child;
                    foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
                        if (filter.sharedMesh)
                            meshes.Add(filter.sharedMesh);
                    foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (
                            material
                            && !UnityEditor.EditorUtility.IsPersistent(material)
                            && !materials.Contains(material)
                        )
                            materials.Add(material);
                }
                Check(meshes.Count > 0 && materials.Count > 0, "Board creates owned floor and placement resources");
                Object.Destroy(owner);
                await Task.Delay(150);
                Check(meshes.TrueForAll(mesh => !mesh), "Destroying board releases generated floor meshes");
                Check(materials.TrueForAll(material => !material), "Destroying board releases generated materials");
                return new { passed = checks.Count, checks };
            }
        });
}
