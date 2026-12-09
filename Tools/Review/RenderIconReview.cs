using System;
using System.IO;
using ArHunt;
using UnityEngine;

public static class RenderIconReview
{
    public static object Before() => Render("before");

    public static object After() => Render("after");

    static object Render(string version)
    {
        const int width = 720,
            height = 220;
        var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
        var pixels = new Color[width * height];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = CozyGui.Cream;
        var names = new[] { "Gear", "Mic", "Check", "Obstacle", "Sensor", "Box" };
        var previous = RenderTexture.active;
        try
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (!Enum.TryParse(names[i], out CozyIcon icon))
                    icon = CozyIcon.Target;
                var rt = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32);
                var readable = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                try
                {
                    Graphics.Blit(CozyIcons.Get(icon), rt);
                    RenderTexture.active = rt;
                    readable.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                    readable.Apply();
                    var sizes = new[] { 80, 40, 24 };
                    var bottoms = new[] { 122, 64, 18 };
                    for (int k = 0; k < sizes.Length; k++)
                    {
                        int size = sizes[k],
                            left = i * 120 + (120 - size) / 2;
                        for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float a = readable.GetPixelBilinear((x + .5f) / size, (y + .5f) / size).a;
                            pixels[(bottoms[k] + y) * width + left + x] = Color.Lerp(CozyGui.Cream, CozyGui.Ink, a);
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(readable);
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            sheet.SetPixels(pixels);
            sheet.Apply();
            Directory.CreateDirectory(ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art");
            string path = ArHunt.Editor.VerificationScope.ReviewDirectory + "/Art/icons-" + version + ".png";
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return path;
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(sheet);
        }
    }
}
