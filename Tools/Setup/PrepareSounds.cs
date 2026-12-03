using System;
using System.IO;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns the downloaded originals in ModelSources/Audio/OriginalEffects/ (kept unchanged) into game-ready WAVs in Engine/Audio:
/// mono, silence trimmed, movement loops crossfaded at the seam and loudness-matched, one-shots faded and levelled.
/// Then links them in GameSettings. Run: unity command run_script --file Tools/Setup/PrepareSounds.cs --entry PrepareSounds.Apply
/// </summary>
public static class PrepareSounds
{
    const string Source = "ModelSources/Audio/OriginalEffects",
        Temp = "Assets/_SoundSource",
        Output = "Assets/_Project/Engine/Audio";

    // Movement loops share one loudness so no floor is quieter than another; one-shots sit a little above them.
    const float LoopRmsDb = -24,
        CueRmsDb = -20,
        PeakLimit = .9f;
    const float LoopMaxSeconds = 5,
        LoopCrossfadeSeconds = .3f;

    struct Job
    {
        public string source,
            output;
        public FloorMaterial? loop;
        public float maxSeconds;
    }

    static readonly Job[] Jobs =
    {
        new Job
        {
            source = "흙",
            output = "move_earth",
            loop = FloorMaterial.Earth,
        },
        new Job
        {
            source = "모래",
            output = "move_sand",
            loop = FloorMaterial.Sand,
        },
        new Job
        {
            source = "풀",
            output = "move_grass",
            loop = FloorMaterial.Grass,
        },
        new Job
        {
            source = "돌",
            output = "move_stone",
            loop = FloorMaterial.Stone,
        },
        new Job
        {
            source = "나무",
            output = "move_wood",
            loop = FloorMaterial.Wood,
        },
        new Job
        {
            source = "물",
            output = "move_water",
            loop = FloorMaterial.Water,
        },
        new Job
        {
            source = "놀람",
            output = "ui_startle",
            maxSeconds = 1,
        },
        new Job
        {
            source = "성공",
            output = "ui_success",
            maxSeconds = 4,
        },
        new Job
        {
            source = "실패",
            output = "ui_failure",
            maxSeconds = 3,
        },
        new Job
        {
            source = "손전등",
            output = "ui_flash",
            maxSeconds = 1,
        },
        new Job
        {
            source = "굴",
            output = "burrow_emerge",
            maxSeconds = 2,
        },
    };

    // ---- Object, biome and cue sounds (2026-10-28): originals in ModelSources/오브젝트/Sounds (CC0 packs and one CC BY bee).
    // A loop made of several short recordings (mud, leaves steps) concatenates them before the loop treatment.
    const string ObjectSource = "ModelSources/오브젝트/Sounds",
        ObjectOutput = Output + "/Objects";

    struct ObjectJob
    {
        public string output;
        public string[] sources;
        public bool loop;
        public float maxSeconds;
    }

    static ObjectJob O(string output, float maxSeconds, params string[] sources) =>
        new ObjectJob
        {
            output = output,
            sources = sources,
            maxSeconds = maxSeconds,
        };

    static ObjectJob L(string output, params string[] sources) =>
        new ObjectJob
        {
            output = output,
            sources = sources,
            loop = true,
        };

