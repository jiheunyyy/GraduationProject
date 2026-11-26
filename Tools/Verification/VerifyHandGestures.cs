using System;
using System.IO;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

public static class VerifyHandGestures
{
    static int checks;

    static void Check(bool value, string name)
    {
        if (!value)
            throw new Exception(name);
        checks++;
    }

    // A hand built joint by joint (metres; fingers along +Y, curling towards -Z), turned every which way.
    static Vector3[] Hand(int index, int middle, int ring, int little, bool thumbOut, Quaternion turn)
    {
        var p = new Vector3[21];
        p[0] = Vector3.zero;
        var thumb = thumbOut
            ? new[]
            {
                new Vector3(-.03f, .03f, 0),
                new Vector3(-.055f, .05f, 0),
                new Vector3(-.08f, .065f, 0),
                new Vector3(-.10f, .075f, 0),
            }
            : new[]
            {
                new Vector3(-.03f, .03f, -.01f),
                new Vector3(-.04f, .055f, -.02f),
                new Vector3(-.03f, .075f, -.03f),
                new Vector3(-.015f, .085f, -.035f),
            };
        for (int i = 0; i < 4; i++)
            p[1 + i] = thumb[i];
        var knuckles = new[]
        {
            new Vector3(-.03f, .09f, 0),
            new Vector3(-.01f, .095f, 0),
            new Vector3(.01f, .09f, 0),
            new Vector3(.03f, .08f, 0),
        };
        var states = new[] { index, middle, ring, little };
        for (int f = 0; f < 4; f++)
        {
            int at = 5 + f * 4;
            var k = knuckles[f];
            p[at] = k;
            if (states[f] == 1)
            {
                p[at + 1] = k + new Vector3(0, .04f, 0);
                p[at + 2] = k + new Vector3(0, .065f, 0);
                p[at + 3] = k + new Vector3(0, .085f, 0);
            }
            else if (states[f] == -1)
            {
                p[at + 1] = k + new Vector3(0, .02f, -.035f);
                p[at + 2] = k + new Vector3(0, -.002f, -.043f);
                p[at + 3] = k + new Vector3(0, -.02f, -.031f);
            }
            else
            {
                p[at + 1] = k + new Vector3(0, .04f, 0);
                p[at + 2] = k + new Vector3(0, .052f, -.016f);
                p[at + 3] = k + new Vector3(0, .06f, -.03f);
            }
        }
        for (int i = 0; i < 21; i++)
            p[i] = turn * p[i];
        return p;
    }

