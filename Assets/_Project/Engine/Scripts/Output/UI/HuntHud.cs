using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    /// <summary>
    /// The hunt screen. On a phone, and on a PC showing the phone screens, it draws the play HUD itself (the files
    /// HuntHudPhone, HuntHudTools and HuntHudQuests); on a PC it hands the frame to the developer overlay,
    /// DesktopHuntHud.
    /// </summary>
    public sealed partial class HuntHud : MonoBehaviour
    {
        public HuntSession bootstrap;
        readonly HuntDebugReport debugReport = new HuntDebugReport();
        readonly ObstacleNotice obstacleNotice = new ObstacleNotice();
        DesktopHuntHud desktop;

        public bool PointerOverPanel
        {
            get
            {
                if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null)
                    return false;
                // The PC panels are not drawn while the phone's screens are shown on a PC: its own controls register their areas.
                if (PhonePreview)
                    return false;
                if (bootstrap.Round == null || bootstrap.Round.Phase == RoundPhase.Ready || bootstrap.Round.Finished)
                    return true;
                return DesktopHuntHud.Covers(Mouse.current.position.ReadValue(), bootstrap.boardView.DebugVisible);
            }
        }

        void OnGUI()
        {
            var app = bootstrap;
            if (!app)
                return;
            if (app.FlowHud && app.FlowHud.RecordsOpen)
                return;
            if (app.FlowHud && app.FlowHud.Previewing)
                return; // editor preview of the phone screens
            if (!app.Desktop || PhonePreview)
            {
                DrawPhone(app);
                if (app.Desktop)
                    DesktopHuntHud.DrawStart(app);
                return;
            }
            desktop ??= new DesktopHuntHud(debugReport, obstacleNotice, reactionFeedback);
            desktop.Draw(app);
        }
    }
}
