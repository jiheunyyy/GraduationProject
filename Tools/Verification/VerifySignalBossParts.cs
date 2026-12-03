using System;
using System.Collections.Generic;
using System.IO;
using ArHunt;
using ArHunt.Core;
using SignalHunter;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Every Signal Hunter boss is one mesh, so its hands and feet are told apart by the bones the hit triangle is
/// skinned to. Looks at each boss from the front, as the player does, and requires all four parts to be there.
/// </summary>
public static class VerifySignalBossParts
{
    const int Columns = 96,
        Rows = 128;

    public static object Runtime() => Scan(null);

    /// <summary>The same scan, with one picture per boss written to the folder: each ray's part as a colour.</summary>
    public static object Maps(string folder) => Scan(folder);

    static object Scan(string folder)
    {
        var app = Object.FindAnyObjectByType<HuntSession>();
        var front = app ? app.GetComponent<SignalHunterApp>() : null;
        if (!Application.isPlaying || !front)
            throw new InvalidOperationException("Signal Hunter Play mode required.");
        var checks = new List<string>();
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            checks.Add(label);
        }
        Check(front.catalog.bosses.Length > 0, "The catalog has bosses");
        foreach (var stage in front.catalog.bosses)
        {
            var profile = stage.boss.combatProfile;
            string name = stage.boss.id;
            Check(new List<string>(profile.ValidationErrors()).Count == 0, name + ": the combat profile is valid");
            var host = new GameObject("Boss part scan " + name);
            try
            {
                // Far from the scene: only this model's own surfaces are asked, and nothing else is in the way.
                host.transform.position = new Vector3(0, 500, 0);
                var view = host.AddComponent<BossModelView>();
                view.Initialize(profile);
                var bounds = view.Bounds;
                var count = new int[Enum.GetValues(typeof(BossPart)).Length];
                var map = new Color32[Columns * Rows];
                view.Pick(new Ray(bounds.center + Vector3.forward * 10, Vector3.back), out _, true);
                for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    var origin = new Vector3(
                        Mathf.Lerp(bounds.min.x, bounds.max.x, (column + .5f) / Columns),
                        Mathf.Lerp(bounds.min.y, bounds.max.y, (row + .5f) / Rows),
                        bounds.max.z + 5
                    );
                    var part = view.Pick(new Ray(origin, Vector3.back), out _);
                    count[(int)part]++;
                    map[row * Columns + column] = Colour(part);
                }
                foreach (BossPart part in Enum.GetValues(typeof(BossPart)))
                    if (part != BossPart.Miss)
                        Check(
                            count[(int)part] > 0,
                            $"{name}: {part} can be hit from the front ({count[(int)part]} of {Columns * Rows} rays)"
                        );
                Check(
                    count[(int)BossPart.Body] > count[(int)BossPart.Hand]
                        && count[(int)BossPart.Body] > count[(int)BossPart.Foot],
                    name + ": the body is larger than the hands and larger than the feet"
                );
                if (folder != null)
                {
                    Directory.CreateDirectory(folder);
                    var picture = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false);
                    picture.SetPixels32(map);
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                    Object.Destroy(picture);
                }
            }
            finally
            {
                Object.Destroy(host);
            }
        }
        return new { passed = checks.Count, checks };
    }

    static Color32 Colour(BossPart part) =>
        part switch
        {
            BossPart.Head => new Color32(230, 80, 70, 255),
            BossPart.Body => new Color32(150, 150, 150, 255),
            BossPart.Hand => new Color32(250, 210, 60, 255),
            BossPart.Foot => new Color32(70, 130, 240, 255),
            _ => new Color32(30, 26, 24, 255),
        };
}
