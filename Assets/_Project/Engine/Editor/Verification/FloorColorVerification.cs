using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

namespace ArHunt.Editor
{
    /// <summary>Stage 2 colour analysis: brightness hysteresis, unclassifiable pixels, shape/colour split, votes, smoothing sources.</summary>
    public static class FloorColorVerification
    {
        static List<string> checks;

        static void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAILED: " + label);
            checks.Add(label);
        }

        [MenuItem("AR Hunt/Verify Floor Colour Analysis")]
        public static void FromMenu() => Debug.Log(Run());

        public static object Run()
        {
            checks = new List<string>();
            var rule = new FloorColorRule(.2f, .42f);
            var analysis = FloorAnalysisRule.Default;
            FloorColorVerdict Classify(Color c, FloorBrightness b = FloorBrightness.Normal) =>
                FloorColorAnalysis.Classify(c, rule, b, analysis);

            // 1. The legacy rule is preserved in Normal frames for every colour it classifies.
            bool same = true;
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
                if (Classify(FloorMaterials.Tint(m)).Material != m)
                    same = false;
            foreach (float degrees in new[] { 0, 30, 55, 100, 150, 175, 195, 230, 280, 325, 350 })
            {
                var c = Color.HSVToRGB(degrees / 360, .8f, .8f);
                if (Classify(c).Material != FloorMaterials.Classify(c, rule))
                    same = false;
            }
            Check(same, "stage-2 classification agrees with the legacy HSV rule in Normal frames");
            var phone = new FloorColorRule(.2f, .42f);
            foreach (float value in new[] { .2f, .25f, .5f, .8f })
            {
                Check(
                    Classify(Color.HSVToRGB(0, .3f, value)).Material == FloorMaterial.Wood
                        && Classify(Color.HSVToRGB(120 / 360f, .3f, value)).Material == FloorMaterial.Grass
                        && Classify(Color.HSVToRGB(230 / 360f, .3f, value)).Material == FloorMaterial.Water,
                    $"chromatic red/green/blue retain their family at brightness {value}"
                );
                Check(
                    Classify(new Color(140 / 255f, 128 / 255f, 134 / 255f) * value).Material
                        == (
                            value * 140 / 255f < FloorMaterials.BlackBrightness
                                ? (FloorMaterial?)null
                                : FloorMaterial.Wood
                        ),
                    $"pale pink uses chromatic ratios, with near-black samples left unknown ({value})"
                );
            }
            Check(
                Classify(Color.HSVToRGB(30 / 360f, .3f, .25f)).Material == FloorMaterial.Earth
                    && Classify(Color.HSVToRGB(30 / 360f, .3f, .8f)).Material == FloorMaterial.Wood,
                "brightness separates dark earth from light wood only after identifying the brown hue family"
            );
            var palePaving = new Color(140 / 255f, 128 / 255f, 134 / 255f);
            Check(
                Classify(palePaving).Material == FloorMaterial.Wood && !GrayWorldBalance.IsReference(palePaving),
                "phone pale pink sample remains coloured and cannot neutralize the white balance"
            );
            Check(
                Classify(new Color(153 / 255f, 145 / 255f, 153 / 255f)).Material == FloorMaterial.Stone,
                "near-neutral purple-grey sample is not forced to red"
            );
            var debugBuilder = new FloorGridBuilder(.1f);
            for (int i = 0; i < 3; i++)
            {
                debugBuilder.Observe(new Vector3(.05f, 0, .05f), Color.gray, 1, 1, null, 0);
                debugBuilder.Observe(new Vector3(.15f, 0, .05f), Color.gray, 1, 1, FloorMaterial.Earth, 1);
            }
            var debugMesh = BoardView.BuildCellMesh(
                "Unknown colour verification",
                debugBuilder.Freeze(1),
                -1,
                .016f,
                0,
                (int)FloorMaterial.Earth
            );
            try
            {
                Check(
                    debugMesh.vertexCount == 4,
                    "debug Earth tint includes confirmed Earth only, never unknown fallback cells"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(debugMesh);
            }
            foreach (
                var red in new[] { new Color(.9f, .75f, .76f), new Color(.95f, .8f, .79f), new Color(.85f, .72f, .7f) }
            )
            foreach (FloorBrightness light in Enum.GetValues(typeof(FloorBrightness)))
            {
                var verdict = Classify(red, light);
                Check(
                    verdict.Material == FloorMaterial.Wood && verdict.Confidence >= .3f,
                    $"faded red paving remains coloured in {light}: {red}"
                );
            }
            Check(
                Classify(new Color(.85f, .82f, .8f)).Material == FloorMaterial.Stone,
                "warm neutral grey remains Stone"
            );
            Check(
                FloorColorAnalysis
                    .Classify(new Color(53 / 255f, 89 / 255f, 95 / 255f), phone, FloorBrightness.Normal, analysis)
                    .Material == FloorMaterial.Grass
                    && FloorColorAnalysis
                        .Classify(new Color(45 / 255f, 50 / 255f, 60 / 255f), phone, FloorBrightness.Normal, analysis)
                        .Material == FloorMaterial.Water,
                "phone teal-green stays grass and dark blue is no longer forced to grey"
            );

            // 2. Unclassifiable pixels: near black always, suspected blown-out only in Bright frames.
            Check(
                !Classify(new Color(.05f, .05f, .05f)).Known,
                "near-black pixel is unclassifiable (no longer forced to Stone)"
            );
            var white = new Color(.97f, .97f, .97f);
            Check(
                !Classify(white, FloorBrightness.Bright).Known && Classify(white).Material == FloorMaterial.Stone,
                "a blown-out suspect is unclassifiable only in a Bright frame; in Normal it is Stone"
            );

            // 3. Confidence per path: a white tile read as Stone is confident, not penalised for low saturation.
            var tile = Classify(new Color(200 / 255f, 200 / 255f, 195 / 255f));
            var lawn = Classify(Color.HSVToRGB(120 / 360f, .7f, .6f));
            var edgeGreen = Classify(Color.HSVToRGB(72 / 360f, .25f, .6f));
            Check(
                tile.Material == FloorMaterial.Stone && tile.Confidence >= .6f,
                $"white tile → Stone with confidence ≥ 0.6 ({tile.Confidence:F2})"
            );
            Check(
                lawn.Material == FloorMaterial.Grass && lawn.Confidence > edgeGreen.Confidence,
                "a hue near the band centre is more confident than one at the edge"
            );
            Check(
                Classify(Color.HSVToRGB(120 / 360f, .7f, .6f), FloorBrightness.Dark).Confidence < lawn.Confidence,
                "Dark frames reduce confidence"
            );
            // Hue 60° (yellow): the legacy teal-green special case does not apply, so the grey threshold decides.
            Check(
                Classify(Color.HSVToRGB(60 / 360f, .16f, .6f)).Material == FloorMaterial.Stone,
                "Normal: saturation 0.16 is below the 0.2 grey threshold"
            );
            Check(
                Classify(Color.HSVToRGB(60 / 360f, .16f, .6f), FloorBrightness.Dark).Material == FloorMaterial.Stone,
                "Frame brightness cannot change the chromatic classification of the same pixel"
            );

            // 4. Brightness hysteresis.
            var tracker = new BrightnessTracker();
            Check(
                tracker.Update(.20f) == FloorBrightness.Normal && tracker.Update(.17f) == FloorBrightness.Dark,
                "enters Dark below 0.18"
            );
            Check(
                tracker.Update(.20f) == FloorBrightness.Dark && tracker.Update(.25f) == FloorBrightness.Normal,
                "leaves Dark only above 0.24"
            );
            Check(
                tracker.Update(.77f) == FloorBrightness.Bright
                    && tracker.Update(.72f) == FloorBrightness.Bright
                    && tracker.Update(.69f) == FloorBrightness.Normal,
                "enters Bright above 0.76 and leaves only below 0.70"
            );

            // 5. Gray-world gains are bounded and ease towards the target.
            var gray = new GrayWorldBalance { UpdateRate = 1 };
            gray.Update(.9f, .5f, .5f);
            Check(
                gray.Gains.x < 1
                    && gray.Gains.y > 1
                    && gray.Gains.y <= gray.MaximumGain
                    && gray.Gains.x >= gray.MinimumGain,
                "gray-world pulls the strong channel down and the weak ones up within bounds"
            );
            gray.Update(.1f, .9f, .9f);
            gray.Update(.1f, .9f, .9f);
            Check(Mathf.Abs(gray.Gains.x - gray.MaximumGain) < .0001f, "gain is clamped at the maximum");
            var slow = new GrayWorldBalance { UpdateRate = .1f };
            slow.Update(.9f, .5f, .5f);
            Check(Mathf.Abs(slow.Gains.y - 1) < .1f, "update rate limits the per-frame change");

            // 6. Sample filter: shape and colour are independent.
            var busy = FloorSampleFilter.Evaluate(
                255,
                192,
                1,
                .25f,
                3,
                new Vector3(.3f, 0, .3f),
                1,
                .05f,
                20,
                .4f,
                .15f
            );
            Check(busy.Shape && !busy.Color, "a busy colour patch is still floor (shape passes, colour fails)");
            Check(
                !FloorSampleFilter.Evaluate(100, 192, 1, .25f, 3, Vector3.zero, 1, .05f, 20, 0, .15f).Shape,
                "low depth confidence fails shape"
            );
            Check(
                !FloorSampleFilter.Evaluate(255, 192, 1, .25f, 3, new Vector3(0, .2f, 0), 1, .05f, 20, 0, .15f).Shape,
                "a point above the floor fails shape"
            );
            Check(
                !FloorSampleFilter.Evaluate(255, 192, 4, .25f, 3, Vector3.zero, 4, .05f, 20, 0, .15f).Shape,
                "out of range fails shape"
            );
            Check(
                FloorSampleFilter.Evaluate(255, 192, 1, .25f, 3, Vector3.zero, 1, .05f, 20, .05f, .15f).Color,
                "a uniform patch passes colour"
            );

            // 7. Votes: confirmation needs count, share, margin and weight; the window forgets early misreads.
            var voteRule = new MaterialVoteRule(8, 3, .6f, .2f, 1f);
            var b = new FloorGridBuilder(.1f, voteRule: voteRule);
            var p = new Vector3(.05f, 0, .05f);
            Check(
                b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1)
                    && b.Freeze(1)[b.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null,
                "one vote is not a confirmation"
            );
            Check(
                !b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1),
                "a second identical vote changes nothing yet (no revision)"
            );
            Check(
                b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1),
                "the third vote confirms the material (revision)"
            );
            var g = b.Freeze(1);
            var cell = g[g.Index(new Vector2(.05f, .05f))];
            Check(
                cell.DirectMaterial == FloorMaterial.Grass
                    && cell.Material == FloorMaterial.Grass
                    && cell.Source == MaterialSource.Direct
                    && cell.DirectConfidence > .5f,
                "confirmed vote sets DirectMaterial, Material and Source=Direct"
            );
            Check(
                !b.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1),
                "a repeated confirming vote does not raise the revision"
            );
            var tie = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(16, 3, .6f, .2f, 1f));
            for (int i = 0; i < 5; i++)
                tie.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1);
            for (int i = 0; i < 5; i++)
                tie.Observe(p, Color.blue, 1, 1, FloorMaterial.Water, .98f);
            var tg = tie.Freeze(1);
            Check(
                tg[tg.Index(new Vector2(.05f, .05f))].DirectMaterial == null,
                "grass 5.0 vs water 4.9 is Unknown, not a confident grass"
            );
            var window = new FloorGridBuilder(.1f, voteRule: new MaterialVoteRule(4, 3, .6f, .2f, 1f));
            for (int i = 0; i < 3; i++)
                window.Observe(p, Color.blue, 1, 1, FloorMaterial.Water, 1);
            Check(
                window.Freeze(1)[window.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == FloorMaterial.Water,
                "early misreads confirm water first"
            );
            for (int i = 0; i < 4; i++)
                window.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, 1);
            Check(
                window.Freeze(1)[window.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == FloorMaterial.Grass,
                "once they leave the window the correct reading takes over"
            );
            var weak = new FloorGridBuilder(.1f, voteRule: voteRule);
            for (int i = 0; i < 3; i++)
                weak.Observe(p, Color.green, 1, 1, FloorMaterial.Grass, .1f);
            Check(
                weak.Freeze(1)[weak.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null,
                "three near-zero votes do not confirm (minimum weight)"
            );
            b.ClearVotes();
            Check(
                b.Freeze(1)[b.Freeze(1).Index(new Vector2(.05f, .05f))].DirectMaterial == null && b.ObservedCount == 1,
                "clearing votes keeps the floor and drops the material"
            );

            // 8. Colour never gates the floor: same walkable area with and without usable colour.
            var withColour = new FloorGridBuilder(.1f);
            var withoutColour = new FloorGridBuilder(.1f);
            for (int x = 0; x < 10; x++)
            for (int z = 0; z < 10; z++)
            {
                var q = new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f);
                withColour.Observe(q, Color.gray, 1, 1, FloorMaterial.Stone, 1);
                withoutColour.Observe(q, Color.gray, 1, .2f, null);
            }
            Check(
                withColour.ObservedCount == withoutColour.ObservedCount
                    && Mathf.Abs(withColour.Freeze(1).WalkableArea - withoutColour.Freeze(1).WalkableArea) < .0001f,
                "unusable colour leaves the observed and walkable area unchanged"
            );
            Check(
                withoutColour.Freeze(1).UnknownCount == 100
                    && withoutColour.Freeze(1).MaterialAt(new Vector2(.5f, .5f)) == FloorMaterial.Earth,
                "cells without any classification are Unknown and still sound like Earth"
            );

            // 9. Missing-colour interpolation preserves direct evidence and never propagates inferred colours.
            var halo = new FloorGridBuilder(.1f);
            for (int i = 0; i < 3; i++)
            {
                halo.Observe(new Vector3(.05f, 0, .05f), Color.gray, 1, 1, FloorMaterial.Stone, 1);
                halo.Observe(new Vector3(.15f, 0, .05f), Color.gray, 1, 1, FloorMaterial.Stone, 1);
            }
            var haloGrid = halo.Freeze(1, .5f).WithSmoothedMaterials(.3f);
            var nearPoint = new Vector2(.25f, .05f);
            var near = haloGrid[haloGrid.Index(nearPoint)];
            Check(
                !near.Observed
                    && near.Walkable
                    && near.DirectMaterial == null
                    && near.Source == MaterialSource.Interpolated
                    && haloGrid.MaterialAt(nearPoint) == FloorMaterial.Stone
                    && haloGrid.PlayableCellCount == 2,
                "movement-only cell borrows nearby direct colour for sound without becoming an observation"
            );
            var farPoint = new Vector2(.45f, .05f);
            Check(
                haloGrid[haloGrid.Index(farPoint)].Source == MaterialSource.Unknown
                    && haloGrid.WithSmoothedMaterials(.3f)[haloGrid.Index(farPoint)].Source == MaterialSource.Unknown,
                "one distant donor is insufficient and repeated interpolation never spreads inferred colour"
            );
            var inferredMesh = BoardView.BuildCellMesh(
                "Inferred debug",
                haloGrid,
                -1,
                0,
                0,
                (int)FloorMaterial.Stone,
                MaterialSource.Interpolated
            );
            try
            {
                Check(
                    inferredMesh.vertexCount > 0,
                    "movement-only inferred cells are included in the separate debug layer"
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inferredMesh);
            }
            for (int i = 0; i < 3; i++)
                halo.Observe(new Vector3(nearPoint.x, 0, nearPoint.y), Color.red, 1, 1, FloorMaterial.Wood, 1);
            var measured = halo.Freeze(1, .5f).WithSmoothedMaterials(.3f);
            Check(
                measured[measured.Index(nearPoint)].Source == MaterialSource.Direct
                    && measured.MaterialAt(nearPoint) == FloorMaterial.Wood,
                "new direct measurement replaces interpolation"
            );
            var border = new FloorGridBuilder(.1f);
            for (int i = 0; i < 3; i++)
            for (int z = 0; z < 2; z++)
            {
                border.Observe(new Vector3(.05f, 0, z * .1f + .05f), Color.gray, 1, 1, FloorMaterial.Stone, 1);
                border.Observe(new Vector3(.45f, 0, z * .1f + .05f), Color.red, 1, 1, FloorMaterial.Wood, 1);
            }
            var borderGrid = border.Freeze(1, .5f).WithSmoothedMaterials(.3f);
            Check(
                borderGrid[borderGrid.Index(nearPoint)].Source == MaterialSource.Unknown,
                "equally supported conflicting colours leave the boundary unknown"
            );
            var smooth = new FloorGridBuilder(.1f, voteRule: voteRule);
            for (int x = 0; x < 7; x++)
            for (int z = 0; z < 7; z++)
            {
                var q = new Vector3((x + .5f) * .1f, 0, (z + .5f) * .1f);
                bool odd = x == 3 && z == 3,
                    blank = x == 1 && z == 1;
                for (int i = 0; i < 3; i++)
                    smooth.Observe(
                        q,
                        Color.green,
                        1,
                        1,
                        blank ? (FloorMaterial?)null
                            : odd ? FloorMaterial.Water
                            : FloorMaterial.Grass,
                        1
                    );
            }
            var sg = smooth.Freeze(1).WithSmoothedMaterials(.25f);
            var oddCell = sg[sg.Index(new Vector2(.35f, .35f))];
            var blankCell = sg[sg.Index(new Vector2(.15f, .15f))];
            var plain = sg[sg.Index(new Vector2(.55f, .55f))];
            Check(
                oddCell.Material == FloorMaterial.Water
                    && oddCell.DirectMaterial == FloorMaterial.Water
                    && oddCell.Source == MaterialSource.Direct,
                "a direct water reading survives surrounding grass unchanged"
            );
            Check(
                blankCell.Material == FloorMaterial.Grass
                    && blankCell.DirectMaterial == null
                    && blankCell.Source == MaterialSource.Interpolated,
                "an unclassified cell borrows the neighbourhood material and stays without direct classification"
            );
            Check(
                plain.Source == MaterialSource.Direct && plain.DirectMaterial == FloorMaterial.Grass,
                "unchanged cells stay Direct"
            );
            var lonely = new FloorGridBuilder(.1f);
            lonely.Observe(p, Color.gray, 1, .2f, null);
            var lg = lonely.Freeze(1).WithSmoothedMaterials(.25f);
            Check(
                lg[lg.Index(new Vector2(.05f, .05f))].Source == MaterialSource.Unknown,
                "no classified neighbour: stays Unknown"
            );

            // 10. White floor: Unknown rate stays low even in Bright frames with camera noise.
            var random = new System.Random(7);
            int unknown = 0,
                total = 0;
            foreach (var brightness in new[] { FloorBrightness.Normal, FloorBrightness.Bright })
                for (int i = 0; i < 200; i++)
                {
                    float n() => (float)(random.NextDouble() * 30 - 15) / 255f;
                    var c = new Color(
                        Mathf.Clamp01(200 / 255f + n()),
                        Mathf.Clamp01(200 / 255f + n()),
                        Mathf.Clamp01(195 / 255f + n())
                    );
                    total++;
                    if (!Classify(c, brightness).Known)
                        unknown++;
                }
            Check(unknown <= total * .1f, $"white tile synthetic samples: Unknown {unknown}/{total} ≤ 10%");
            return new { passed = checks.Count, checks = checks.ToArray() };
        }
    }
}
