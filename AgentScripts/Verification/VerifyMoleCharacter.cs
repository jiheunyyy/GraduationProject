using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using MoleHunt.TrackA;

public static class VerifyMoleCharacter
{
    public static async Task<object> RetreatHands()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A running");
        bool enabled = game.enabled;
        try
        {
            game.enabled = false;
            game.moleVisual.gameObject.SetActive(true);
            var center = game.holes[0].position;
            game.moleVisual.position = center + Vector3.up * game.moleSurfaceHeight;
            game.moleMotion.SetState(game.playerCamera.transform, .85f);
            var hands = game.moleVisual.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(s => s.name.StartsWith("Mão") || s.name.StartsWith("Garra")).ToArray();
            Check(hands.Length == 2, "Hand and claw meshes found");
            float maximum = 0;
            await Task.Delay(180);
            for (int sample = 0; sample < 40; sample++)
            {
                await Task.Delay(30);
                foreach (var hand in hands)
                {
                    var source = hand.sharedMesh;
                    var vertices = source.vertices;
                    var weights = source.boneWeights;
                    var matrices = hand.bones.Select((bone, i) => bone.localToWorldMatrix * source.bindposes[i]).ToArray();
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var v = vertices[i]; var w = weights[i];
                        var point = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                            + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                            + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                            + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3 - center;
                        if (point.y < 0) continue;
                        maximum = Mathf.Max(maximum, new Vector2(point.x, point.z).magnitude);
                    }
                }
            }
            Check(maximum < .32f, "Retreat hands stay inside soil surface: " + maximum);
            return new { passed = true, samples = 40, visibleHandRadius = maximum };
        }
        finally { game.enabled = enabled; game.Restart(25); }
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("MOLE PASS: " + message);
    }

    public static async Task<object> Motion()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A is running");
        var motion = game.moleMotion;
        var animator = motion.authoredAnimator;
        var skins = motion.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Check(skins.Length == 7 && skins.All(s => s.bones.Length == 43 && s.sharedMesh.bindposes.Length == 43), "Seven meshes retain 43 bones and bind poses");
        Check(skins.SelectMany(s => s.sharedMaterials).All(m => m && m.shader.name == "Universal Render Pipeline/Lit"), "URP materials are connected");
        var explorer = game.playerCamera.GetComponent<DesktopExplorer>();
        var position = game.playerCamera.transform.position;
        var rotation = game.playerCamera.transform.rotation;
        bool wasEnabled = game.enabled, explorerEnabled = explorer.enabled;
        float speed = motion.bodyTurnSpeed;
        float timeScale = Time.timeScale;
        try
        {
            Time.timeScale = 1;
            game.enabled = false; explorer.enabled = false;
            game.moleVisual.gameObject.SetActive(true);
            game.moleVisual.position = game.holes[0].position + Vector3.up * game.moleSurfaceHeight;
            game.moleVisual.rotation = Quaternion.identity;
            motion.bodyTurnSpeed = 0;
            var viewer = game.playerCamera.transform;
            viewer.position = motion.head.position + new Vector3(1, 0.4f, 2);
            motion.SetState(viewer, 0.5f);
            int frame = Time.frameCount;
            await Task.Delay(500);
            Check(Time.frameCount > frame, "Frames advance while unfocused");
            Check(animator && animator.GetCurrentAnimatorClipInfo(0).Any(c => c.clip.name == "Armature|tudo"), "Imported idle clip is playing");
            float before = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            var idleBones = skins[0].bones;
            var idleRotations = idleBones.Select(b => b.localRotation).ToArray();
            await Task.Delay(350);
            float idleChange = idleBones.Select((b, i) => Quaternion.Angle(idleRotations[i], b.localRotation)).Max();
            Check(animator.GetCurrentAnimatorStateInfo(0).normalizedTime > before && idleChange > 0.1f, "Idle advances and animates the skeleton: " + idleChange);
            Check(motion.GazeAngles.x > 15, "Gaze follows camera on the right");
            viewer.position = motion.head.position + new Vector3(-1, 0.4f, 2);
            await Task.Delay(500);
            Check(motion.GazeAngles.x < -15, "Gaze follows camera on the left");
            foreach (float phase in new[] { 0.12f, 0.88f })
            {
                motion.SetState(viewer, phase);
                await Task.Delay(180);
                var left = motion.leftUpperArm.localRotation;
                var right = motion.rightUpperArm.localRotation;
                float leftChange = 0, rightChange = 0;
                for (int sample = 0; sample < 6; sample++)
                {
                    await Task.Delay(70);
                    leftChange = Mathf.Max(leftChange, Quaternion.Angle(left, motion.leftUpperArm.localRotation));
                    rightChange = Mathf.Max(rightChange, Quaternion.Angle(right, motion.rightUpperArm.localRotation));
                }
                Check(motion.DiggingBlend > 0.8f && leftChange > 3 && rightChange > 3,
                    "Both arms dig at phase " + phase + ": " + leftChange + ", " + rightChange);
            }
            motion.SetState(viewer, 0.5f);
            await Task.Delay(200);
            Check(motion.DiggingBlend < 0.02f, "Returns to imported idle");
            game.moleVisual.gameObject.SetActive(false);
            Check(motion.GazeAngles == Vector2.zero && motion.DiggingBlend == 0, "Hiding resets procedural motion");
            game.moleVisual.gameObject.SetActive(true);
            await Task.Delay(200);
            Check(animator.GetCurrentAnimatorClipInfo(0).Length > 0, "Animation resumes after reactivation");
            return new { meshes = skins.Length, bones = 43, frames = Time.frameCount - frame, idle = "Armature|tudo" };
        }
        finally
        {
            motion.bodyTurnSpeed = speed;
            game.playerCamera.transform.SetPositionAndRotation(position, rotation);
            explorer.enabled = explorerEnabled; game.enabled = wasEnabled;
            Time.timeScale = timeScale;
        }
    }

    public static async Task<object> Preview()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game, "Track A is running");
        game.playerCamera.GetComponent<DesktopExplorer>().enabled = false;
        game.enabled = true;
        game.moleMotion.enabled = true;
        game.Restart(25);
        for (int i = 0; i < 8000 && (game.Simulation.Arrivals == 0 || game.Simulation.Emergence < 0.99f); i++)
            game.Simulation.Tick(0.025f);
        var hole = game.holes[game.Simulation.CurrentHole].position;
        game.playerCamera.transform.position = hole + new Vector3(0.6f, 0.85f, 1.6f);
        game.playerCamera.transform.LookAt(hole + Vector3.up * 0.35f);
        game.moleVisual.rotation = Quaternion.LookRotation(new Vector3(0.6f, 0, 1.6f));
        Time.timeScale = 0.15f;
        await Task.Delay(1000);
        Time.timeScale = 0;
        game.enabled = false;
        game.debugMarker.gameObject.SetActive(false);
        return new { visible = game.moleVisual.gameObject.activeSelf, emergence = game.Simulation.Emergence };
    }
}
