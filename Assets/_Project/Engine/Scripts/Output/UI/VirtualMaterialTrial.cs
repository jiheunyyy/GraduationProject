using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class VirtualMaterialTrial : MonoBehaviour
    {
        HuntSession app;
        AudioOutput audioOutput;
        HapticOutput haptics;
        public bool Running { get; private set; }
        public float Position { get; private set; }
        public FloorMaterial Material => FloorMaterials.Virtual(new Vector2(Position, 0));
        public FloorMaterial HapticMaterial => haptics ? haptics.Material : FloorMaterial.Earth;

        public void Initialize(HuntSession owner)
        {
            app = owner;
            var output = new GameObject("Virtual material transition diagnostic");
            output.transform.SetParent(transform, false);
            audioOutput = output.AddComponent<AudioOutput>();
            audioOutput.Initialize(app.settings);
            haptics = output.AddComponent<HapticOutput>();
            haptics.Initialize(app.settings);
        }

        public void Begin()
        {
            app.Pauses.Set(PauseReason.MaterialTrial, true);
            app.DiscardInputs("가상 구역 시험");
            app.audioOutput.StopMovement();
            app.Haptics.Stop("가상 구역 시험");
            Position = 0;
            Running = true;
        }

        public void Stop()
        {
            Running = false;
            if (app)
                app.Pauses.Set(PauseReason.MaterialTrial, false);
            if (audioOutput)
                audioOutput.StopMovement();
            if (haptics)
                haptics.Stop("가상 구역 시험 종료");
        }

        void LateUpdate()
        {
            if (!Running)
                return;
            if (!app.Desktop && !app.arInput.Tracking)
            {
                Stop();
                return;
            }
            Position = Mathf.Repeat(Position + Time.deltaTime, FloorMaterials.Count);
            var camera = app.Desktop ? app.desktopInput.GetComponentInChildren<Camera>() : app.arInput.playerCamera;
            if (!camera)
            {
                Stop();
                return;
            }
            // A moving, explicitly synthetic source near the listener; never registered as a game observation.
            var frame = new BoardFrame(camera.transform.position - Vector3.up * .5f, camera.transform.eulerAngles.y);
            var point = new Vector2(Mathf.Sin(Position * Mathf.PI / 3) * .5f, 1);
            audioOutput.Present(frame, point, true, true, Material);
            haptics.PresentMaterial(Material, point.magnitude, Time.realtimeSinceStartupAsDouble);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                Stop();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor)
                Stop();
        }

        void OnDisable() => Stop();
    }
}
