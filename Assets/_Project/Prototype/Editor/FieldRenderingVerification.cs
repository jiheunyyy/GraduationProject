using System;
using System.Collections.Generic;
using System.Reflection;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MoleHunt.Prototype.Editor
{
    public static class FieldRenderingVerification
    {
        static int passed;
        static void Check(bool condition, string label)
        { if (!condition) throw new Exception("FAILED: " + label); passed++; }

        public static object Run()
        {
            passed = 0;
            var builder = new FloorGridBuilder(.1f);
            var point = new Vector3(.05f, .02f, .05f);
            for (int i = 0; i < 3; i++) builder.Observe(point, Color.gray, 1, 1, FloorMaterial.Stone, 1);
            var before = builder.Freeze(0, 0);
            builder.RebaseHeight(.03f);
            var after = builder.Freeze(0, 0); int cell = after.Index(new Vector2(.05f, .05f));
            Check(Mathf.Abs(after[cell].Height + .01f) < .0001f, "Height changes to new board coordinates");
            Check(after[cell].DirectMaterial == FloorMaterial.Stone && before.ObservedCount == after.ObservedCount, "Rebase preserves votes and observed area");
            Check(Mathf.Abs(before[before.Index(new Vector2(.05f,.05f))].Height - .02f) < .0001f, "Published snapshot remains immutable");
            Check(!GrayWorldBalance.IsReference(new Color(.5f,.25f,.1f)), "Brown floor cannot become a grey reference");
            Check(!GrayWorldBalance.IsReference(Color.white) && !GrayWorldBalance.IsReference(Color.black), "Clipped and dark pixels rejected");
            var balance = new GrayWorldBalance { UpdateRate = 1 };
            balance.UpdateReferences(new Vector3(50, 48, 45), 100, 500);
            Check(balance.Gains.x >= .9f && balance.Gains.z <= 1.1f, "Correction is bounded");
            balance.UpdateReferences(Vector3.one, 1, 500);
            Check(balance.Gains == Vector3.one, "Insufficient references recover neutral gains");
            var scannerRoot = new GameObject("Depth stability verification");
            try
            {
                var scanner = scannerRoot.AddComponent<ArFloorScanner>();
                var observe = typeof(ArFloorScanner).GetMethod("ObserveDepthHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                var frames = typeof(ArFloorScanner).GetField("depthFloorFrames", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < 20; i++) observe.Invoke(scanner, new object[] { .2f + .02f * i });
                Check((int)frames.GetValue(scanner) < 10, "Slow cumulative drift cannot pass relocation stability");
                for (int i = 0; i < 12; i++) observe.Invoke(scanner, new object[] { .8f + (i % 2) * .01f });
                Check((int)frames.GetValue(scanner) >= 10, "Settled floor with small jitter recovers stability after a jump");
            }
            finally { UnityEngine.Object.DestroyImmediate(scannerRoot); }
            var scaleFor = typeof(FieldPerformance).GetMethod("RenderScaleFor", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (float baseline in new[] { .3f, .5f, 1f })
                for (int level = 0; level < 3; level++)
                {
                    float scale = (float)scaleFor.Invoke(null, new object[] { baseline, level });
                    Check(scale <= baseline && scale >= Mathf.Min(.5f, baseline), "Quality scale stays within baseline and safe floor");
                }
            var quality = new FieldQualityState();
            quality.Sample(0, .2f, 90, 5); Check(quality.Level == 0, "One slow sample does not degrade quality");
            quality.Sample(0, .2f, 90, 5); Check(quality.Level == 1, "Sustained overload reduces visual cost");
            quality.Sample(3, float.NaN, 33, 5); Check(quality.Level == 2, "Severe OS thermal status immediately limits cost");
            for (int i=0;i<8;i++) quality.Sample(0,.2f,33,5);
            Check(quality.Level == 2, "Quality recovery waits for sustained cooling");
            quality.Sample(0,.2f,33,5); Check(quality.Level == 1, "Recovery moves one step after 45 seconds");
            quality.Sample(0,1.1f,33,5); Check(quality.Level == 2, "Headroom predicts thermal pressure even at normal FPS");
            quality.ResetEvidence(); quality.Sample(0,.2f,33,5);
            Check(quality.Level == 2, "Pause clears recovery evidence without prematurely restoring quality");
            foreach (var name in new[] { "MoleHunt/BiomeGround", "MoleHunt/ContactShadow" })
            {
                var shader = Shader.Find(name);
                Check(shader && !ShaderUtil.ShaderHasError(shader), "Shader compiles: " + name);
            }
            return new { passed };
        }

        public static object Live()
        {
            if (!Application.isPlaying) throw new Exception("Play mode required");
            passed = 0;
            var root = new GameObject("Rendering verification");
            var settings = ScriptableObject.CreateInstance<PrototypeSettings>();
            var definition = ScriptableObject.CreateInstance<BiomeDefinition>();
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
                frame.Invoke(lighting, new object[] { new ARCameraFrameEventArgs { lightEstimation = new ARLightEstimationData {
                    mainLightDirection = Vector3.down, mainLightColor = Color.red, averageMainLightBrightness = 1 } } });
                var age = (FieldLightingState)typeof(FieldLighting).GetField("brightnessAge", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(lighting);
                age.Estimate(Time.realtimeSinceStartupAsDouble - 10);
                lighting.Enabled = true;
                Check(!lighting.EstimatedBrightness.HasValue && lighting.EstimatedDirection.HasValue, "Fresh direction cannot keep stale brightness alive");
                Check(Mathf.Abs(lighting.AppliedIntensity-settings.defaultLightIntensity)<.001f, "Expired brightness uses readable fallback");
                frame.Invoke(lighting, new object[] { new ARCameraFrameEventArgs { lightEstimation = new ARLightEstimationData { averageMainLightBrightness = float.NaN } } });
                lighting.Enabled = true;
                Check(!lighting.EstimatedBrightness.HasValue, "Invalid AR estimate rejected");
                lighting.SetQuality(2);
                Check(root.GetComponentInChildren<Light>().shadows == LightShadows.None, "Hot quality disables realtime shadows");
                var b = new FloorGridBuilder(.1f);
                for(int x=0;x<12;x++) for(int z=0;z<12;z++) b.Observe(new Vector3(x*.1f+.05f,0,z*.1f+.05f),Color.gray,1,1);
                var grid=b.Freeze(0,0); var cells=new List<int>();

                for(int i=0;i<grid.Count;i++) if(grid[i].Observed) cells.Add(i);
                definition.decorations = new[] { new GameObject("Verification decoration") }; definition.decorationSpacing=1;
                var view=root.AddComponent<BiomeView>(); view.Initialize();
                var layout=BiomeLayout.Manual(grid,cells,0,new[]{definition});
                view.Show(grid,layout,.01f,true);
                var mesh=root.GetComponentInChildren<MeshFilter>().sharedMesh;
                Check(mesh.uv.Length==mesh.vertexCount && mesh.uv2.Length==mesh.vertexCount, "Boundary data exists on every vertex");
                var edgeData=new List<Vector4>(); mesh.GetUVs(1,edgeData);
                Check(edgeData.Exists(v=>v==Vector4.zero), "Interior cells do not feather internal seams");
                int high=root.GetComponentsInChildren<Transform>().Length;
                view.SetQuality(2); Check(root.GetComponentsInChildren<Transform>().Length<high, "Quality reduces decoration visibility");
                Check(layout.CopyCells().Length==grid.Count && view.DrawnPatches==1, "Quality preserves biome gameplay area");
                lighting.SetGrid(grid);
                lighting.SetQuality(2);
                Check(!lighting.ShadowReceiverVisible, "Hot quality hides shadow receiver immediately");
                lighting.SetQuality(0);
                Check(lighting.ShadowReceiverVisible, "Recovered quality restores shadow receiver immediately");
                var light = root.GetComponentInChildren<Light>();
                var rotation = Quaternion.Euler(17, 42, 8);
                light.transform.rotation = rotation; light.color = Color.cyan; light.intensity = .123f;
                var probe = RenderSettings.ambientProbe; probe[0, 0] = .314f;
                RenderSettings.ambientProbe = probe;
                for (int level = 2; level >= 0; level--)
                {
                    lighting.SetQuality(level);
                    Check(Quaternion.Angle(light.transform.rotation, rotation) < .001f && light.color == Color.cyan
                        && Mathf.Abs(light.intensity - .123f) < .00001f, "Quality preserves applied light rotation, color and intensity");
                    bool unchanged = true;
                    var actual = RenderSettings.ambientProbe;
                    for (int c = 0; c < 3; c++) for (int i = 0; i < 9; i++) unchanged &= actual[c, i] == probe[c, i];
                    Check(unchanged, "Quality preserves ambient probe");
                }
                lighting.Enabled = false; lighting.SetQuality(0);
                Check(!lighting.ShadowReceiverVisible, "Quality cannot enable a disabled light receiver");
                lighting.Enabled = true; lighting.enabled = false; lighting.SetQuality(0);
                Check(!lighting.ShadowReceiverVisible, "Quality cannot revive receiver after OnDisable");
                var owner=new GameObject("Visible object"); owner.transform.SetParent(root.transform);
                ContactShadow.Attach(owner,root.transform,.2f,.01f);
                var shadow=root.transform.Find("Contact shadow"); owner.SetActive(false);
                Check(shadow && !shadow.gameObject.activeSelf,"Hidden owner cannot reveal itself with contact shadow");
                return new { passed };
            }
            finally
            {
                if(definition.decorations != null) foreach(var d in definition.decorations) UnityEngine.Object.Destroy(d);
                UnityEngine.Object.Destroy(root); UnityEngine.Object.Destroy(settings); UnityEngine.Object.Destroy(definition);
            }
        }
    }
}
