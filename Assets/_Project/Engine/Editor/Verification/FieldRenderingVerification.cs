using System;
using System.Collections.Generic;
using System.Reflection;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ArHunt.Editor
{
    public static class FieldRenderingVerification
    {
        static int passed;

        static void Check(bool condition, string label)
        {
            if (!condition)
                throw new Exception("FAILED: " + label);
            passed++;
        }

        public static object Run()
        {
            passed = 0;
            var builder = new FloorGridBuilder(.1f);
            var point = new Vector3(.05f, .02f, .05f);
            for (int i = 0; i < 3; i++)
                builder.Observe(point, Color.gray, 1, 1, FloorMaterial.Stone, 1);
            var before = builder.Freeze(0, 0);
            builder.RebaseHeight(.03f);
            var after = builder.Freeze(0, 0);
            int cell = after.Index(new Vector2(.05f, .05f));
            Check(Mathf.Abs(after[cell].Height + .01f) < .0001f, "Height changes to new board coordinates");
            Check(
                after[cell].DirectMaterial == FloorMaterial.Stone
                    && before.PlayableCellCount == after.PlayableCellCount,
                "Rebase preserves votes and observed area"
            );
            Check(
                Mathf.Abs(before[before.Index(new Vector2(.05f, .05f))].Height - .02f) < .0001f,
                "Published snapshot remains immutable"
            );
            Check(
                Mathf.Abs(before.SurfaceHeight(new Vector2(.09f, .05f)) - .02f) < .0001f
                    && Mathf.Abs(after.SurfaceHeight(new Vector2(.05f, .05f)) + .01f) < .0001f,
                "Visuals use local ground after a rebase and preserve height at an observed edge"
            );
            Check(after.SurfaceHeight(new Vector2(9, 9)) == 0, "Unknown ground falls back to the board");
            Check(
                !GrayWorldBalance.IsReference(new Color(.5f, .25f, .1f)),
                "Brown floor cannot become a grey reference"
            );
            Check(
                !GrayWorldBalance.IsReference(Color.white) && !GrayWorldBalance.IsReference(Color.black),
                "Clipped and dark pixels rejected"
            );
            var balance = new GrayWorldBalance { UpdateRate = 1 };
            balance.UpdateReferences(new Vector3(50, 48, 45), 100, 500);
            Check(balance.Gains.x >= .9f && balance.Gains.z <= 1.1f, "Correction is bounded");
            balance.UpdateReferences(Vector3.one, 1, 500);
            Check(balance.Gains == Vector3.one, "Insufficient references recover neutral gains");
            var correction = new FloorHeightCorrection(
                null,
                () => false,
                () => true,
                () => 0,
                () => 0,
                _ => { },
                _ => { }
            );
            for (int i = 0; i < 20; i++)
                correction.ObserveDepthHeight(.2f + .02f * i);
            Check(correction.DepthFrames < 10, "Slow cumulative drift cannot pass relocation stability");
            for (int i = 0; i < 12; i++)
                correction.ObserveDepthHeight(.8f + (i % 2) * .01f);
            Check(correction.DepthFrames >= 10, "Settled floor with small jitter recovers stability after a jump");
            var measurement = new FieldLightingState { Enabled = true };
            measurement.Begin();
            Check(measurement.Mode == FieldLightingMode.Collecting, "Scan begins collecting");
            Check(!measurement.Observe(float.NaN, new Color(float.NaN, 1, 1), 1, 0, true), "Invalid values rejected");
            Check(!measurement.Observe(.5f, Color.white, 1, 0, false), "Untracked samples rejected");
            Check(measurement.Observe(.5f, Color.white, 1, 0, true), "Valid frame collected");
            Check(!measurement.Observe(.8f, Color.white, 1, 1, true), "Duplicate frame rejected");
            for (int i = 1; i <= 20; i++)
                measurement.Observe(i == 10 ? 1 : .5f, Color.white, i + 1, i * .21, true);
            Check(
                measurement.Summary().Contains("median=0.500") && measurement.Summary().Contains("usable"),
                "Median tolerates one outlier and sufficient duration"
            );
            measurement.Lock();
            string snapshot = measurement.Snapshot;
            int count = measurement.Count;
            Check(
                measurement.Mode == FieldLightingMode.CalibratedLocked,
                "Measurement locks the calibrated scan snapshot"
            );
            Check(!measurement.Observe(0, Color.red, 100, 20, true), "Locked scan ignores new estimates");
            measurement.Pause(true, 20);
            measurement.Pause(false, 200);
            measurement.Lock();
            Check(
                measurement.Snapshot == snapshot && measurement.Count == count,
                "Locked snapshot survives pause and duplicate confirmation"
            );
            measurement.Unlock();
            Check(measurement.Count == count && measurement.Collecting, "Back to same scan keeps evidence");
            measurement.Pause(true, 201);
            measurement.Pause(false, 202);
            Check(!measurement.Observe(.5f, Color.white, 101, 203, true), "Resume waits for exposure to settle");
            Check(measurement.Observe(.5f, Color.white, 102, 205, true), "Short pause resumes existing collection");
            measurement.Pause(true, 206);
            measurement.Pause(false, 240);
            Check(measurement.Count == 0, "Long pre-confirmation pause clears old room evidence");
            measurement.Begin();
            measurement.Lock();
            Check(measurement.Snapshot.Contains("insufficient"), "Empty scan locks a neutral fallback");
            measurement.Begin();
            measurement.Pause(true, 0);
            measurement.Lock();
            measurement.Pause(false, 1);
            measurement.Pause(false, 3);
            measurement.Unlock();
            Check(
                !measurement.Observe(.5f, Color.white, 1, 2, true),
                "Resume after pause-then-lock still waits for exposure"
            );
            Check(
                measurement.Observe(.5f, Color.white, 2, 4, true),
                "Pause then lock then resume cannot leave collection permanently paused"
            );
            var culture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                Check(
                    measurement.Summary().Contains("median=0.500"),
                    "Measurement logs use invariant decimal separators"
                );
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = culture;
            }
            measurement.Begin();
            for (int i = 0; i < 1000; i++)
                measurement.Observe(.5f, Color.white, i, i * .21, true);
            Check(
                measurement.Count <= 100 && measurement.Summary().Contains("interval="),
                "Long scans keep bounded storage with decimation"
            );
            measurement.Begin();
            for (int i = 0; i < 12; i++)
                measurement.Observe(0, null, i, i * .21, true);
            Check(
                measurement.Summary().Contains("zero-median") && measurement.Summary().Contains("color[n=0"),
                "Zero brightness is recorded without division by zero; channels are independent"
            );
            var quality = new FieldQualityState();
            quality.Sample(0, .2f, 90, 5);
            Check(quality.Level == 0, "One slow sample does not degrade quality");
            quality.Sample(0, .2f, 90, 5);
            Check(quality.Level == 1, "Sustained overload reduces visual cost");
            quality.Sample(3, float.NaN, 33, 5);
            Check(quality.Level == 2, "Severe OS thermal status immediately limits cost");
            for (int i = 0; i < 8; i++)
                quality.Sample(0, .2f, 33, 5);
            Check(quality.Level == 2, "Quality recovery waits for sustained cooling");
            quality.Sample(0, .2f, 33, 5);
            Check(quality.Level == 1, "Recovery moves one step after 45 seconds");
            quality.Sample(0, 1.1f, 33, 5);
            Check(quality.Level == 2, "Headroom predicts thermal pressure even at normal FPS");
            quality.ResetEvidence();
            quality.Sample(0, .2f, 33, 5);
            Check(quality.Level == 2, "Pause clears recovery evidence without prematurely restoring quality");
            BiomeGeometry();
            foreach (var name in new[] { "ArHunt/BiomeGround", "ArHunt/ContactShadow" })
            {
                var shader = Shader.Find(name);
                Check(shader && !ShaderUtil.ShaderHasError(shader), "Shader compiles: " + name);
            }
            return new { passed };
        }

        static void BiomeGeometry()
        {
            var builder = new FloorGridBuilder(.1f);
            for (int x = 0; x < 6; x++)
            for (int z = 0; z < 6; z++)
                builder.Observe(new Vector3(x * .1f + .05f, 0, z * .1f + .05f), Color.white, 1, 1);
            var grid = builder.Freeze(0, 0);
            var shapes = new Func<int, int, bool>[]
            {
                (x, z) => x == 2 && z == 2, // isolated cell
                (x, z) => x >= 1 && x <= 4 && z >= 1 && z <= 4, // square
                (x, z) => x <= z, // consecutive staircase
                (x, z) => !(x >= 2 && x <= 3 && z >= 2 && z <= 3), // excluded hole
                (x, z) => x == 2, // narrow strip
            };
            for (int shape = 0; shape < shapes.Length; shape++)
            {
                var inside = shapes[shape];
                bool Outside(int x, int z) => x < 0 || z < 0 || x >= grid.Width || z >= grid.Depth || !inside(x, z);
                bool Include(int i) => !Outside(i % grid.Width, i / grid.Width);
                var mesh = BiomeView.BuildSurfaceMesh("Contour verification", grid, Include, .01f, Outside);
                try
                {
                    var v = mesh.vertices;
                    var triangles = mesh.triangles;
                    var uv = mesh.uv;
                    var local = new List<Vector2>();
                    mesh.GetUVs(2, local);
                    float area = 0;
                    bool valid = true,
                        contained = true;
                    int diagonalEdges = 0,
                        cells = 0;
                    for (int i = 0; i < grid.Count; i++)
                        if (Include(i))
                            cells++;
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Vector3 a = v[triangles[i]],
                            b = v[triangles[i + 1]],
                            c = v[triangles[i + 2]];
                        float twice = Vector3.Cross(b - a, c - a).y;
                        valid &= twice > .000001f;
                        area += twice * .5f;
                        // Sample triangle interiors: no new surface may cover excluded cells or burrows.
                        for (int u = 1; u < 5; u++)
                        for (int w = 1; w < 6 - u; w++)
                        {
                            var p = a * (u / 6f) + b * (w / 6f) + c * (1 - (u + w) / 6f);
                            int cell = grid.Index(new Vector2(p.x, p.z));
                            contained &= cell >= 0 && Include(cell);
                        }
                        for (int j = 0; j < 3; j++)
                        {
                            var d = v[triangles[i + j]] - v[triangles[i + (j + 1) % 3]];
                            if (
                                Mathf.Abs(Mathf.Abs(d.x) - grid.CellSize) < .00001f
                                && Mathf.Abs(Mathf.Abs(d.z) - grid.CellSize) < .00001f
                            )
                                diagonalEdges++;
                        }
                    }
                    Check(valid && contained, $"Contour {shape}: upward nonzero triangles stay inside gameplay cells");
                    Check(
                        area >= cells * .01f * .499f && area <= cells * .01f + .00001f,
                        $"Contour {shape}: inward clipping preserves at least half the surface, including tips"
                    );
                    bool aligned = uv.Length == v.Length && local.Count == v.Length;
                    for (int i = 0; i < v.Length; i++)
                        aligned &=
                            Vector2.Distance(uv[i], new Vector2(v[i].x, v[i].z)) < .00001f
                            && local[i].x >= 0
                            && local[i].x <= 1
                            && local[i].y >= 0
                            && local[i].y <= 1;
                    Check(
                        aligned,
                        $"Contour {shape}: continuous world texture coordinates and bounded cell coordinates"
                    );
                    if (shape == 1)
                        Check(Mathf.Abs(area - .14f) < .00001f, "Four square corners become real diagonal triangles");
                    if (shape == 2)
                        Check(diagonalEdges >= 3, "Staircase contains full-cell diagonal connections");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
        }

        public static object Live()
        {
            if (!Application.isPlaying)
                throw new Exception("Play mode required");
            passed = 0;
            var root = new GameObject("Rendering verification");
            var settings = ScriptableObject.CreateInstance<GameSettings>();
            var definition = ScriptableObject.CreateInstance<BiomeDefinition>();
            var originalMode = RenderSettings.ambientMode;
            var originalProbe = RenderSettings.ambientProbe;
            try
            {
                settings.fieldLightingEnabled = true;
                var lighting = root.AddComponent<FieldLighting>();
                lighting.SetQuality(2);
                Check(!lighting.ShadowReceiverVisible, "Quality before initialization is safe");
                lighting.Initialize(settings, null, root.transform);
                lighting.SetQuality(0);
                Check(!lighting.ShadowReceiverVisible, "Quality without a receiver mesh stays hidden");
                var frame = typeof(FieldLighting).GetMethod("OnFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                frame.Invoke(
                    lighting,
                    new object[]
                    {
                        new ARCameraFrameEventArgs
                        {
                            lightEstimation = new ARLightEstimationData
                            {
                                mainLightDirection = Vector3.down,
                                mainLightColor = Color.red,
                                averageMainLightBrightness = 1,
                            },
                        },
                    }
                );
                var originalRotation = root.GetComponentInChildren<Light>().transform.rotation;
                lighting.Enabled = true;
                Check(
                    Quaternion.Angle(root.GetComponentInChildren<Light>().transform.rotation, originalRotation) < .001f,
                    "AR direction does not rotate the fixed field light"
                );
                Check(
                    Mathf.Abs(lighting.AppliedIntensity - settings.defaultLightIntensity) < .001f,
                    "Unstable estimate keeps readable baseline"
                );
                frame.Invoke(
                    lighting,
                    new object[]
                    {
                        new ARCameraFrameEventArgs
                        {
                            lightEstimation = new ARLightEstimationData
                            {
                                averageMainLightBrightness = float.NaN,
                                ambientSphericalHarmonics = new UnityEngine.Rendering.SphericalHarmonicsL2(),
                            },
                        },
                    }
                );
                lighting.Enabled = true;
                Check(
                    RenderSettings.ambientMode == originalMode && RenderSettings.ambientProbe.Equals(originalProbe),
                    "AR probe cannot replace scene ambient lighting"
                );
                lighting.BeginScanMeasurement();
                Check(
                    lighting.Mode == FieldLightingMode.Default && lighting.MeasurementStatus.Contains("측정 미지원"),
                    "PC without an AR camera reports fixed lighting rather than collecting"
                );
                var collect = typeof(FieldLighting).GetMethod(
                    "CollectFrame",
                    BindingFlags.Instance | BindingFlags.NonPublic
                );
                for (int i = 0; i < 12; i++)
                    collect.Invoke(
                        lighting,
                        new object[]
                        {
                            new ARCameraFrameEventArgs
                            {
                                timestampNs = i,
                                lightEstimation = new ARLightEstimationData
                                {
                                    averageBrightness = .9f,
                                    colorCorrection = new Color(1.1f, .95f, 1),
                                },
                            },
                            i * .21,
                            true,
                        }
                    );
                lighting.LockMeasurement();
                float fixedIntensity = lighting.AppliedIntensity;
                Color fixedColor = lighting.AppliedColor;
                Check(
                    Mathf.Abs(fixedIntensity - settings.defaultLightIntensity * 1.12f) < .001f && fixedColor.g < 1,
                    "Stable scan applies bounded brightness and tint"
                );
                Check(
                    lighting.State.Locked && lighting.MeasurementSummary.Contains("median=0.900"),
                    "Component confirmation snapshots collected statistics"
                );
                lighting.State.Observe(0, Color.red, 100, 100, true);
                lighting.Enabled = true;
                Check(
                    lighting.AppliedIntensity == fixedIntensity && lighting.AppliedColor == fixedColor,
                    "Locked calibration ignores later camera changes"
                );
                lighting.ResumeScanMeasurement();
                Check(lighting.State.Count == 12 && !lighting.State.Locked, "Component back-to-scan preserves samples");
                lighting.BeginScanMeasurement();
                Check(lighting.State.Count == 0, "Component new scan clears evidence");
                lighting.SetQuality(2);
                Check(
                    root.GetComponentInChildren<Light>().shadows == LightShadows.None,
                    "Hot quality disables realtime shadows"
                );
                var b = new FloorGridBuilder(.1f);
                for (int x = 0; x < 12; x++)
                for (int z = 0; z < 12; z++)
                    b.Observe(new Vector3(x * .1f + .05f, 0, z * .1f + .05f), Color.gray, 1, 1);
                var grid = b.Freeze(0, 0);
                var cells = new List<int>();

                for (int i = 0; i < grid.Count; i++)
                    if (grid[i].Observed)
                        cells.Add(i);
                definition.decorations = new[] { new GameObject("Verification decoration") };
                definition.decorationSpacing = 1;
                var view = root.AddComponent<BiomeView>();
                view.Initialize();
                var layout = BiomeLayout.Manual(grid, cells, 0, new[] { definition });
                view.Show(grid, layout, .01f, true);
                var mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
                Check(
                    mesh.uv.Length == mesh.vertexCount && mesh.uv2.Length == mesh.vertexCount,
                    "Boundary data exists on every vertex"
                );
                var edgeData = new List<Vector4>();
                mesh.GetUVs(1, edgeData);
                Check(edgeData.Exists(v => v == Vector4.zero), "Interior cells do not feather internal seams");
                int high = root.GetComponentsInChildren<Transform>().Length;
                view.SetQuality(2);
                Check(root.GetComponentsInChildren<Transform>().Length < high, "Quality reduces decoration visibility");
                Check(
                    layout.CopyCells().Length == grid.Count && view.DrawnPatches == 1,
                    "Quality preserves biome gameplay area"
                );
                lighting.SetGrid(grid);
                lighting.SetQuality(2);
                Check(!lighting.ShadowReceiverVisible, "Hot quality hides shadow receiver immediately");
                lighting.SetQuality(0);
                Check(lighting.ShadowReceiverVisible, "Recovered quality restores shadow receiver immediately");
                var light = root.GetComponentInChildren<Light>();
                var rotation = Quaternion.Euler(17, 42, 8);
                light.transform.rotation = rotation;
                light.color = Color.cyan;
                light.intensity = .123f;
                var probe = RenderSettings.ambientProbe;
                probe[0, 0] = .314f;
                RenderSettings.ambientProbe = probe;
                for (int level = 2; level >= 0; level--)
                {
                    lighting.SetQuality(level);
                    Check(
                        Quaternion.Angle(light.transform.rotation, rotation) < .001f
                            && light.color == Color.cyan
                            && Mathf.Abs(light.intensity - .123f) < .00001f,
                        "Quality preserves applied light rotation, color and intensity"
                    );
                    bool unchanged = true;
                    var actual = RenderSettings.ambientProbe;
                    for (int c = 0; c < 3; c++)
                    for (int i = 0; i < 9; i++)
                        unchanged &= actual[c, i] == probe[c, i];
                    Check(unchanged, "Quality preserves ambient probe");
                }
                lighting.Enabled = false;
                lighting.SetQuality(0);
                Check(!lighting.ShadowReceiverVisible, "Quality cannot enable a disabled light receiver");
                lighting.Enabled = true;
                lighting.enabled = false;
                lighting.SetQuality(0);
                Check(!lighting.ShadowReceiverVisible, "Quality cannot revive receiver after OnDisable");
                var owner = new GameObject("Visible object");
                owner.transform.SetParent(root.transform);
                ContactShadow.Attach(owner, root.transform, .2f, .01f);
                var shadow = root.transform.Find("Contact shadow");
                owner.SetActive(false);
                Check(shadow && !shadow.gameObject.activeSelf, "Hidden owner cannot reveal itself with contact shadow");
                return new { passed };
            }
            finally
            {
                RenderSettings.ambientMode = originalMode;
                RenderSettings.ambientProbe = originalProbe;
                if (definition.decorations != null)
                    foreach (var d in definition.decorations)
                        UnityEngine.Object.Destroy(d);
                UnityEngine.Object.Destroy(root);
                UnityEngine.Object.Destroy(settings);
                UnityEngine.Object.Destroy(definition);
            }
        }
    }
}
