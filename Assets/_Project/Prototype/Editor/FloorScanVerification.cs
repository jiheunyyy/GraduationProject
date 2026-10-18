using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    public static class FloorScanVerification
    {
        static readonly List<string> checks = new List<string>();
        public static string Status { get; private set; } = "idle";
        static void Check(bool value, string name) { if (!value) throw new Exception(name); checks.Add(name); }
        public static object Run()
        {
            checks.Clear();
            var b = new FloorGridBuilder(.1f);
            Check(!b.Observe(Vector3.zero, Color.red, .6f, 1), "low observation confidence rejected");
            Check(!b.Observe(Vector3.zero, Color.red, 1, .5f), "low color confidence rejected");
            Check(!b.Observe(new Vector3(0, .051f, 0), Color.red, 1, 1), "different floor level rejected");
            Check(b.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1), "small threshold height merged");
            b.Observe(new Vector3(.06f, .02f, .06f), Color.red, 1, 1);
            Check(b.ObservedCount == 1, "repeated floor frames do not inflate area");
            var grid = b.Freeze(1);
            Check(grid.IsWalkable(new Vector2(1.05f, .05f)), "one metre movement halo included");
            Check(!grid.IsWalkable(new Vector2(.85f, .85f)), "square corner outside Euclidean halo excluded");
            b.Observe(new Vector3(3.05f, 0, .05f), Color.blue, 1, 1);
            var rooms = b.Freeze(1);
            Check(rooms.ObservedCount == 2 && Mathf.Abs(rooms.ObservedArea - .02f) < .0001f, "separate rooms union counts only observations");
            Check(!rooms.IsWalkable(new Vector2(1.55f, .05f)), "unscanned distant gap remains blocked");
            Check(grid.ObservedCount == 1, "frozen board independent of new scan observations");
            Check(rooms.MaterialAt(new Vector2(.15f, .05f)) == FloorMaterial.Earth, "unobserved movement cells default Earth");
            var virtualGrid = rooms.WithVirtualMaterials();
            Check(virtualGrid.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Water && rooms.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Earth, "virtual map does not alter source observations");
            Check(FloorMaterials.Virtual(new Vector2(-1, 0)) == FloorMaterial.Stone, "negative virtual coordinate wraps correctly");
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
                Check(FloorMaterials.Classify(FloorMaterials.Tint(m), .22f, .65f, 220, 0, 120, 40) == m, "color classification " + m);
            Check(FloorMaterials.Classify(Color.HSVToRGB(300f / 360, 1, 1), .22f, .65f, 220, 0, 120, 40, 5) == FloorMaterial.Brick,
                "unlisted hue selects closest material");
            Check(FloorMaterials.Classify(Color.HSVToRGB(290f / 360, 1, 1), .22f, .65f, 220, 0, 120, 40, 5) == FloorMaterial.Earth,
                "ambiguous hue falls back to Earth");
            var rule = new PrototypeColorRule(.22f, .65f, 220, 0, 120, 40, 5);
            var grey = new Color(200 / 255f, 200 / 255f, 195 / 255f);
            Check(FloorMaterials.Explain(grey, rule, out string why) == FloorMaterial.Sand && why.Contains("무채색") && why.Contains("모래"),
                "bright neutral floor explains the colour rule (Sand)");
            Check(FloorMaterials.Explain(new Color(.25f, .25f, .27f), rule, out why) == FloorMaterial.Stone && why.Contains("어두움"),
                "dark neutral floor explains the colour rule (Stone)");
            Check(FloorMaterials.Explain(Color.HSVToRGB(290f / 360, 1, 1), rule, out why) == FloorMaterial.Earth && why.Contains("경계"),
                "ambiguous hue reason is reported");
            Check(FloorMaterials.Rgb(grey) == "RGB(200, 200, 195)", "logged RGB uses 0-255 camera values");
            var colored = new FloorGridBuilder(.1f);
            colored.Observe(new Vector3(.05f, 0, .05f), Color.red, 1, 1,
                FloorMaterials.Classify(Color.red, .22f, .65f, 220, 0, 120, 40, 5));
            var coloredGrid = colored.Freeze(1);
            Check(coloredGrid.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Brick,
                "classified observed material reaches gameplay grid");
            Check(coloredGrid.MaterialAt(new Vector2(.15f, .05f)) == FloorMaterial.Earth,
                "colored observation does not color unobserved halo");
            var display = Matrix4x4.zero; display.m10 = 1; display.m01 = -1; display.m21 = 1;
            Check((DepthObjectDetector.ImageUv(display, new Vector2(.2f, .3f)) - new Vector2(.3f, .8f)).magnitude < .0001f, "ARCore row-vector rotation and translation");
            var frame = new BoardFrame(new Vector3(4, .03f, -2), 70);
            var point = new Vector3(1, .04f, 2);
            Check((frame.ToLocal(frame.ToWorld(point)) - point).magnitude < .0001f, "anchor yaw and translation round trip");
            var projection = Matrix4x4.Perspective(60, 1.5f, .1f, 100);
            var viewport = new Vector2(.2f, .65f);
            var cameraPoint = DepthObjectDetector.CameraPoint(projection.inverse, viewport, 2);
            var clip = projection * new Vector4(cameraPoint.x, cameraPoint.y, -cameraPoint.z, 1);
            var restored = new Vector2(clip.x / clip.w * .5f + .5f, clip.y / clip.w * .5f + .5f);
            Check((restored - viewport).magnitude < .0001f, "depth projection returns original viewport pixel");

            // Colours logged on the phone (camera renders green as teal; near-black gets noisy saturation).
            var phone = new PrototypeColorRule(.22f, .65f, 220, 0, 120, 40, 5);
            Check(FloorMaterials.Explain(new Color(83 / 255f, 106 / 255f, 89 / 255f), phone, out _) == FloorMaterial.Grass, "logged muted green is grass");
            Check(FloorMaterials.Explain(new Color(53 / 255f, 89 / 255f, 95 / 255f), phone, out _) == FloorMaterial.Grass
                && FloorMaterials.Explain(new Color(55 / 255f, 86 / 255f, 92 / 255f), phone, out _) == FloorMaterial.Grass,
                "phone teal-tinted green RGB(53,89,95) is grass, not water");
            Check(FloorMaterials.Explain(new Color(45 / 255f, 50 / 255f, 60 / 255f), phone, out _) == FloorMaterial.Stone
                && FloorMaterials.Explain(new Color(27 / 255f, 39 / 255f, 43 / 255f), phone, out _) == FloorMaterial.Stone
                && FloorMaterials.Explain(new Color(.02f, .14f, .10f), phone, out _) == FloorMaterial.Stone,
                "near-black (RGB(45,50,60), board mean RGB(27,39,43)) is stone, not water");
            Check(FloorMaterials.Explain(new Color(40 / 255f, 80 / 255f, 180 / 255f), phone, out _) == FloorMaterial.Water
                && FloorMaterials.Explain(new Color(40 / 255f, 90 / 255f, 115 / 255f), phone, out _) == FloorMaterial.Water
                && FloorMaterials.Explain(Color.blue, phone, out _) == FloorMaterial.Water, "clearly blue colours stay water");
            Check(FloorMaterials.Explain(Color.gray, phone, out _) == FloorMaterial.Stone && FloorMaterials.Explain(new Color(.8f, .8f, .79f), phone, out _) == FloorMaterial.Sand,
                "neutral grey/white unchanged");

            // Hole layout on real scans: regular gaps and small separate patches.
            var gappy = new FloorGridBuilder(.1f);
            for (int x = 0; x < 25; x++) for (int z = 0; z < 25; z++)
                if (x % 5 != 0 && z % 5 != 0) gappy.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var gappyGrid = gappy.Freeze(1);
            Check(HoleLayout.TryCreate(gappyGrid, 3, .3f, 2, .4f, .3f, 17, 120) == null, "strict layout rejects a scan with regular gaps");
            bool allSeeds = true;
            for (int seed = 0; seed < 12; seed++)
            {
                var holes = HoleLayout.TryCreatePlayable(gappyGrid, 3, .3f, 2, .1f, .4f, .3f, seed, 120, out _);
                if (holes == null) { allSeeds = false; break; }
                foreach (var hole in holes) if (!gappyGrid[gappyGrid.Index(hole)].Observed) allSeeds = false;
            }
            Check(allSeeds, "4 square metres with regular scan gaps starts for 12 seeds, holes only on observed cells");
            foreach (bool separated in new[] { false, true })
            {
                var patches = new FloorGridBuilder(.1f);
                var centres = new[] { Vector2.zero, new Vector2(separated ? 5 : 1.3f, 0), new Vector2(0, separated ? 5 : 1.3f) };
                foreach (var c in centres) for (int x = 0; x < 4; x++) for (int z = 0; z < 4; z++)
                    patches.Observe(new Vector3(c.x + (x + .5f) * .1f, 0, c.y + (z + .5f) * .1f), Color.gray, 1, 1);
                var holes = HoleLayout.TryCreatePlayable(patches.Freeze(1), 5, .3f, 2, .1f, .4f, .3f, 17, 20, out _);
                Check(separated ? holes == null : holes != null && holes.Length == 3,
                    separated ? "disconnected patches remain rejected" : "fits three holes when five cannot fit");
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
        public static string BeginLive() { Status = "running"; _ = Live(); return Status; }
        static async Task Live()
        {
            GameObject go = null;
            try
            {
                if (!Application.isPlaying) throw new Exception("Enter Play first");
                checks.Clear(); int firstFrame = Time.frameCount;
                var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
                go = new GameObject("Material crossfade verification"); var output = go.AddComponent<PrototypeAudioOutput>(); output.Initialize(settings);
                var frame = new BoardFrame(Vector3.zero, 0);
                for (int m = 0; m < 6; m++)
                {
                    float until = Time.time + settings.audioCrossfadeSeconds + .2f;
                    while (Time.time < until)
                    { output.Present(frame, Vector2.zero, true, true, (FloorMaterial)m); await Awaitable.NextFrameAsync(); }
                    Check(output.Material == (FloorMaterial)m && output.Source.isPlaying && output.Source.clip.channels == 1 && output.Weight((FloorMaterial)m) > .99f, "mono spatial loop crossfade completes " + m + $" (material={output.Material}, playing={output.Source.isPlaying}, channels={output.Source.clip.channels}, weight={output.Weight((FloorMaterial)m)})");
                    float sum = 0; for (int i = 0; i < 6; i++) sum += output.Weight((FloorMaterial)i);
                    Check(sum <= 1.001f, "crossfade gains bounded " + m);
                }
                output.Present(frame, Vector2.zero, true, false);
                bool stopped = true; foreach (var source in go.GetComponents<AudioSource>()) if (source.isPlaying) stopped = false;
                Check(stopped, "tracking loss stops all material loops");
                Check(Time.frameCount > firstFrame + 5, "live player loop advances");
                var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
                app.MaterialTrial.Begin(); await Task.Delay(6500);
                Check(app.MaterialTrial.Running && app.FloorScanner.ObservedCount == 0, "virtual six-zone trial never fabricates AR observations");
                app.MaterialTrial.Stop();
                var hud = app.GetComponent<PhoneTestHud>(); if (!hud) hud = app.gameObject.AddComponent<PhoneTestHud>();
                hud.app = app; hud.scanTab = true; app.hud.enabled = false;
                Status = "passed=" + checks.Count + "; frames=" + (Time.frameCount - firstFrame);
            }
            catch (Exception e) { Status = "FAILED: " + e; Debug.LogException(e); }
            finally { if (go) UnityEngine.Object.Destroy(go); }
        }
        public static string SaveSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset");
            EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets(); return "saved scanner defaults in single settings asset";
        }
    }
}
