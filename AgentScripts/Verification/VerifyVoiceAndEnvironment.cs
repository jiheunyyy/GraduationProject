using System;
using System.Collections.Generic;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

public static class VerifyVoiceAndEnvironment
{
    static void Check(bool condition, string name, List<string> checks)
    { if (!condition) throw new Exception(name); checks.Add(name); }
    public static object Run()
    {
        var checks = new List<string>();
        // Registered phrase in speech-recogniser text, compared loosely letter by letter (자모); one session = one id.
        var spotter = new KeywordSpotter(); spotter.SetKeyword("워이");
        Check(spotter.Hear("워이", 1) == 1 && spotter.Hear("워이 | 와이", 1) == 0, "Phrase fires once per recogniser session despite repeated partial/final text", checks);
        Check(spotter.Hear("워이 워이", 1) == 1 && spotter.Events == 2, "Saying it again in the same session fires again", checks);
        Check(spotter.Hear("와이", 2) == 1 && spotter.Hear("어이!", 3) == 1 && spotter.Hear("워 이", 4) == 1, "Similar sounding phrases are accepted (broad)", checks);
        Check(spotter.Hear("오늘 날씨 좋다", 5) == 0 && spotter.Hear("밥 먹자", 6) == 0, "Unrelated speech is rejected", checks);
        var longer = new KeywordSpotter(); longer.SetKeyword("거기 서");
        Check(longer.Hear("거기서", 1) == 1 && longer.Hear("거기 써", 2) == 1 && longer.Hear("저기 서", 3) == 1 && longer.Hear("고양이", 4) == 0,
            "Longer phrase tolerates misheard letters", checks);
        var mole = new KeywordSpotter(); mole.SetKeyword("두더지");
        Check(mole.Hear("두더쥐", 1) == 1 && mole.Hear("야 두더지 거기", 2) == 1 && mole.Hear("오늘 날씨", 3) == 0, "Phrase inside a sentence counts", checks);
        var many = new KeywordSpotter(); many.SetKeyword("잡았다, 멈춰");
        Check(many.Hear("멈춰", 1) == 1 && many.Hear("잡았다", 2) == 1, "Recogniser alternatives are all kept", checks);
        var shortWord = new KeywordSpotter(); shortWord.SetKeyword("야");
        Check(shortWord.Hear("야", 1) == 1 && shortWord.Hear("아", 2) == 0, "One-syllable phrases need the same syllable", checks);
        var english = new KeywordSpotter(); english.SetKeyword("Boo");
        Check(english.Hear("boo!", 1) == 1, "Case-insensitive", checks);
        var none = new KeywordSpotter(); none.SetKeyword("  ,  ");
        Check(!none.HasKeyword && none.Hear("아무 말", 1) == 0, "Empty phrase never fires", checks);

        // Change detection: momentary raised depth (noise, a passing hand) never becomes an object or environment.
        var map = new DepthHeightMap(); double time = 0;
        for (int i = 0; i < 5; i++) map.ObserveFrame(Cells(i == 2 ? .4f : 0), time += .15);
        Check(map.Environment(.1f).Count == 0, "One noisy scan frame does not create furniture (median of frames)", checks);
        map.Learning = false;
        for (int i = 0; i < 10; i++) map.ObserveFrame(Cells(.3f), time += .15);
        Check(map.FindChanges(time).Count == 1, "A lasting rise on scanned floor is one new object", checks);