    static readonly ObjectJob[] ObjectJobs =
    {
        O("obj_bell_touch", 2.5f, "rubberduck_100cc0/bell_01.ogg"),
        O("obj_crate_touch", 1, "rubberduck_100cc0/wooden_01.ogg"),
        O("obj_food_spill", 1, "rubberduck_100cc0/plop_01.ogg"),
        O("obj_snowman_touch", 1.2f, "rubberduck_100cc0/slam_01.ogg"),
        O("obj_rustle_a", 1.2f, "qubodup_rustle/rustle02.wav"),
        O("obj_fruit_drop", 1, "rubberduck_100cc0/plop_02.ogg"),
        O("obj_beehive_touch", 1, "rubberduck_100cc0/wooden_02.ogg"),
        O("obj_bees", 1, "IMadeIt_bee/bee.wav"),
        O("obj_rustle_b", 1.2f, "qubodup_rustle/rustle05.wav"),
        O("obj_frog_touch", 1.5f, "EZduzziteh_frog/croak_01.mp3"),
        O("obj_splash", 1.5f, "rubberduck_100cc0/splash_01.ogg"),
        O("obj_bucket_touch", 1, "Kenney_RPG/metalPot1.ogg"),
        O("obj_bucket_splash", 1.5f, "rubberduck_100cc0/splash_02.ogg"),
        O("obj_scarecrow_touch", 1.5f, "Kenney_RPG/creak1.ogg"),
        O("obj_crows", .8f, "IgnasD/Crows.ogg"),
        O("obj_rustle_c", 1.2f, "qubodup_rustle/rustle16.wav"),
        L(
            "biome_snow",
            "qubodup_wet_snow/snow_step_wet-01.wav",
            "qubodup_wet_snow/snow_step_wet-02.wav",
            "qubodup_wet_snow/snow_step_wet-03.wav",
            "qubodup_wet_snow/snow_step_wet-04.wav",
            "qubodup_wet_snow/snow_step_wet-06.wav",
            "qubodup_wet_snow/snow_step_wet-08.wav",
            "qubodup_wet_snow/snow_step_wet-09.wav"
        ),
        // Soft steps through grass: the bee is the beehive's own sound and is not played by walking.
        L(
            "biome_flower",
            "Fantozzi_footsteps/Fantozzi-SandL1.ogg",
            "Fantozzi_footsteps/Fantozzi-SandR1.ogg",
            "Fantozzi_footsteps/Fantozzi-SandL2.ogg",
            "Fantozzi_footsteps/Fantozzi-SandR2.ogg",
            "Fantozzi_footsteps/Fantozzi-SandL3.ogg",
            "Fantozzi_footsteps/Fantozzi-SandR3.ogg"
        ),
        L(
            "biome_swamp",
            "rubberduck_mud/mud_01.ogg",
            "rubberduck_mud/mud_02.ogg",
            "rubberduck_mud/mud_03.ogg",
            "rubberduck_mud/mud_04.ogg",
            "rubberduck_mud/mud_05.ogg",
            "rubberduck_mud/mud_06.ogg"
        ),
        L(
            "biome_leaves",
            "TinyWorlds_steps/leaves01.ogg",
            "TinyWorlds_steps/leaves02.ogg",
            "TinyWorlds_steps/leaves01.ogg",
            "TinyWorlds_steps/leaves02.ogg"
        ),
        O("cue_lure", 1.5f, "Kenney_Interface/pluck_001.ogg"),
    };

    // Which prepared clip each definition plays: touch (the object itself) and effect (what it causes), both at the touch.
    static readonly (string asset, string touch, string effect)[] ObjectClips =
    {
        ("Object Bell", "obj_bell_touch", null),
        ("Object Basket", "obj_crate_touch", "obj_food_spill"),
        ("Object Snowman", "obj_snowman_touch", null),
        ("Object Pine", "obj_rustle_a", "obj_fruit_drop"),
        ("Object Beehive", "obj_beehive_touch", "obj_bees"),
        ("Object Apple Tree", "obj_rustle_b", "obj_fruit_drop"),
        ("Object Frog", "obj_frog_touch", "obj_splash"),
        ("Object Bait Bucket", "obj_bucket_touch", "obj_bucket_splash"),
        ("Object Scarecrow", "obj_scarecrow_touch", "obj_crows"),
        ("Object Oak", "obj_rustle_c", "obj_fruit_drop"),
    };
    static readonly (string asset, string loop)[] BiomeClips =
    {
        ("Biome Snow", "biome_snow"),
        ("Biome Flower", "biome_flower"),
        ("Biome Swamp", "biome_swamp"),
        ("Biome Leaves", "biome_leaves"),
    };

    /// <summary>Run: unity command run_script --file Tools/Setup/PrepareSounds.cs --entry PrepareSounds.ApplyObjects</summary>
    public static object ApplyObjects() => ApplyObjectJobs(ObjectJobs);

    /// <summary>Only the flower field's loop, leaving every other prepared sound as it is.</summary>
    public static object ApplyFlowerLoop() =>
        ApplyObjectJobs(Array.FindAll(ObjectJobs, job => job.output == "biome_flower"));

    public static object ApplyShortObjectSounds() =>
        ApplyObjectJobs(Array.FindAll(ObjectJobs, job => job.output == "obj_crows" || job.output == "obj_bees"));

