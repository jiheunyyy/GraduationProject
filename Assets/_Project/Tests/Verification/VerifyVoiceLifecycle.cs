using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyVoiceLifecycle
{
    public static Task<object> Runtime() =>
        VerificationScope.RunAsync(
            () => new VerificationScope(),
            async scope =>
            {
                if (!Application.isPlaying)
                    throw new Exception("Play mode required");
                var app = Object.FindAnyObjectByType<HuntSession>();
                var go = scope.Own(new GameObject("Voice lifecycle verification"));
                var voice = go.AddComponent<PhoneVoiceInput>();
                voice.Initialize(app);
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var speech = (AndroidKeywordListener)typeof(PhoneVoiceInput).GetField("speech", flags).GetValue(voice);
                var pending = typeof(PhoneVoiceInput).GetField("pendingVoice", flags);
                var checks = new List<string>();
                void Check(bool ok, string name)
                {
                    if (!ok)
                        throw new Exception(name);
                    checks.Add(name);
                }
                try
                {
                    for (int cycle = 0; cycle < 3; cycle++)
                    {
                        voice.SetDemand(true);
                        Check(voice.Running && speech.Running, "Demand starts listener: " + cycle);
                        pending.SetValue(voice, 2);
                        voice.enabled = false;
                        Check(
                            !voice.Running && !speech.Running && (int)pending.GetValue(voice) == 0,
                            "Disable stops both layers and discards pending input: " + cycle
                        );
                        voice.SetDemand(true);
                        voice.StartSensors();
                        voice.Poll();
                        Check(
                            !voice.Running && !speech.Running,
                            "Disabled component ignores direct start and demand: " + cycle
                        );
                        voice.enabled = true;
                        Check(!voice.Running && !speech.Running, "Enable alone does not start microphone: " + cycle);
                        voice.SetDemand(true);
                        Check(voice.Running && speech.Running, "Demand after re-enable restarts listener: " + cycle);
                    }
                    go.SetActive(false);
                    voice.StartSensors();
                    Check(!voice.Running && !speech.Running, "Inactive GameObject cannot restart microphone");
                    go.SetActive(true);
                    voice.SetDemand(true);
                    Check(voice.Running && speech.Running, "GameObject reactivation accepts renewed demand");
                    voice.SendMessage("OnApplicationPause", true);
                    Check(!speech.Running, "Background pause stops listener");
                    voice.StartSensors();
                    Check(!speech.Running, "Direct start cannot bypass application pause");
                    voice.SendMessage("OnApplicationPause", false);
                    Check(voice.Running && speech.Running, "Foreground resumes active listening");
                    voice.SendMessage("OnApplicationPause", true);
                    voice.enabled = false;
                    voice.SendMessage("OnApplicationPause", false);
                    Check(!voice.Running && !speech.Running, "Foreground cannot restart a disabled component");
                    voice.enabled = true;
                    voice.SetDemand(true);
                    voice.SetDemand(false);
                    Check(!voice.Running && !speech.Running, "Demand withdrawal stops both layers");
                    int frame = Time.frameCount;
                    await Task.Delay(100);
                    Check(Time.frameCount > frame, "Verification runs while player frames advance");
                    return new { passed = checks.Count, checks };
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        );

    public static object Regression()
    {
        var app = Object.FindAnyObjectByType<HuntSession>();
        string key = GameIdentity.KeyOf(app.gameIdentity, "ScarePhrase");
        bool had = PlayerPrefs.HasKey(key);
        string saved = PlayerPrefs.GetString(key);
        try
        {
            return new { rules = ArHunt.Editor.VoiceVerification.Run(), live = ArHunt.Editor.VoiceVerification.Live() };
        }
        finally
        {
            if (had)
                PlayerPrefs.SetString(key, saved);
            else
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            app.Sensors.StopSensors();
            app.ReturnToOpening();
        }
    }
}
