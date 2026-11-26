using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArHunt.Core;
using MoleHunt.Editor;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    public static class FloorScanVerification
    {
        static readonly List<string> checks = new List<string>();
        public static string Status { get; private set; } = "idle";

        static void Check(bool value, string name)
        {
            if (!value)
                throw new Exception(name);
            checks.Add(name);
        }

        public static object Run()
        {
            checks.Clear();
            var b = new FloorGridBuilder(.1f);
            Check(!b.Observe(Vector3.zero, Color.red, .6f, 1), "low observation confidence rejected");
            // Stage 2: colour never gates the floor itself. A low-uniformity sample is still floor (it just votes nothing).
            Check(
                b.Observe(Vector3.zero, Color.red, 1, .5f, null) && b.ObservedCount == 1,
                "low colour uniformity is still a floor observation"
            );
            Check(!b.Observe(new Vector3(0, .051f, 0), Color.red, 1, 1), "different floor level rejected");
            Check(b.Observe(new Vector3(.05f, .04f, .05f), Color.red, 1, 1), "small threshold height merged");
            b.Observe(new Vector3(.06f, .02f, .06f), Color.red, 1, 1);
            Check(b.ObservedCount == 1, "repeated floor frames do not inflate area");
            var grid = b.Freeze(1);
            Check(grid.IsWalkable(new Vector2(1.05f, .05f)), "one metre movement halo included");
            Check(!grid.IsWalkable(new Vector2(.85f, .85f)), "square corner outside Euclidean halo excluded");
            b.Observe(new Vector3(3.05f, 0, .05f), Color.blue, 1, 1);
            var rooms = b.Freeze(1);
            Check(
                rooms.PlayableCellCount == 2 && Mathf.Abs(rooms.PlayableArea - .02f) < .0001f,
                "separate rooms union counts only observations"
            );
            Check(!rooms.IsWalkable(new Vector2(1.55f, .05f)), "unscanned distant gap remains blocked");
            Check(grid.PlayableCellCount == 1, "frozen board independent of new scan observations");
            Check(
                rooms.MaterialAt(new Vector2(.15f, .05f)) == FloorMaterial.Earth,
                "unobserved movement cells default Earth"
            );
            var virtualGrid = rooms.WithVirtualMaterials();
            Check(
                virtualGrid.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Water
                    && rooms.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Earth,
                "virtual map does not alter source observations"
            );
            Check(
                FloorMaterials.Virtual(new Vector2(-1, 0)) == FloorMaterial.Stone,
                "negative virtual coordinate wraps correctly"
            );
            // Colour rule (user decision 2026-10-20): white/grey/black stone, red/pink and wood floors wood, dark brown earth,
            // yellow sand, green-teal grass, sky-blue/blue/indigo/purple water.
            var rule = new FloorColorRule(.2f, .42f);
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
                Check(FloorMaterials.Classify(FloorMaterials.Tint(m), rule) == m, "color classification " + m);
            FloorMaterial Hue(float degrees, float s = .8f, float v = .8f) =>
                FloorMaterials.Classify(Color.HSVToRGB(degrees / 360, s, v), rule);
            Check(
                Hue(0) == FloorMaterial.Wood && Hue(350) == FloorMaterial.Wood && Hue(325) == FloorMaterial.Wood,
                "red and pink are wood"
            );
            Check(
                Hue(30, .55f, .7f) == FloorMaterial.Wood
                    && Hue(38, .35f, .85f) == FloorMaterial.Wood
                    && Hue(22, .6f, .55f) == FloorMaterial.Wood,
                "wood floors (orange, beige, mid brown) are wood"
            );
            Check(
                Hue(28, .6f, .3f) == FloorMaterial.Earth && Hue(20, .7f, .38f) == FloorMaterial.Earth,
                "dark brown is earth"
            );
            Check(Hue(55) == FloorMaterial.Sand && Hue(48, .7f, .9f) == FloorMaterial.Sand, "yellow is sand");
            Check(
                Hue(100) == FloorMaterial.Grass
                    && Hue(150, .7f, .35f) == FloorMaterial.Grass
                    && Hue(175) == FloorMaterial.Grass,
                "green, deep green and teal are grass"
            );
            Check(
                Hue(195) == FloorMaterial.Water
                    && Hue(230) == FloorMaterial.Water
                    && Hue(245, .8f, .4f) == FloorMaterial.Water
                    && Hue(280) == FloorMaterial.Water,
                "sky blue, blue, indigo and purple are water"
            );
            var grey = new Color(200 / 255f, 200 / 255f, 195 / 255f);
            Check(
                FloorMaterials.Explain(grey, rule, out string why) == FloorMaterial.Stone
                    && why.Contains("흰색/회색")
                    && why.Contains("돌"),
                "white/grey floor explains the colour rule (Stone)"
            );
            Check(
                FloorMaterials.Explain(new Color(.6f, .3f, .1f), rule, out why) == FloorMaterial.Wood
                    && why.Contains("나무"),
                "wood reason is reported"
            );
            Check(FloorMaterials.Korean(FloorMaterial.Wood) == "나무", "wood Korean label");
            Check(FloorMaterials.Rgb(grey) == "RGB(200, 200, 195)", "logged RGB uses 0-255 camera values");
            var colored = new FloorGridBuilder(.1f);
            // Stage 2: a material is confirmed by the vote window, so the same reading arrives three times.
            for (int vote = 0; vote < 3; vote++)
                colored.Observe(
                    new Vector3(.05f, 0, .05f),
                    Color.red,
                    1,
                    1,
                    FloorMaterials.Classify(Color.red, rule),
                    1
                );
            var coloredGrid = colored.Freeze(1);
            Check(
                coloredGrid.MaterialAt(new Vector2(.05f, .05f)) == FloorMaterial.Wood,
                "classified observed material reaches gameplay grid"
            );
            Check(
                coloredGrid.MaterialAt(new Vector2(.15f, .05f)) == FloorMaterial.Earth,
                "colored observation does not color unobserved halo"
            );
            var display = Matrix4x4.zero;
            display.m10 = 1;
            display.m01 = -1;
            display.m21 = 1;
            Check(
                (DepthObjectDetector.ImageUv(display, new Vector2(.2f, .3f)) - new Vector2(.3f, .8f)).magnitude
                    < .0001f,
                "ARCore row-vector rotation and translation"
            );
            var frame = new BoardFrame(new Vector3(4, .03f, -2), 70);
            var point = new Vector3(1, .04f, 2);
            Check(
                (frame.ToLocal(frame.ToWorld(point)) - point).magnitude < .0001f,
                "anchor yaw and translation round trip"
            );
            var projection = Matrix4x4.Perspective(60, 1.5f, .1f, 100);
            var viewport = new Vector2(.2f, .65f);
            var cameraPoint = DepthObjectDetector.CameraPoint(projection.inverse, viewport, 2);
            var clip = projection * new Vector4(cameraPoint.x, cameraPoint.y, -cameraPoint.z, 1);
            var restored = new Vector2(clip.x / clip.w * .5f + .5f, clip.y / clip.w * .5f + .5f);
            Check((restored - viewport).magnitude < .0001f, "depth projection returns original viewport pixel");

            // Colours logged on the phone (camera renders green as teal; near-black gets noisy saturation).
            var phone = rule;
            Check(
                FloorMaterials.Explain(new Color(83 / 255f, 106 / 255f, 89 / 255f), phone, out _)
                    == FloorMaterial.Grass,
                "logged muted green is grass"
            );
            foreach (
                var rgb in new[]
                {
                    new Vector3(53, 67, 62),
                    new Vector3(52, 66, 61),
                    new Vector3(60, 75, 67),
                    new Vector3(59, 73, 68),
                }
            )
                Check(
                    FloorMaterials.Classify(new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f), phone)
                        == FloorMaterial.Grass,
                    $"Device green remains grass across brightness 0.28: {rgb}"
                );
            Check(
                !FloorColorAnalysis
                    .Classify(
                        new Color(20 / 255f, 30 / 255f, 25 / 255f),
                        phone,
                        FloorBrightness.Normal,
                        FloorAnalysisRule.Default
                    )
                    .Known,
                "Near-black green-tinted sample stays unknown after chromatic estimation"
            );
            Check(
                FloorMaterials.Explain(new Color(53 / 255f, 89 / 255f, 95 / 255f), phone, out _) == FloorMaterial.Grass
                    && FloorMaterials.Explain(new Color(55 / 255f, 86 / 255f, 92 / 255f), phone, out _)
                        == FloorMaterial.Grass,
                "phone teal-tinted green RGB(53,89,95) is grass, not water"
            );
            Check(
                FloorMaterials.Explain(new Color(45 / 255f, 50 / 255f, 60 / 255f), phone, out _) == FloorMaterial.Water
                    && FloorMaterials.Explain(new Color(27 / 255f, 39 / 255f, 43 / 255f), phone, out _)
                        == FloorMaterial.Grass
                    && !FloorColorAnalysis
                        .Classify(new Color(.02f, .14f, .10f), phone, FloorBrightness.Normal, FloorAnalysisRule.Default)
                        .Known,
                "dark blue and teal retain colour, while an unusably dark sample remains unknown"
            );
            Check(
                FloorMaterials.Explain(new Color(40 / 255f, 80 / 255f, 180 / 255f), phone, out _) == FloorMaterial.Water
                    && FloorMaterials.Explain(new Color(40 / 255f, 90 / 255f, 115 / 255f), phone, out _)
                        == FloorMaterial.Water
                    && FloorMaterials.Explain(Color.blue, phone, out _) == FloorMaterial.Water,
                "clearly blue colours stay water"
            );
            Check(
                FloorMaterials.Explain(Color.gray, phone, out _) == FloorMaterial.Stone
                    && FloorMaterials.Explain(new Color(.8f, .8f, .79f), phone, out _) == FloorMaterial.Stone,
                "neutral grey and white are stone"
            );

            // Hole layout on real scans: regular gaps and small separate patches.
            var gappy = new FloorGridBuilder(.1f);
            for (int x = 0; x < 25; x++)
            for (int z = 0; z < 25; z++)
                if (x % 5 != 0 && z % 5 != 0)
                    gappy.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
            var gappyGrid = gappy.Freeze(1);
            Check(
                HoleLayout.TryCreate(gappyGrid, 3, .3f, 2, .4f, .3f, 17, 120) == null,
                "strict layout rejects a scan with regular gaps"
            );
            bool allSeeds = true;
            for (int seed = 0; seed < 12; seed++)
            {
                var holes = HoleLayout.TryCreatePlayable(gappyGrid, 3, .3f, 2, .1f, .4f, .3f, seed, 120, out _);
                if (holes == null)
                {
                    allSeeds = false;
                    break;
                }
                foreach (var hole in holes)
                    if (!gappyGrid[gappyGrid.Index(hole)].Observed)
                        allSeeds = false;
            }
            Check(allSeeds, "4 square metres with regular scan gaps starts for 12 seeds, holes only on observed cells");
            foreach (bool separated in new[] { false, true })
            {
                var patches = new FloorGridBuilder(.1f);
                var centres = new[]
                {
                    Vector2.zero,
                    new Vector2(separated ? 5 : 1.3f, 0),
                    new Vector2(0, separated ? 5 : 1.3f),
                };
                foreach (var c in centres)
                    for (int x = 0; x < 4; x++)
                    for (int z = 0; z < 4; z++)
                        patches.Observe(new Vector3(c.x + (x + .5f) * .1f, 0, c.y + (z + .5f) * .1f), Color.gray, 1, 1);
                var holes = HoleLayout.TryCreatePlayable(patches.Freeze(1), 5, .3f, 2, .1f, .4f, .3f, 17, 20, out _);
                Check(
                    separated ? holes == null : holes != null && holes.Length == 3,
                    separated ? "disconnected patches remain rejected" : "fits three holes when five cannot fit"
                );
            }
            // Review fix: the board view must initialise on a PC floor with the debug view off (the floor materials are
            // shared with the debug cells, which are built only when the debug view is turned on).
            var sceneView = UnityEngine.Object.FindFirstObjectByType<ArHunt.BoardView>(FindObjectsInactive.Include);
            Check(sceneView != null, "setup: the prototype scene's board view is loaded");
            // Copy configuration only: a playing board already has generated children with the same names.
            var copy = new GameObject("Floor scan verification") { hideFlags = HideFlags.HideAndDontSave };
            EditorUtility.CopySerialized(sceneView, copy.AddComponent<ArHunt.BoardView>());
            try
            {
                var view = copy.GetComponent<ArHunt.BoardView>();
                var settings = AssetDatabase.LoadAssetAtPath<ArHunt.GameSettings>(MoleHuntSceneSetup.SettingsPath);
                view.Initialize(DesktopFloorProvider.Create(settings), false);
                Transform Child(string name)
                {
                    foreach (Transform t in copy.transform)
                        if (t.name == name)
                            return t;
                    return null;
                } // Transform.Find would read the '/' in the name as a path
                var floor = Child("PC observed floor");
                var cells = Child("Debug floor cells - observed / movement only / excluded");
                Check(
                    floor != null && floor.childCount == 6 && !view.DebugVisible,
                    "Initialize with the debug view off builds the six PC floor meshes and throws nothing"
                );
                Check(
                    cells != null && cells.childCount == 0 && !cells.gameObject.activeSelf,
                    "…and no debug cell meshes yet"
                );
                view.SetDebug(true);
                Check(
                    cells.childCount == 15 && cells.gameObject.activeSelf,
                    "turning the debug view on builds the direct and interpolated debug cell meshes"
                );
                view.SetDebug(false);
                Check(
                    cells.childCount == 15 && !cells.gameObject.activeSelf,
                    "turning it off hides them without rebuilding"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
            return new { passed = checks.Count, checks = checks.ToArray() };
        }

        public static string BeginLive()
        {
            Status = "running";
            _ = Live();
            return Status;
        }

        static async Task Live()
        {
            GameObject go = null;
            try
            {
                if (!Application.isPlaying)
                    throw new Exception("Enter Play first");
                checks.Clear();
                int firstFrame = Time.frameCount;
                var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
                    "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
                );
                go = new GameObject("Material crossfade verification");
                var output = go.AddComponent<AudioOutput>();
                output.Initialize(settings);
                var frame = new BoardFrame(Vector3.zero, 0);
                for (int m = 0; m < 6; m++)
                {
                    float until = Time.time + settings.audioCrossfadeSeconds + .2f;
                    while (Time.time < until)
                    {
                        output.Present(frame, Vector2.zero, true, true, (FloorMaterial)m);
                        await Awaitable.NextFrameAsync();
                    }
                    Check(
                        output.Material == (FloorMaterial)m
                            && output.Source.isPlaying
                            && output.Source.clip.channels == 1
                            && output.Weight((FloorMaterial)m) > .99f,
                        "mono spatial loop crossfade completes "
                            + m
                            + $" (material={output.Material}, playing={output.Source.isPlaying}, channels={output.Source.clip.channels}, weight={output.Weight((FloorMaterial)m)})"
                    );
                    float sum = 0;
                    for (int i = 0; i < 6; i++)
                        sum += output.Weight((FloorMaterial)i);
                    Check(sum <= 1.001f, "crossfade gains bounded " + m);
                }
                output.Present(frame, Vector2.zero, true, false);
                bool stopped = true;
                foreach (var source in go.GetComponents<AudioSource>())
                    if (source.isPlaying)
                        stopped = false;
                Check(stopped, "tracking loss stops all material loops");
                Check(Time.frameCount > firstFrame + 5, "live player loop advances");
                var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
                app.MaterialTrial.Begin();
                await Task.Delay(6500);
                Check(
                    app.MaterialTrial.Running && app.FloorScanner.ObservedCount == 0,
                    "virtual six-zone trial never fabricates AR observations"
                );
                app.MaterialTrial.Stop();
                var hud = app.GetComponent<PhoneTestHud>();
                if (!hud)
                    hud = app.gameObject.AddComponent<PhoneTestHud>();
                hud.app = app;
                hud.scanTab = true;
                app.hud.enabled = false;
                Status = "passed=" + checks.Count + "; frames=" + (Time.frameCount - firstFrame);
            }
            catch (Exception e)
            {
                Status = "FAILED: " + e;
                Debug.LogException(e);
            }
            finally
            {
                if (go)
                    UnityEngine.Object.Destroy(go);
            }
        }
    }
}
