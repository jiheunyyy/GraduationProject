using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Decodes the OGG files of a folder to 16-bit WAV, for ModelSources/SignalHunter/Tools/build_audio.py (it reads WAV only). The files pass
/// through a temporary Assets folder so Unity decodes them; the folder is removed afterwards.
/// Run: unity command run_script --file Tools/Setup/OggToWav.cs --entry OggToWav.Run --args '["<ogg folder>","<wav folder>"]'
/// </summary>
public static class OggToWav
{
    const string Temp = "Assets/_SoundSource";

    public static object Run(string sourceFolder, string outputFolder)
    {
        var report = new List<string>();
        Directory.CreateDirectory(Temp);
        Directory.CreateDirectory(outputFolder);
        try
        {
            foreach (var file in Directory.GetFiles(sourceFolder, "*.ogg"))
                File.Copy(file, Path.Combine(Temp, Path.GetFileName(file)), true);
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Temp }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var sample = importer.defaultSampleSettings;
                if (
                    sample.loadType != AudioClipLoadType.DecompressOnLoad
                    || sample.compressionFormat != AudioCompressionFormat.PCM
                )
                {
                    sample.loadType = AudioClipLoadType.DecompressOnLoad;
                    sample.compressionFormat = AudioCompressionFormat.PCM;
                    importer.defaultSampleSettings = sample;
                    importer.SaveAndReimport();
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                clip.LoadAudioData();
                var data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
                using (var writer = new BinaryWriter(File.Create(Path.Combine(outputFolder, clip.name + ".wav"))))
                {
                    int bytes = data.Length * 2;
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                    writer.Write(36 + bytes);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                    writer.Write(16);
                    writer.Write((short)1);
                    writer.Write((short)clip.channels);
                    writer.Write(clip.frequency);
                    writer.Write(clip.frequency * clip.channels * 2);
                    writer.Write((short)(clip.channels * 2));
                    writer.Write((short)16);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                    writer.Write(bytes);
                    foreach (float value in data)
                        writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(value * 32767), -32768, 32767));
                }
                report.Add($"{clip.name} {clip.length:F2}s");
            }
        }
        finally
        {
            AssetDatabase.DeleteAsset(Temp);
        }
        return report.ToArray();
    }
}
