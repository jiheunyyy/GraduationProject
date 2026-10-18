using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

public static class VerifyScannedLayout
{
    public static object Run()
    {
        var checks = new List<string>();
        var b = new FloorGridBuilder(.1f);
        for (int x = 0; x < 25; x++) for (int z = 0; z < 25; z++)
            if (x % 5 != 0 && z % 5 != 0)
                b.Observe(new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f), Color.gray, 1, 1);
        var grid = b.Freeze(1);
        if (HoleLayout.TryCreate(grid, 3, .3f, 2, .4f, .3f, 17, 120) != null)
            throw new Exception("Fixture must reproduce strict margin rejection");
        for (int seed = 0; seed < 12; seed++)
        {
            var holes = HoleLayout.TryCreatePlayable(grid, 3, .3f, 2, .1f, .4f, .3f, seed, 120, out var why);
            if (holes == null) throw new Exception(why);
            foreach (var hole in holes) if (!grid[grid.Index(hole)].Observed) throw new Exception("Unobserved hole");
        }
        checks.Add("4 square metres with regular scan gaps starts for 12 seeds; strict layout fails");
        foreach (bool separated in new[] { false, true })
        {
            var patches = new FloorGridBuilder(.1f);
            var centres = new[] { Vector2.zero, new Vector2(separated ? 5 : 1.3f, 0), new Vector2(0, separated ? 5 : 1.3f) };
            foreach (var c in centres) for (int x = 0; x < 4; x++) for (int z = 0; z < 4; z++)
                patches.Observe(new Vector3(c.x + (x + .5f) * .1f, 0, c.y + (z + .5f) * .1f), Color.gray, 1, 1);
            var holes = HoleLayout.TryCreatePlayable(patches.Freeze(1), 5, .3f, 2, .1f, .4f, .3f, 17, 20, out var why);
            if (separated ? holes != null : holes == null || holes.Length != 3) throw new Exception(why);
            checks.Add(separated ? "Disconnected patches remain rejected" : "Fits three holes when five cannot fit");
        }
        return new { passed = checks.Count, checks };
    }
}
