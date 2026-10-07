using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using MoleHunt.TrackA;

public static class VerifyRabbitCharacter
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("RABBIT PASS: " + message);
    }

    public static async Task<object> Motion()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        Check(Application.isPlaying && game && game.Simulation != null, "Track A is running");
        var motion = game.moleMotion;
        Check(motion && motion.head && motion.leftHand && motion.rightHand, "Rig references are connected");
        var skin = motion.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Check(skin && skin.bones.Length == 25 && skin.sharedMesh.bindposes.Length == 25, "Skinned model retains 25 bones and bind poses");
        Check(skin.sharedMaterials.All(m => m && m.shader.name == "Universal Render Pipeline/Lit"), "All rabbit materials use URP");

        bool oldGameEnabled = game.enabled;
        var explorer = game.playerCamera.GetComponent<DesktopExplorer>();
        bool oldExplorerEnabled = explorer.enabled;
        var cameraPosition = game.playerCamera.transform.position;
        var cameraRotation = game.playerCamera.transform.rotation;
        float bodySpeed = motion.bodyTurnSpeed;
        float oldTimeScale = Time.timeScale;
        try
        {
            Time.timeScale = 1;
            int initialFrames = Time.frameCount;
            await Task.Delay(150);
            Check(Time.frameCount > initialFrames, "Player frames advance while unfocused");
            game.enabled = false;
            explorer.enabled = false;
            game.moleVisual.gameObject.SetActive(true);
            game.moleVisual.localScale = Vector3.one;
            game.moleVisual.position = game.holes[0].position + Vector3.up * game.moleSurfaceHeight;
            game.moleVisual.rotation = Quaternion.identity;
            motion.ResetMotion();
            motion.bodyTurnSpeed = 0;
            var viewer = game.playerCamera.transform;
            viewer.position = motion.head.position + new Vector3(1, 0.6f, 2);
            motion.SetState(viewer, 0.5f);
            await Task.Delay(500);
            float rightYaw = motion.GazeAngles.x;
            Check(rightYaw > 15, "Head follows camera on the right");
            Check(Vector3.Angle(motion.head.forward, viewer.position - motion.head.position) < 10, "Head faces the viewer");
            viewer.position = motion.head.position + new Vector3(-1, 0.6f, 2);
            await Task.Delay(500);
            float leftYaw = motion.GazeAngles.x;
            Check(leftYaw < -15, "Head follows camera on the left");

            // Body catches up when the camera moves behind, avoiding a twisted neck.
            motion.bodyTurnSpeed = bodySpeed;
            viewer.position = motion.head.position + new Vector3(0.8f, 0.6f, -2);
            await Task.Delay(1800);
            var towardViewer = Vector3.ProjectOnPlane(viewer.position - motion.head.position, Vector3.up);
            Check(Vector3.Angle(game.moleVisual.forward, towardViewer) < 8, "Body turns toward camera behind the character");
            Check(Mathf.Abs(motion.GazeAngles.x) <= motion.maxHeadYaw && Mathf.Abs(motion.GazeAngles.y) <= motion.maxHeadPitch,
                "Gaze remains within neck limits");

            motion.SetState(viewer, 0.12f);
            await Task.Delay(160);
            Quaternion upLeft = motion.leftUpperArm.localRotation;
            Quaternion upRight = motion.rightUpperArm.localRotation;
            await Task.Delay(110);
            float risingLeft = Quaternion.Angle(upLeft, motion.leftUpperArm.localRotation);
            float risingRight = Quaternion.Angle(upRight, motion.rightUpperArm.localRotation);
            Check(motion.DiggingBlend > 0.8f && risingLeft > 3 && risingRight > 3, "Both arms dig while emerging");

            motion.SetState(viewer, 0.5f);
            await Task.Delay(200);
            Check(motion.DiggingBlend < 0.02f, "Arms rest while surfaced");
            Quaternion rest = motion.leftUpperArm.localRotation;
            await Task.Delay(110);
            Check(Quaternion.Angle(rest, motion.leftUpperArm.localRotation) < 0.2f, "Idle arm pose does not drift");

            motion.SetState(viewer, 0.88f);
            await Task.Delay(160);
            Quaternion downLeft = motion.leftUpperArm.localRotation;
            Quaternion downRight = motion.rightUpperArm.localRotation;
            await Task.Delay(110);
            float sinkingLeft = Quaternion.Angle(downLeft, motion.leftUpperArm.localRotation);
            float sinkingRight = Quaternion.Angle(downRight, motion.rightUpperArm.localRotation);
            Check(motion.DiggingBlend > 0.8f && sinkingLeft > 3 && sinkingRight > 3, "Both arms dig while sinking");

            // Exercise actual emergence state at different simulation phases.
            bool rising = false, surfaced = false, sinking = false, hidden = false;
            int arrival = game.Simulation.Arrivals;
            for (int i = 0; i < 8000; i++)
            {
                game.Simulation.Tick(0.025f);
                if (game.Simulation.Arrivals <= arrival) continue;
                float progress = game.Simulation.SurfaceProgress;
                float emergence = game.Simulation.Emergence;
                if (emergence > 0 && progress < 0.25f) rising = true;
                if (emergence > 0.99f) surfaced = true;
                if (emergence > 0 && progress > 0.75f) sinking = true;
                if (rising && surfaced && sinking && game.Simulation.Moving && emergence == 0) { hidden = true; break; }
            }
            Check(rising && surfaced && sinking && hidden, "Simulation cycles through emerge, idle, sink and hidden travel");
            game.moleVisual.gameObject.SetActive(false);
            Check(motion.DiggingBlend == 0 && motion.GazeAngles == Vector2.zero, "Hiding resets motion for the next burrow");
            return new { rightYaw, leftYaw, risingLeft, risingRight, sinkingLeft, sinkingRight,
                frames = Time.frameCount - initialFrames, bones = skin.bones.Length };
        }
        finally
        {
            motion.bodyTurnSpeed = bodySpeed;
            game.playerCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            explorer.enabled = oldExplorerEnabled;
            game.enabled = oldGameEnabled;
            Time.timeScale = oldTimeScale;
        }
    }

    public static async Task<object> Preview()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<TrackAGame>();
        if (!Application.isPlaying || !game) throw new Exception("Enter Track A Play mode.");
        game.playerCamera.GetComponent<DesktopExplorer>().enabled = false;
        game.Restart(25);
        // Freeze at a real arrival, with the character driven by TrackAGame.Update.
        for (int i = 0; i < 8000 && (game.Simulation.Arrivals == 0 || game.Simulation.Emergence < 0.95f); i++)
            game.Simulation.Tick(0.025f);
        Time.timeScale = 0.15f;
        var hole = game.holes[game.Simulation.CurrentHole].position;
        game.playerCamera.transform.position = hole + new Vector3(0.7f, 0.85f, 1.35f);
        game.playerCamera.transform.LookAt(hole + Vector3.up * 0.38f);
        game.moleVisual.rotation = Quaternion.LookRotation(new Vector3(0.7f, 0, 1.35f));
        await Task.Delay(1300);
        Time.timeScale = 0;
        game.enabled = false;
        game.debugMarker.gameObject.SetActive(false);
        return new { arrival = game.Simulation.Arrivals, emergence = game.Simulation.Emergence,
            head = game.moleMotion.head.position.ToString(), visible = game.moleVisual.gameObject.activeSelf };
    }
}