    static void Poses()
    {
        var turns = new[]
        {
            Quaternion.identity,
            Quaternion.Euler(0, 180, 0),
            Quaternion.Euler(40, 0, 0),
            Quaternion.Euler(30, 25, 60),
            Quaternion.Euler(-70, 200, 15),
        };
        foreach (var turn in turns)
        {
            string view = " (" + turn.eulerAngles + ")";
            Check(
                HandPoseClassifier.Classify(Hand(1, 1, 1, 1, true, turn)) == HandSign.Paper,
                "Open hand is paper" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, 1, 0, 1, false, turn)) == HandSign.Paper,
                "Open hand with one unsure finger is still paper" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(-1, -1, -1, -1, false, turn)) == HandSign.Rock,
                "Fist is rock" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(-1, -1, -1, -1, true, turn)) == HandSign.Rock,
                "Fist with the thumb out is still rock" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(-1, 0, -1, -1, false, turn)) == HandSign.Rock,
                "Fist with one unsure finger is still rock" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, 1, -1, -1, false, turn)) == HandSign.Scissors,
                "Index and middle are scissors" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, 1, 0, -1, false, turn)) == HandSign.Scissors,
                "Scissors with an unsure ring finger are still scissors" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, -1, -1, -1, true, turn)) == HandSign.Scissors,
                "Thumb and index are scissors too" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, -1, -1, -1, false, turn)) == HandSign.None,
                "Index alone is no sign" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(0, 0, 0, 0, false, turn)) == HandSign.None,
                "A half-closed hand is no sign" + view
            );
            Check(
                HandPoseClassifier.Classify(Hand(1, 1, -1, 1, false, turn)) == HandSign.None,
                "Three fingers out and one in is no sign" + view
            );
        }
        // A flat open hand whose depth says nothing is read from the picture.
        var flat = Hand(1, 1, 1, 1, true, Quaternion.identity);
        var image = new Vector2[21];
        var depthless = new Vector3[21];
        for (int i = 0; i < 21; i++)
        {
            image[i] = new Vector2(flat[i].x, -flat[i].y) * 2000;
            depthless[i] = new Vector3(flat[i].x, flat[i].y, flat[i].y * .9f);
        }
        Check(
            HandPoseClassifier.Classify(null, image) == HandSign.Paper,
            "A flat open hand is read from the picture alone"
        );
        Check(HandPoseClassifier.Classify(null, null) == HandSign.None, "No joints, no sign");
    }

    public static object Run()
    {
        checks = 0;
        Check(
            HandGestureInput.Map("Closed_Fist") == HandSign.Rock
                && HandGestureInput.Map("Open_Palm") == HandSign.Paper
                && HandGestureInput.Map("Victory") == HandSign.Scissors
                && HandGestureInput.Map("Thumb_Up") == HandSign.None,
            "RPS mapping"
        );
        var input = AssetDatabase
            .LoadAssetAtPath<GameSettings>("Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset")
            .handRecognition.CreateInput();
        Check(
            input.Observe("Closed_Fist", .9f, 0) == HandSign.None
                && input.Observe("Closed_Fist", .9f, .1) == HandSign.None
                && input.Observe("Closed_Fist", .9f, .26) == HandSign.Rock,
            "stable pose emits once"
        );
        Check(input.Observe("Closed_Fist", .9f, .4) == HandSign.None, "held pose cannot repeat");
        input.Observe(null, 0, .5);
        input.Observe(null, 0, .66);
        input.Observe("Closed_Fist", .9f, .7);
        Check(input.Observe("Closed_Fist", .9f, .96) == HandSign.Rock, "release rearms repeated combo token");
        input.Observe("Open_Palm", .9f, 1);
        Check(input.Observe("Open_Palm", .9f, 1.26) == HandSign.Paper, "next pose emits a new token");
        input.Reset();
        input.Observe("Victory", .9f, 2);
        Check(input.Observe("Victory", .9f, 4) == HandSign.None, "camera gap resets stabilization");
        Check(input.Observe("Victory", .2f, 4.1) == HandSign.None, "low confidence ignored");
        input.Reset();
        input.Observe("Open_Palm", .60f, 5, HandSign.Paper);
        input.Observe(null, 0, 5.10);
        input.Observe("None", .8f, 5.18, HandSign.Paper);
        Check(
            input.Observe("Open_Palm", .60f, 5.26, HandSign.Paper) == HandSign.Paper && input.UsedLandmarks,
            "A brief dropout between open-hand landmark samples still yields paper"
        );
        Check(input.Observe("Open_Palm", .60f, 5.30, HandSign.Paper) == HandSign.None, "Held fallback cannot repeat");
        // The joints decide whenever the model's answer is not one of the three signs, however sure the model is:
        // seen from behind, scissors are often called "pointing up" and a fist "thumb up".
        input.Reset();
        input.Observe("Pointing_Up", .85f, 6, HandSign.Scissors);
        Check(
            input.Observe("Pointing_Up", .85f, 6.26, HandSign.Scissors) == HandSign.Scissors && input.UsedLandmarks,
            "A sure answer that is no game sign gives way to the joints"
        );
        input.Reset();
        input.Observe("Closed_Fist", .85f, 7, HandSign.Paper);
        Check(
            input.Observe("Closed_Fist", .85f, 7.26, HandSign.Paper) == HandSign.Rock && !input.UsedLandmarks,
            "A sure game sign from the model keeps precedence over the joints"
        );
        // A slow phone: readings 0.2 s apart. One reading without the sign must not start the hold over; two do.
        input.Reset();
        input.Observe("None", .9f, 8, HandSign.Paper);
        input.Observe("None", .9f, 8.2);
        Check(
            input.Observe("None", .9f, 8.4, HandSign.Paper) == HandSign.Paper,
            "One lost reading between slow samples keeps the hold"
        );
        input.Reset();
        input.Observe("None", .9f, 9, HandSign.Paper);
        input.Observe("None", .9f, 9.2);
        input.Observe("None", .9f, 9.4);
        Check(
            input.Observe("None", .9f, 9.6, HandSign.Paper) == HandSign.None,
            "Two lost readings let the sign go and the hold starts over"
        );
        Check(
            input.Observe("None", .9f, 9.9, HandSign.Paper) == HandSign.Paper,
            "The same sign can be given again after it was let go"
        );
        Poses();
        QuickBattleInput();

        var model = Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource);
        Check(model != null, "gesture model included in player Resources");
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.github.homuler.mediapipe");
        Check(package != null && package.version == "0.16.3", "pinned package resolved");
        foreach (
            var file in new[]
            {
                "Runtime/Plugins/Android/mediapipe_android.aar",
                "Runtime/Plugins/iOS/MediaPipeUnity.framework/MediaPipeUnity",
            }
        )
            Check(File.Exists(Path.Combine(package.resolvedPath, file)), "native mobile plugin present: " + file);
        var source = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Packages/com.github.homuler.mediapipe/Tests/Resources/thumb-up.jpg"
        );
        var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        try
        {
            var src = source.GetPixels32();
            var dst = new Color32[src.Length];
            for (int y = 0; y < source.height; y++)
                Array.Copy(src, (source.height - y - 1) * source.width, dst, y * source.width, source.width);
            texture.SetPixels32(dst);
            texture.Apply();
            using var detector = new MediaPipeGestureDetector(model.bytes);
            var result = detector.Recognize(texture.GetRawTextureData<byte>(), texture.width, texture.height, 4, 1);
            Check(result.gestures != null && result.gestures.Count == 1, "native model detects a hand");
            var category = result.gestures[0].categories[0];
            Check(
                category.categoryName == "Thumb_Up" && category.score > .7f,
                "native gesture inference recognizes upstream test image"
            );
            Check(HandGestureInput.Map(category.categoryName) == HandSign.None, "non-game gesture cannot cast a spell");
            return new
            {
                passed = checks,
                nativeGesture = category.categoryName,
                confidence = category.score,
            };
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    static void QuickBattleInput()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
            "Assets/_Project/Games/SignalHunter/Settings/GameSettings.asset"
        );
        var input = settings.handRecognition.CreateInput();
        double time = 0;
        HandSign Sample(
            int index,
            int middle,
            int ring,
            int little,
            bool thumbOut,
            Quaternion rotation,
            string category = "None",
            float score = 0
        )
        {
            var pose = HandPoseClassifier.Read(Hand(index, middle, ring, little, thumbOut, rotation));
            time += .04;
            return input.Observe(category, score, time, pose.Sign, pose.AllFingersKnown);
        }
        var top = Quaternion.Euler(80, 0, 25);
        var side = Quaternion.Euler(15, 85, 90);
        Check(Sample(-1, -1, -1, -1, false, top) == HandSign.Rock, "Finished fist enters on its first frame");
        Check(Sample(-1, -1, -1, -1, true, side) == HandSign.None, "Turning the held fist cannot add another sign");
        Check(Sample(1, 1, 1, 1, false, side) == HandSign.Paper, "Opening the hand switches directly to paper");
        Check(Sample(1, 1, -1, -1, false, side) == HandSign.Scissors, "Sideways V enters immediately");
        input.Reset();
        Check(Sample(1, -1, -1, -1, true, top) == HandSign.Scissors, "Thumb and index scissors enter immediately");
        input.Reset();
        Check(
            Sample(1, 1, 0, 1, false, side) == HandSign.None && Sample(1, 1, 0, 1, false, side) == HandSign.Paper,
            "Uncertain finger needs a second agreeing frame"
        );
        input.Reset();
        Check(
            Sample(1, 1, 0, 1, false, side, "Open_Palm", .91f) == HandSign.Paper,
            "Model agreement confirms a partial pose immediately"
        );
        input.Reset();
        Check(
            Sample(-1, -1, -1, -1, false, top, "Open_Palm", .91f) == HandSign.None
                && Sample(-1, -1, -1, -1, false, top, "Closed_Fist", .91f) == HandSign.Rock,
            "Transient model disagreement cannot insert a false paper"
        );
        input.Reset();
        Check(Sample(-1, -1, 0, -1, false, side) == HandSign.None, "First uncertain fist waits");
        time += 1;
        Check(Sample(-1, -1, 0, -1, false, side) == HandSign.None, "A camera gap cannot confirm an earlier sample");
    }
}
