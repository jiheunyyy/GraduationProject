using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MoleHunt.Prototype
{
    /// <summary>Restores the environment exactly as it was before combat.</summary>
    public sealed class BattleEnvironmentScope : System.IDisposable
    {
        readonly PrototypeBootstrap app;
        readonly bool depthEnabled, scannerEnabled, boardActive;
        readonly ARPlaneManager planes;
        readonly AROcclusionManager occlusion;
        readonly bool planesEnabled, occlusionEnabled;
        readonly Camera camera;
        readonly Vector3 cameraPosition;
        readonly Quaternion cameraRotation;
        bool disposed;
        public BattleEnvironmentScope(PrototypeBootstrap app, Camera camera)
        {
            this.app = app; this.camera = camera;
            cameraPosition = camera.transform.position; cameraRotation = camera.transform.rotation;
            depthEnabled = app.Depth.enabled; scannerEnabled = app.FloorScanner.enabled;
            boardActive = app.boardRoot.gameObject.activeSelf;
            // A standalone arena uses a free world anchor and its own hand mask. A nearby
            // wall or a plane visualization must not cover a boss placed in front of the camera.
            if (!app.Desktop && app.Opening)
            {
                app.arInput.HidePlanes();
                planes = app.arRig.GetComponent<ARPlaneManager>();
                occlusion = camera.GetComponent<AROcclusionManager>();
                if (planes) { planesEnabled = planes.enabled; planes.enabled = false; }
                if (occlusion) { occlusionEnabled = occlusion.enabled; occlusion.enabled = false; }
            }
            app.DiscardInputs("전투 시작"); app.Tools.Reset();
            app.Pauses.Set(PauseReason.Battle, true);
            app.Sensors.CancelPractice(); app.audioOutput.PauseOutputs();
            app.Torch.Stop("전투"); app.Haptics.Stop("전투");
            app.Depth.enabled = app.FloorScanner.enabled = false;
            app.boardRoot.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (!app) return;
            if (planes) planes.enabled = planesEnabled;
            if (occlusion) occlusion.enabled = occlusionEnabled;
            app.Pauses.Set(PauseReason.Battle, false);
            if (app.Depth) app.Depth.enabled = depthEnabled;
            if (app.FloorScanner) app.FloorScanner.enabled = scannerEnabled;
            if (app.boardRoot) app.boardRoot.gameObject.SetActive(boardActive);
            if (app.Desktop && camera)
            {
                app.desktopInput.ReleasePointer(); camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            }
        }
    }
}
