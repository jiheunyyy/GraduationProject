using UnityEngine.XR.ARFoundation;

namespace ArHunt
{
    /// <summary>A PC or the editor: a made-up floor, a camera moved with the mouse, commands on the keyboard.</summary>
    public sealed class DesktopPlatform : HuntPlatform
    {
        public DesktopPlatform(HuntSession app)
            : base(app) { }

        public override IInputAdapter Viewer => app.desktopInput;
        public override bool ScansFloor => false;
        public override bool HasArCamera => false;
        public override bool ReadsCameraImage => false;
        public override bool HearsVoice => false;
        public override bool HasPointer => true;
        public override bool Handheld => false;
        public override ARCameraManager ArCamera => null;
        public override bool WorldTracked => true;

        public override void Select()
        {
            app.desktopRig.SetActive(true);
            app.arRig.SetActive(false);
        }

        public override void ConfigureScreen() { }

        public override void Poll()
        {
            app.desktopInput.Poll(
                app.Frame,
                app.DiagnosticsOpen || app.hud.PointerOverPanel,
                !app.DiagnosticsOpen && !app.GameplayPaused && !app.FlowHud.RecordsOpen
            );
            if (app.Round != null)
                app.Round.Player = app.desktopInput.Pose;
            app.DispatchDesktopCommands();
        }
    }
}
