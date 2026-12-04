using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEngine;

public static class VerifyEngineModels
{
    static readonly List<string> checks = new List<string>();

    static void Check(bool value, string text)
    {
        if (!value)
            throw new Exception(text);
        checks.Add(text);
    }

    public static Task<object> Live() =>
        VerificationScope.RunAsync(async scope =>
        {
            checks.Clear();
            bool wasEnabled = scope.App.enabled;
            scope.Defer(() => scope.App.enabled = wasEnabled);
            var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
            Check(Application.isPlaying && app, "Integrated prototype running");
            int firstFrame = Time.frameCount;
            app.BeginScanning();
            app.enabled = false;
            app.Restart();
            await Task.Delay(50);
            Check(app.StartRound(), "Prepared round starts");
            var view = app.boardView;
            var camera = app.desktopInput.playerCamera;
            var originalCameraPosition = camera.transform.position;
            var originalCameraRotation = camera.transform.rotation;
            var root = view.transform.Find("Burrow locations");
            var character = view.GetComponentInChildren<BurrowCharacterMotion>(true);
            try
            {
                Check(root.childCount == app.Simulation.Navigation.Holes.Count, "One dirt burrow per simulation hole");
                Check(
                    character && character.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 7,
                    "Animated mole replaces sphere"
                );
                foreach (Transform hole in root)
                {
                    Check(
                        Mathf.Abs(hole.localScale.x - app.settings.holeVisualDiameter) < .001f,
                        "Configured AR hole size retained"
                    );
                    Check(hole.GetComponent<BurrowSoilMotion>() && hole.Find("RedRim"), "Soil and red rim connected");
                }
                var trap = root.Cast<Transform>().Select(h => h.Find("Preinstalled wooden trap")).Single(t => t);
                Vector3 towardCamera = camera.transform.position - trap.position;
                towardCamera.y = 0;
                Check(
                    Vector3.Dot(trap.TransformDirection(new Vector3(-1, 0, -1).normalized), towardCamera.normalized)
                        > .999f,
                    "Preinstalled trap opening faces starting player"
                );
                Check(
                    trap.GetComponentsInChildren<Collider>(true).Length == 0,
                    "Trap does not obstruct input raycasts"
                );
                var fixedRotation = trap.rotation;
                for (int i = 0; i < 10000 && !app.Simulation.Surfaced; i++)
                    app.Simulation.Tick(.1f);
                Check(app.Simulation.Surfaced, "Simulation reaches a surface event");
                var holePosition = app.Simulation.Navigation.Holes[app.Simulation.CurrentHole];
                var center = app.Frame.ToWorld(holePosition, 0);
                camera.transform.position = center + new Vector3(.22f, .25f, .42f);
                camera.transform.LookAt(center + Vector3.up * .03f);
                view.Present(app.Simulation, true, app.settings.obstacleRadius, 0, false, false, RoundPhase.Emerging);
                Check(!character.gameObject.activeSelf, "Mole hidden underground");
                view.Present(app.Simulation, true, app.settings.obstacleRadius, .5f, false, false, RoundPhase.Emerging);
                for (int i = 0; i < 30 && character.DiggingBlend < .8f; i++)
                    await Task.Delay(50);
                Check(
                    character.gameObject.activeSelf && character.DiggingBlend > .8f,
                    "Emergence drives digging animation"
                );
                view.Present(
                    app.Simulation,
                    true,
                    app.settings.obstacleRadius,
                    1,
                    false,
                    false,
                    RoundPhase.AwaitingLight
                );
                for (int i = 0; i < 30 && character.DiggingBlend > .02f; i++)
                    await Task.Delay(50);
                Check(character.DiggingBlend < .02f, "Surfaced mole returns to idle");
                var p = view.transform.InverseTransformPoint(character.transform.position);
                Check(Vector2.Distance(new Vector2(p.x, p.z), holePosition) < .001f, "Mole is centered on burrow");
                var hunt = app.ActiveHuntMonster.hunt;
                float expectedY =
                    hunt.surfaceHeight
                    * app.settings.holeVisualDiameter
                    / hunt.modelReferenceDiameter
                    * hunt.modelScaleMultiplier;
                Check(Mathf.Abs(p.y - expectedY) < .001f, "Final adjusted surface height retained");
                Check(
                    character.authoredAnimator.GetCurrentAnimatorClipInfo(0).Any(c => c.clip.name == "Armature|tudo"),
                    "Imported animation plays"
                );
                Capture(camera, "integrated-mole");
                view.Present(
                    app.Simulation,
                    true,
                    app.settings.obstacleRadius,
                    .5f,
                    false,
                    false,
                    RoundPhase.Submerging
                );
                for (int i = 0; i < 30 && character.DiggingBlend < .8f; i++)
                    await Task.Delay(50);
                Check(character.DiggingBlend > .8f, "Retreat drives tucked-arm animation");
                view.Present(app.Simulation, false, app.settings.obstacleRadius, 1);
                Check(
                    !character.gameObject.activeSelf && root.Cast<Transform>().All(h => !h.gameObject.activeSelf),
                    "Tracking loss hides models"
                );
                view.Present(app.Simulation, true, app.settings.obstacleRadius, 1);
                Check(root.Cast<Transform>().All(h => h.gameObject.activeSelf), "Tracking recovery restores landmarks");
                Check(
                    Quaternion.Angle(fixedRotation, trap.rotation) < .01f,
                    "Trap keeps initial facing after player moves"
                );
                camera.transform.position =
                    trap.position + trap.TransformDirection(new Vector3(-1, 0, -1).normalized) * .6f + Vector3.up * .3f;
                camera.transform.LookAt(trap.position + Vector3.up * .04f);
                Capture(camera, "integrated-trap");
                app.Restart();
                await Task.Delay(100);
                Check(
                    !view.transform.Find("Burrow locations") && !character.gameObject.activeSelf,
                    "Restart removes old burrows and trap"
                );
                Check(Time.frameCount > firstFrame, "Runtime frames advance");
                return new
                {
                    passed = checks.Count,
                    checks = checks.ToArray(),
                    frames = Time.frameCount - firstFrame,
                    captures = ".utmp/integrated-mole.png, .utmp/integrated-trap.png",
                };
            }
            finally
            {
                camera.transform.SetPositionAndRotation(originalCameraPosition, originalCameraRotation);
                app.enabled = true;
            }
        });

    static void Capture(Camera camera, string name)
    {
        var old = camera.targetTexture;
        var active = RenderTexture.active;
        var target = new RenderTexture(1000, 700, 24);
        var image = new Texture2D(1000, 700, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0);
            image.Apply();
            Directory.CreateDirectory(".utmp");
            File.WriteAllBytes(".utmp/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = old;
            RenderTexture.active = active;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(image);
        }
    }
}