    static object ApplyObjectJobs(ObjectJob[] jobs)
    {
        var report = new System.Text.StringBuilder();
        Directory.CreateDirectory(Temp);
        Directory.CreateDirectory(ObjectOutput);
        try
        {
            var files = new System.Collections.Generic.HashSet<string>();
            foreach (var job in jobs)
            foreach (var src in job.sources)
                files.Add(src);
            foreach (var src in files)
                File.Copy(Path.Combine(ObjectSource, src), $"{Temp}/{src.Replace('/', '_')}", true);
            AssetDatabase.Refresh();
            foreach (var job in jobs)
            {
                float[] mono = null;
                int rate = 0;
                foreach (var src in job.sources)
                {
                    string path = $"{Temp}/{src.Replace('/', '_')}";
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    var sample = importer.defaultSampleSettings;
                    sample.loadType = AudioClipLoadType.DecompressOnLoad;
                    importer.defaultSampleSettings = sample;
                    importer.SaveAndReimport();
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    var raw = new float[clip.samples * clip.channels];
                    clip.GetData(raw, 0);
                    var part = Trim(Mono(raw, clip.channels), clip.frequency, job.loop ? .05f : .005f);
                    if (mono == null)
                    {
                        mono = part;
                        rate = clip.frequency;
                    }
                    else
                    {
                        if (clip.frequency != rate)
                            throw new InvalidOperationException(
                                $"{job.output}: sample rates differ ({rate} vs {clip.frequency})"
                            );
                        // A short pause between steps so the loop keeps a walking rhythm.
                        int gap = rate / 8;
                        var joined = new float[mono.Length + gap + part.Length];
                        Array.Copy(mono, joined, mono.Length);
                        Array.Copy(part, 0, joined, mono.Length + gap, part.Length);
                        mono = joined;
                    }
                }
                if (job.loop)
                {
                    if (mono.Length > rate * (LoopMaxSeconds + 1))
                        mono = SteadiestWindow(mono, rate, LoopMaxSeconds);
                    mono = LoopCrossfade(
                        mono,
                        (int)(rate * Mathf.Min(LoopCrossfadeSeconds, mono.Length / (float)rate / 4))
                    );
                }
                else
                {
                    if (job.maxSeconds > 0 && mono.Length > rate * job.maxSeconds)
                        Array.Resize(ref mono, (int)(rate * job.maxSeconds));
                    Fade(
                        mono,
                        (int)(rate * .005f),
                        (int)(rate * (job.output == "obj_crows" || job.output == "obj_bees" ? .15f : .05f))
                    );
                }
                bool softer = job.output == "obj_crows" || job.output == "obj_bees";
                float gain = Level(
                    mono,
                    job.loop ? LoopRmsDb : CueRmsDb - (softer ? 4 : 0),
                    job.loop,
                    out float rmsDb,
                    out float peak
                );
                WriteWav($"{ObjectOutput}/{job.output}.wav", mono, rate);
                report.Append(
                    $"{job.output}.wav {mono.Length / (float)rate:F2}s {rate}Hz gain {20 * Mathf.Log10(gain):+0.0;-0.0}dB → {rmsDb:F1}dB peak {peak:F2}\n"
                );
            }
        }
        finally
        {
            AssetDatabase.DeleteAsset(Temp);
            AssetDatabase.Refresh();
        }
        LinkObjects(report);
        return report.ToString();
    }

