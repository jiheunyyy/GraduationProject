using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ArHunt
{
    /// <summary>The phone in AR: a real floor seen through the camera, touch and voice, a portrait screen.</summary>
    public sealed class PhonePlatform : HuntPlatform
    {
        public PhonePlatform(HuntSession app)
            : base(app) { }

        public override IInputAdapter Viewer => app.arInput;
        public override bool ScansFloor => true;
        public override bool HasArCamera => true;

        // Another phone system would need its own mapping first: a wrong one is not used silently.
        public override bool ReadsCameraImage => Application.platform == RuntimePlatform.Android;
        public override bool HearsVoice => true;
        public override bool HasPointer => false;
        public override bool Handheld => true;
        public override ARCameraManager ArCamera => app.arInput.playerCamera.GetComponent<ARCameraManager>();
        public override bool WorldTracked => ARSession.state == ARSessionState.SessionTracking;

        public override void Select()
        {
            Application.targetFrameRate = app.settings.mobileFrameRate;
            app.desktopRig.SetActive(false);
            app.arRig.SetActive(true);
        }

        public override void ConfigureScreen()
        {
            app.BoardView.SetCameraBackground(true);
            Screen.orientation = ScreenOrientation.Portrait;
            app.Hud.enabled = false;
            var phoneHud = app.gameObject.AddComponent<PhoneTestHud>();
            phoneHud.app = app;
            phoneHud.scanTab = true;
            phoneHud.enabled = false;
            app.FloorScanner.ProbeObserved += phoneHud.RecordFloorProbe;
        }

        public override void Poll()
        {
            app.arInput.Poll();
            // AR planes are tracking data, not evidence that our floor scan accepted a cell.
            app.arInput.HidePlanes();
            app.BoardView.ShowScanProgress(app.FloorScanner, app.arInput.Tracking && !app.FloorScanner.Frozen);
            app.boardRoot.gameObject.SetActive(app.arInput.Tracking);

            if (app.Round != null)
                app.Round.Player = app.arInput.Pose;
        }
    }
}
