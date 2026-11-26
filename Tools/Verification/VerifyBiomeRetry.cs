using System;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Editor;
using UnityEngine;

public static class VerifyBiomeRetry
{
    public static Task<object> Run() =>
        VerificationScope.RunAsync(async scope =>
        {
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            app.BeginScanning();
            app.Restart();
            int checks = 0;
            int frame = Time.frameCount;
            await Task.Delay(250);
            if (Time.frameCount <= frame)
                throw new Exception("Editor frames not advancing");
            for (int i = 0; i < 5; i++)
            {
                if (!app.StartRound())
                    throw new Exception("Cannot start round");
                var old = app.Biomes;
                var holes = app.Round.PreparedHoles.ToArray();
                app.Restart();
                if (app.Biomes.Seed == old.Seed)
                    throw new Exception("Retry retained biome seed");
                checks++;
                if (!holes.SequenceEqual(app.Round.PreparedHoles))
                    throw new Exception("Retry moved holes");
                checks++;
                if (app.Quests == null)
                    throw new Exception("Missing retry quests");
                checks++;
                await Task.Delay(50);
            }
            return new
            {
                checks,
                retries = 5,
                frames = Time.frameCount - frame,
            };
        });
}