    static void LinkObjects(System.Text.StringBuilder report)
    {
        AssetDatabase.Refresh();
        AudioClip Clip(string name)
        {
            if (name == null)
                return null;
            string path = $"{ObjectOutput}/{name}.wav";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            var sample = importer.defaultSampleSettings;
            sample.loadType = AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat = AudioCompressionFormat.Vorbis;
            sample.quality = .7f;
            importer.defaultSampleSettings = sample;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        foreach (var (asset, touch, effect) in ObjectClips)
        {
            var d = AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>(
                $"Assets/_Project/Games/MoleHunt/Settings/Objects/{asset}.asset"
            );
            if (!d)
                throw new InvalidOperationException("definition missing: " + asset);
            d.touchClip = Clip(touch);
            d.effectClip = Clip(effect);
            EditorUtility.SetDirty(d);
        }
        foreach (var (asset, loop) in BiomeClips)
        {
            var d = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(
                $"Assets/_Project/Games/SignalHunter/Settings/Biomes/{asset}.asset"
            );
            if (!d)
                throw new InvalidOperationException("biome missing: " + asset);
            d.movementLoop = Clip(loop);
            EditorUtility.SetDirty(d);
        }
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
            "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
        );
        settings.lureCueClip = Clip("cue_lure");
        settings.sensorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/_Project/Engine/Audio/Objects/cue_sensor_notification.mp3"
        );
        if (!settings.sensorClip)
            throw new InvalidOperationException("sensor notification clip missing");
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        report.Append("linked: 10 object definitions, 4 biome loops, lure and sensor cues");
    }

    public static object Apply()
    {
        var report = new System.Text.StringBuilder();
        Directory.CreateDirectory(Temp);
        try
        {
            foreach (var job in Jobs)
                File.Copy(Path.Combine(Source, job.source + ".mp3"), $"{Temp}/{job.source}.mp3", true);
            AssetDatabase.Refresh();
            foreach (var job in Jobs)
            {
                string path = $"{Temp}/{job.source}.mp3";
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var sample = importer.defaultSampleSettings;
                sample.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = sample;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var raw = new float[clip.samples * clip.channels];
                clip.GetData(raw, 0);
                var mono = Mono(raw, clip.channels);
                int rate = clip.frequency;
                // Loops drop quiet ends; one-shots keep their natural decay.
                mono = Trim(mono, rate, job.loop.HasValue ? .05f : .005f);
                if (job.loop.HasValue)
                {
                    if (mono.Length > rate * (LoopMaxSeconds + 1))
                        mono = SteadiestWindow(mono, rate, LoopMaxSeconds);
                    mono = LoopCrossfade(
                        mono,
                        (int)(rate * Mathf.Min(LoopCrossfadeSeconds, mono.Length / (float)rate / 4))
                    );
                }
                else
                {
                    if (job.maxSeconds > 0 && mono.Length > rate * job.maxSeconds)
                        Array.Resize(ref mono, (int)(rate * job.maxSeconds));
                    Fade(mono, (int)(rate * .005f), (int)(rate * (job.output == "burrow_emerge" ? .3f : .03f)));
                }
                float gain = Level(
                    mono,
                    job.loop.HasValue ? LoopRmsDb : CueRmsDb,
                    job.loop.HasValue,
                    out float rmsDb,
                    out float peak
                );
                string file = $"{Output}/{job.output}.wav";
                WriteWav(file, mono, rate);
                report.Append(
                    $"{job.source}→{job.output}.wav {mono.Length / (float)rate:F2}s {rate}Hz gain {20 * Mathf.Log10(gain):+0.0;-0.0}dB → {rmsDb:F1}dB peak {peak:F2}\n"
                );
            }
        }
        finally
        {
            AssetDatabase.DeleteAsset(Temp);
            AssetDatabase.Refresh();
        }
        Link(report);
        return report.ToString();
    }

    static float[] Mono(float[] data, int channels)
    {
        var mono = new float[data.Length / channels];
        for (int i = 0; i < mono.Length; i++)
        {
            float sum = 0;
            for (int c = 0; c < channels; c++)
                sum += data[i * channels + c];
            mono[i] = sum / channels;
        }
        return mono;
    }

    // Drop silence before the first and after the last sound above this fraction of the peak (10 ms kept either side).
    static float[] Trim(float[] x, int rate, float fraction)
    {
        float peak = 0;
        foreach (var v in x)
            peak = Mathf.Max(peak, Mathf.Abs(v));
        float threshold = Mathf.Max(.001f, peak * fraction);
        int first = 0,
            last = x.Length - 1;
        while (first < last && Mathf.Abs(x[first]) < threshold)
            first++;
        while (last > first && Mathf.Abs(x[last]) < threshold)
            last--;
        int pad = rate / 100;
        first = Mathf.Max(0, first - pad);
        last = Mathf.Min(x.Length - 1, last + pad);
        var trimmed = new float[last - first + 1];
        Array.Copy(x, first, trimmed, 0, trimmed.Length);
        return trimmed;
    }

    // Long recordings: the window whose 100 ms loudness varies least (no single loud knock in the loop).
    static float[] SteadiestWindow(float[] x, int rate, float seconds)
    {
        int block = rate / 10,
            blocks = x.Length / block,
            span = (int)(seconds * 10);
        var energy = new float[blocks];
        for (int b = 0; b < blocks; b++)
        {
            double e = 0;
            for (int i = 0; i < block; i++)
            {
                float v = x[b * block + i];
                e += v * v;
            }
            energy[b] = Mathf.Sqrt((float)(e / block));
        }
        int best = 0;
        float bestScore = float.MaxValue;
        for (int s = 0; s + span <= blocks; s++)
        {
            float mean = 0,
                max = 0;
            for (int b = s; b < s + span; b++)
            {
                mean += energy[b];
                max = Mathf.Max(max, energy[b]);
            }
            mean /= span;
            if (mean <= 0)
                continue;
            float variance = 0;
            for (int b = s; b < s + span; b++)
                variance += (energy[b] - mean) * (energy[b] - mean);
            float score = Mathf.Sqrt(variance / span) / mean + .5f * (max / mean);
            if (score < bestScore)
            {
                bestScore = score;
                best = s;
            }
        }
        var window = new float[span * block];
        Array.Copy(x, best * block, window, 0, window.Length);
        return window;
    }

    // The tail is blended under the head with an equal-power fade, so the last sample flows into the first.
    static float[] LoopCrossfade(float[] x, int fade)
    {
        int n = x.Length - fade;
        var y = new float[n];
        Array.Copy(x, y, n);
        for (int i = 0; i < fade; i++)
        {
            float t = (i + .5f) / fade;
            y[i] = x[i] * Mathf.Sin(t * Mathf.PI / 2) + x[n + i] * Mathf.Cos(t * Mathf.PI / 2);
        }
        return y;
    }

    static void Fade(float[] x, int fadeIn, int fadeOut)
    {
        for (int i = 0; i < fadeIn && i < x.Length; i++)
            x[i] *= i / (float)fadeIn;
        for (int i = 0; i < fadeOut && i < x.Length; i++)
            x[x.Length - 1 - i] *= i / (float)fadeOut;
    }

    // Gain to the target RMS. One-shots are held below the peak limit; loops reach the target and their few loud
    // splashes/knocks are rounded off by a soft limiter so every floor plays at the same loudness.
    static float Level(float[] x, float targetDb, bool limit, out float rmsDb, out float peak)
    {
        double sum = 0;
        peak = 0;
        foreach (var v in x)
        {
            sum += v * v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        float rms = Mathf.Sqrt((float)(sum / x.Length));
        float gain = Mathf.Pow(10, targetDb / 20) / Mathf.Max(rms, 1e-6f);
        if (!limit)
            gain = Mathf.Min(gain, PeakLimit / Mathf.Max(peak, 1e-6f));
        const float knee = .6f;
        sum = 0;
        peak = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float v = x[i] * gain,
                a = Mathf.Abs(v);
            if (limit && a > knee)
                v = Mathf.Sign(v) * (knee + (PeakLimit - knee) * (float)Math.Tanh((a - knee) / (PeakLimit - knee)));
            x[i] = v;
            sum += v * v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        rmsDb = 20 * Mathf.Log10(Mathf.Sqrt((float)(sum / x.Length)));
        return gain;
    }

    static void WriteWav(string path, float[] samples, int rate)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = samples.Length * 2;
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + bytes);
        w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        w.Write(bytes);
        foreach (var s in samples)
            w.Write((short)Mathf.RoundToInt(Mathf.Clamp(s, -1, 1) * 32767));
    }

    static void Link(System.Text.StringBuilder report)
    {
        AssetDatabase.Refresh();
        AudioClip Clip(string name)
        {
            string path = $"{Output}/{name}.wav";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            var sample = importer.defaultSampleSettings;
            sample.loadType = AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat = AudioCompressionFormat.Vorbis;
            sample.quality = .7f;
            importer.defaultSampleSettings = sample;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(
            "Assets/_Project/Games/MoleHunt/Settings/GameSettings.asset"
        );
        Undo.RecordObject(settings, "Link prepared sounds");
        foreach (var job in Jobs)
            if (job.loop.HasValue)
                settings.Feedback(job.loop.Value).movementLoop = Clip(job.output);
        settings.scareClip = Clip("ui_startle");
        settings.successClip = Clip("ui_success");
        settings.failureClip = Clip("ui_failure");
        settings.flashClip = Clip("ui_flash");
        settings.emergeClip = Clip("burrow_emerge");
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        report.Append("linked to GameSettings");
    }
}
