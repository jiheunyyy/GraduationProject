using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;

namespace MoleHunt.Prototype.Editor
{
    /// <summary>Stage 2 colour analysis: brightness hysteresis, unclassifiable pixels, shape/colour split, votes, smoothing sources.</summary>
    public static class FloorColorVerification
    {
        static List<string> checks;
        static void Check(bool value, string label) { if (!value) throw new Exception("FAILED: " + label); checks.Add(label); }

        [MenuItem("Mole Hunt/Prototype/Verify Floor Colour Analysis")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var rule = new PrototypeColorRule(.2f, .42f); var analysis = FloorAnalysisRule.Default;
            FloorColorVerdict Classify(Color c, FloorBrightness b = FloorBrightness.Normal) => FloorColorAnalysis.Classify(c, rule, b, analysis);

            // 1. The legacy rule is preserved in Normal frames for every colour it classifies.
            bool same = true;
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
                if (Classify(FloorMaterials.Tint(m)).Material != m) same = false;
            foreach (float degrees in new[] { 0, 30, 55, 100, 150, 175, 195, 230, 280, 325, 350 })
            {
                var c = Color.HSVToRGB(degrees / 360, .8f, .8f);
                if (Classify(c).Material != FloorMaterials.Classify(c, rule)) same = false;
            }
            Check(same, "stage-2 classification agrees with the legacy HSV rule in Normal frames");
            var phone = new PrototypeColorRule(.2f, .42f);
            Check(FloorColorAnalysis.Classify(new Color(53 / 255f, 89 / 255f, 95 / 255f), phone, FloorBrightness.Normal, analysis).Material == FloorMaterial.Grass
                && FloorColorAnalysis.Classify(new Color(45 / 255f, 50 / 255f, 60 / 255f), phone, FloorBrightness.Normal, analysis).Material == FloorMaterial.Stone,
                "phone teal-green and dark noisy pixels keep their legacy results");

            // 2. Unclassifiable pixels: near black always, suspected blown-out only in Bright frames.
            Check(!Classify(new Color(.05f, .05f, .05f)).Known, "near-black pixel is unclassifiable (no longer forced to Stone)");
            var white = new Color(.97f, .97f, .97f);
            Check(!Classify(white, FloorBrightness.Bright).Known && Classify(white).Material == FloorMaterial.Stone,
                "a blown-out suspect is unclassifiable only in a Bright frame; in Normal it is Stone");

            // 3. Confidence per path: a white tile read as Stone is confident, not penalised for low saturation.
            var tile = Classify(new Color(200 / 255f, 200 / 255f, 195 / 255f));
            var lawn = Classify(Color.HSVToRGB(120 / 360f, .7f, .6f));
            var edgeGreen = Classify(Color.HSVToRGB(72 / 360f, .25f, .6f));
            Check(tile.Material == FloorMaterial.Stone && tile.Confidence >= .6f, $"white tile → Stone with confidence ≥ 0.6 ({tile.Confidence:F2})");
            Check(lawn.Material == FloorMaterial.Grass && lawn.Confidence > edgeGreen.Confidence, "a hue near the band centre is more confident than one at the edge");
            Check(Classify(Color.HSVToRGB(120 / 360f, .7f, .6f), FloorBrightness.Dark).Confidence < lawn.Confidence, "Dark frames reduce confidence");
            // Hue 60° (yellow): the legacy teal-green special case does not apply, so the grey threshold decides.
            Check(Classify(Color.HSVToRGB(60 / 360f, .16f, .6f)).Material == FloorMaterial.Stone, "Normal: saturation 0.16 is below the 0.2 grey threshold");
            Check(Classify(Color.HSVToRGB(60 / 360f, .16f, .6f), FloorBrightness.Dark).Material == FloorMaterial.Sand,
                "Dark: the grey threshold relaxes (×0.75) so the same faint yellow reads as sand");

            // 4. Brightness hysteresis.
            var tracker = new BrightnessTracker();
            Check(tracker.Update(.20f) == FloorBrightness.Normal && tracker.Update(.17f) == FloorBrightness.Dark, "enters Dark below 0.18");
            Check(tracker.Update(.20f) == FloorBrightness.Dark && tracker.Update(.25f) == FloorBrightness.Normal, "leaves Dark only above 0.24");
            Check(tracker.Update(.77f) == FloorBrightness.Bright && tracker.Update(.72f) == FloorBrightness.Bright && tracker.Update(.69f) == FloorBrightness.Normal,
                "enters Bright above 0.76 and leaves only below 0.70");

            // 5. Gray-world gains are bounded and ease towards the target.
            var gray = new GrayWorldBalance { UpdateRate = 1 };
            gray.Update(.9f, .5f, .5f);
            Check(gray.Gains.x < 1 && gray.Gains.y > 1 && gray.Gains.y <= gray.MaximumGain && gray.Gains.x >= gray.MinimumGain, "gray-world pulls the strong channel down and the weak ones up within bounds");
            gray.Update(.1f, .9f, .9f); gray.Update(.1f, .9f, .9f);
            Check(Mathf.Abs(gray.Gains.x - gray.MaximumGain) < .0001f, "gain is clamped at the maximum");
            var slow = new GrayWorldBalance { UpdateRate = .1f }; slow.Update(.9f, .5f, .5f);
            Check(Mathf.Abs(slow.Gains.y - 1) < .1f, "update rate limits the per-frame change");

            // 6. Sample filter: shape and colour are independent.
            var busy = FloorSampleFilter.Evaluate(255, 192, 1, .25f, 3, new Vector3(.3f, 0, .3f), 1, .05f, 20, .4f, .15f);
            Check(busy.Shape && !busy.Color, "a busy colour patch is still floor (shape passes, colour fails)");
            Check(!FloorSampleFilter.Evaluate(100, 192, 1, .25f, 3, Vector3.zero, 1, .05f, 20, 0, .15f).Shape, "low depth confidence fails shape");
            Check(!FloorSampleFilter.Evaluate(255, 192, 1, .25f, 3, new Vector3(0, .2f, 0), 1, .05f, 20, 0, .15f).Shape, "a point above the floor fails shape");
            Check(!FloorSampleFilter.Evaluate(255, 192, 4, .25f, 3, Vector3.zero, 4, .05f, 20, 0, .15f).Shape, "out of range fails shape");
            Check(FloorSampleFilter.Evaluate(255, 192, 1, .25f, 3, Vector3.zero, 1, .05f, 20, .05f, .15f).Color, "a uniform patch passes colour");

            // 7. Votes: confirmation needs count, share, margin and weight; the window forgets early misreads.
            var voteRule = new MaterialVoteRule(8, 3, .6f, .2f, 1f);
            var b = new FloorGridBuilder(.1f, voteRule: voteRule);
            var p = new Vector3(.05f, 0, .05f);
            Check(b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1) && b.Freeze(1)[b.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null, "one vote is not a confirmation");
            Check(!b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1), "a second identical vote changes nothing yet (no revision)");
            Check(b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1), "the third vote confirms the material (revision)");
            var g = b.Freeze(1); var cell = g[g.Index(new Vector2(.05f, .05f))];
            Check(cell.DirectMaterial == FloorMaterial.Grass && cell.Material == FloorMaterial.Grass && cell.Source == MaterialSource.Direct && cell.DirectConfidence > .5f,
                "confirmed vote sets DirectMaterial, Material and Source=Direct");
            Check(!b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1), "a repeated confirming vote does not raise the revision");
            var tie = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(16, 3, .6f, .2f, 1f));
            for (int i = 0; i < 5; i++) tie.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1);
            for (int i = 0; i < 5; i++) tie.Observe(p, Color.blue, 1, 1, FloorMaterial.Water, .98f);
            var tg = tie.Freeze(1);
            Check(tg[tg.Index(new Vector2(.05f, .05f))].DirectMaterial == null, "grass 5.0 vs water 4.9 is Unknown, not a confident grass");
            var window = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(4, 3, .6f, .2f, 1f));
            for (int i = 0; i < 3; i++) window.Observe(p, Color.blue, 1, 1, FloorMaterial.Water, 1);
            Check(window.Freeze(1)[window.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == FloorMaterial.Water, "early misreads confirm water first");
            for (int i = 0; i < 4; i++) window.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1);
            Check(window.Freeze(1)[window.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == FloorMaterial.Grass, "once they leave the window the correct reading takes over");
            var weak = new FloorGridBuilder(.1f, voteRule: voteRule);
            for (int i = 0; i < 3; i++) weak.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, .1f);
            Check(weak.Freeze(1)[weak.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null, "three near-zero votes do not confirm (minimum weight)");
            b.ClearVotes();
            Check(b.Freeze(1)[b.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null && b.ObservedCount == 1, "clearing votes keeps the floor and drops the material");

            // 8. Colour never gates the floor: same walkable area with and without usable colour.
            var withColour = new FloorGridBuilder(.1f); var withoutColour = new FloorGridBuilder(.1f);
            for (int x = 0; x < 10; x++) for (int z = 0; z < 10; z++)
            {
                var q = new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f);
                withColour.Observe(q, Color.gray, 1, 1, FloorMaterial.Stone, 1);
                withoutColour.Observe(q, Color.gray, 1, .2f, null);
            }
            Check(withColour.ObservedCount == withoutColour.ObservedCount && Mathf.Abs(withColour.Freeze(1).WalkableArea - withoutColour.Freeze(1).WalkableArea) < .0001f,
                "unusable colour leaves the observed and walkable area unchanged");
            Check(withoutColour.Freeze(1).UnknownCount == 100 && withoutColour.Freeze(1).MaterialAt(new Vector2(.5f, .5f)) == FloorMaterial.Earth,
                "cells without any classification are Unknown and still sound like Earth");

            // 9. Smoothing: Material changes, DirectMaterial does not; sources are marked.
            var smooth = new FloorGridBuilder(.1f, voteRule: voteRule);
            for (int x = 0; x < 7; x++) for (int z = 0; z < 7; z++)
            {
                var q = new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f);
                bool odd = x == 3 && z == 3, blank = x == 1 && z == 1;
                for (int i = 0; i < 3; i++) smooth.Observe(q, Color.green, 1, 1, blank ? (FloorMaterial?)null : odd ? FloorMaterial.Water : FloorMaterial.Grass, 1);
            }
            var sg = smooth.Freeze(1).WithSmoothedMaterials(.25f);
            var oddCell = sg[sg.Index(new Vector2(.35f, .35f))]; var blankCell = sg[sg.Index(new Vector2(.15f, .15f))]; var plain = sg[sg.Index(new Vector2(.55f, .55f))];
            Check(oddCell.Material == FloorMaterial.Grass && oddCell.DirectMaterial == FloorMaterial.Water && oddCell.Source == MaterialSource.Interpolated,
                "a lone water reading sounds like the surrounding grass but keeps its direct classification");
            Check(blankCell.Material == FloorMaterial.Grass && blankCell.DirectMaterial == null && blankCell.Source == MaterialSource.Interpolated,
                "an unclassified cell borrows the neighbourhood material and stays without direct classification");
            Check(plain.Source == MaterialSource.Direct && plain.DirectMaterial == FloorMaterial.Grass, "unchanged cells stay Direct");
            var lonely = new FloorGridBuilder(.1f); lonely.Observe(p, Color.gray, 1, .2f, null);
            var lg = lonely.Freeze(1).WithSmoothedMaterials(.25f);
            Check(lg[lg.Index(new Vector2(.05f, .05f))].Source == MaterialSource.Unknown, "no classified neighbour: stays Unknown");

            // 10. White floor: Unknown rate stays low even in Bright frames with camera noise.
            var random = new System.Random(7); int unknown = 0, total = 0;
            foreach (var brightness in new[] { FloorBrightness.Normal, FloorBrightness.Bright })
                for (int i = 0; i < 200; i++)
                {
                    float n() => (float)(random.NextDouble() * 30 - 15) / 255f;
                    var c = new Color(Mathf.Clamp01(200 / 255f + n()), Mathf.Clamp01(200 / 255f + n()), Mathf.Clamp01(195 / 255f + n()));
                    total++; if (!Classify(c, brightness).Known) unknown++;
                }
            Check(unknown <= total * .1f, $"white tile synthetic samples: Unknown {unknown}/{total} ≤ 10%");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
