using System;
using System.IO;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

public static class VerifyHandGestures
{
    static int checks;
    static void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
    public static object Run()
    {
        checks = 0;
        Check(HandGestureInput.Map("Closed_Fist") == HandSign.Rock && HandGestureInput.Map("Open_Palm") == HandSign.Paper
            && HandGestureInput.Map("Victory") == HandSign.Scissors && HandGestureInput.Map("Thumb_Up") == HandSign.None,
            "RPS mapping");
        var input = AssetDatabase.LoadAssetAtPath<PrototypeSettings>("Assets/_Project/Prototype/Settings/PrototypeSettings.asset").handRecognition.CreateInput();
        Check(input.Observe("Closed_Fist", .9f, 0) == HandSign.None
            && input.Observe("Closed_Fist", .9f, .1) == HandSign.None
            && input.Observe("Closed_Fist", .9f, .26) == HandSign.Rock, "stable pose emits once");
        Check(input.Observe("Closed_Fist", .9f, .4) == HandSign.None, "held pose cannot repeat");
        input.Observe(null, 0, .5); input.Observe(null, 0, .66);
        input.Observe("Closed_Fist", .9f, .7);
        Check(input.Observe("Closed_Fist", .9f, .96) == HandSign.Rock, "release rearms repeated combo token");
        input.Observe("Open_Palm", .9f, 1);
        Check(input.Observe("Open_Palm", .9f, 1.26) == HandSign.Paper, "next pose emits a new token");
        input.Reset(); input.Observe("Victory", .9f, 2);
        Check(input.Observe("Victory", .9f, 4) == HandSign.None, "camera gap resets stabilization");
        Check(input.Observe("Victory", .2f, 4.1) == HandSign.None, "low confidence ignored");
        input.Reset();
        input.Observe("Open_Palm", .60f, 5, HandSign.Paper);
        input.Observe(null, 0, 5.10);
        input.Observe("None", .8f, 5.18, HandSign.Paper);
        Check(input.Observe("Open_Palm", .60f, 5.26, HandSign.Paper) == HandSign.Paper && input.UsedLandmarks,
            "A brief dropout between open-hand landmark samples still yields paper");
        Check(input.Observe("Open_Palm", .60f, 5.30, HandSign.Paper) == HandSign.None, "Held fallback cannot repeat");
        input.Reset();
        input.Observe("Thumb_Up", .85f, 6, HandSign.Rock);
        Check(input.Observe("Thumb_Up", .85f, 6.26, HandSign.Rock) == HandSign.None && !input.UsedLandmarks,
            "A confident non-game pose keeps precedence");

        var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
        Check(model != null, "gesture model included in player Resources");
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.github.homuler.mediapipe");
        Check(package != null && package.version == "0.16.3", "pinned package resolved");
        foreach (var file in new[] { "Runtime/Plugins/Android/mediapipe_android.aar", "Runtime/Plugins/iOS/MediaPipeUnity.framework/MediaPipeUnity" })
            Check(File.Exists(Path.Combine(package.resolvedPath, file)), "native mobile plugin present: " + file);
        var source = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.github.homuler.mediapipe/Tests/Resources/thumb-up.jpg");
        var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        try
        {
            var src = source.GetPixels32(); var dst = new Color32[src.Length];
            for (int y=0;y<source.height;y++) Array.Copy(src, (source.height-y-1)*source.width, dst, y*source.width, source.width);
            texture.SetPixels32(dst); texture.Apply();
            using var detector = new MediaPipeGestureDetector(model.bytes);
            var result = detector.Recognize(texture.GetRawTextureData<byte>(), texture.width, texture.height, 4, 1);
            Check(result.gestures != null && result.gestures.Count == 1, "native model detects a hand");
            var category = result.gestures[0].categories[0];
            Check(category.categoryName == "Thumb_Up" && category.score > .7f, "native gesture inference recognizes upstream test image");
            Check(HandGestureInput.Map(category.categoryName) == HandSign.None, "non-game gesture cannot cast a spell");
            return new { passed = checks, nativeGesture = category.categoryName, confidence = category.score };
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
    }
}