        var rule = new PrototypeColorRule(.22f, .65f, 220, 0, 120, 40, 5);
        Check(FloorMaterials.Explain(new Color(83/255f,106/255f,89/255f), rule, out _) == FloorMaterial.Grass, "Logged muted green is grass", checks);
        Check(FloorMaterials.Explain(new Color(53/255f,89/255f,95/255f), rule, out _) == FloorMaterial.Grass
            && FloorMaterials.Explain(new Color(55/255f,86/255f,92/255f), rule, out _) == FloorMaterial.Grass,
            "Phone-logged teal-tinted green RGB(53,89,95) is grass, not water", checks);
        Check(FloorMaterials.Explain(new Color(45/255f,50/255f,60/255f), rule, out _) == FloorMaterial.Stone
            && FloorMaterials.Explain(new Color(27/255f,39/255f,43/255f), rule, out _) == FloorMaterial.Stone
            && FloorMaterials.Explain(new Color(.02f,.14f,.10f), rule, out _) == FloorMaterial.Stone,
            "Near-black (logged RGB(45,50,60), board water mean RGB(27,39,43)) is stone, not water", checks);
        Check(FloorMaterials.Explain(new Color(40/255f,80/255f,180/255f), rule, out _) == FloorMaterial.Water
            && FloorMaterials.Explain(new Color(40/255f,90/255f,115/255f), rule, out _) == FloorMaterial.Water
            && FloorMaterials.Explain(Color.blue, rule, out _) == FloorMaterial.Water,
            "Clearly blue colours stay water", checks);
        Check(FloorMaterials.Explain(Color.gray, rule, out _) == FloorMaterial.Stone && FloorMaterials.Explain(new Color(.8f,.8f,.79f), rule, out _) == FloorMaterial.Sand,
            "Neutral grey/white unchanged", checks);
        return new { passed = checks.Count, checks };
    }

    // 3x3 cells around the board origin (four points each) at one height, plus surrounding floor.
    static List<Vector3> Cells(float height)
    {
        var points = new List<Vector3>();
        for (int x = -5; x < 5; x++) for (int z = -5; z < 5; z++)
        {
            float h = x >= 0 && x < 3 && z >= 0 && z < 3 ? height : 0;
            for (int i = 0; i < 4; i++) points.Add(new Vector3(x * .1f + .02f + i * .02f, h, z * .1f + .05f));
        }
        return points;
    }
    /// <summary>Play mode: keyword heard during the scan unlocks start; during play it reaches the round as a scare.</summary>
    public static object Live()
    {
        var checks = new List<string>();
        var app = UnityEngine.Object.FindAnyObjectByType<PrototypeBootstrap>();
        if (!Application.isPlaying || !app) throw new Exception("Enter Play first");
        if (app.Opening) app.BeginScanning();
        var sensors = app.Sensors;
        sensors.Configure(StompInputMode.VoiceCall, sensors.Sensitivity, sensors.RequiredImpacts);
        sensors.StartSensors(); sensors.BeginEnrollment();
        Check(sensors.Enrolling && !sensors.VoiceReady, "Enrollment waits for the player's phrase before the hunt", checks);
        sensors.SimulateHeard("거기", false);
        Check(sensors.Enrolling, "Partial text does not register a phrase", checks);
        sensors.SimulateHeard("거기 서 | 거기서"); sensors.Poll();
        Check(!sensors.Enrolling && !sensors.VoiceReady && sensors.Candidate == "거기 서, 거기서" && sensors.Accepted == 0,
            "Spoken phrase (with alternatives) becomes the candidate, is not a scare, and waits for 결정", checks);
        sensors.ConfirmCandidate();
        Check(sensors.VoiceReady && sensors.Keyword.Keyword == "거기 서, 거기서", "결정 registers the candidate phrase", checks);
        app.Restart(); app.StartRound(); app.Round.Tick(app.settings.confirmationSeconds + .01f);
        sensors.FreezeGame = false;
        int before = app.Round.Stomps;
        sensors.SimulateHeard("오늘 날씨 좋다"); sensors.Poll(); app.Round.Tick(0);
        Check(app.Round.Stomps == before, "Other speech does not scare", checks);
        sensors.SimulateHeard("야 저기 서!"); sensors.Poll(); app.Round.Tick(0);
        Check(app.Round.Stomps == before + 1 && app.Round.LastInput.Source == PrototypeInputSource.Microphone, "Similar phrase during play reaches the round once", checks);
        sensors.Poll(); app.Round.Tick(0);
        Check(app.Round.Stomps == before + 1, "Delivered keyword is not replayed", checks);
        app.Restart(); sensors.FreezeGame = true;
        return new { passed = checks.Count, checks };
    }
}
