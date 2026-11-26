using System.Text;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    public sealed partial class HuntHud : MonoBehaviour
    {
        public HuntSession bootstrap;
        float Scale => Mathf.Max(.1f, Mathf.Min(Screen.width / 1000f, Screen.height / 700f));
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        Rect TopPanel => new Rect(16, 12, Width - 32, 112);
        Rect BottomPanel => new Rect(16, Height - 142, Width - 32, 130);
        Rect DebugPanel => new Rect(16, 134, 365, 410);
        float refreshAt;
        string debugText;
        HuntSimulation feedbackSimulation;
        int feedbackDecision;
        float feedbackUntil;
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
                Vector2 mouse = Mouse.current.position.ReadValue();
                var point = new Vector2(mouse.x / Scale, (Screen.height - mouse.y) / Scale);
                return TopPanel.Contains(point)
                    || BottomPanel.Contains(point)
                    || bootstrap.boardView.DebugVisible && DebugPanel.Contains(point);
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
                    DrawDesktopStart(app);
                return;
            }
            ScaledGui.Begin(1000, 700);
            ScaledGui.Panel(TopPanel);
            var sim = app.Simulation;
            var round = app.Round;
            ScaledGui.Label(
                new Rect(28, 18, 670, 30),
                $"소리로 찾는 {bootstrap.ActiveHuntMonster.displayName} · 한 판 플레이",
                23,
                new Color(.3f, .95f, .8f)
            );
            if (sim == null)
            {
                DrawDesktopWaiting(app, round);
                ScaledGui.End();
                return;
            }
            if (round.Phase == RoundPhase.Confirming)
            {
                DrawDesktopCountdown(sim, round);
                ScaledGui.End();
                return;
            }
            if (round.Finished)
            {
                DrawDesktopResult(app, round);
                ScaledGui.End();
                return;
            }
            bool debug = app.boardView.DebugVisible;
            TrackObstacleFeedback(sim);
            DrawDesktopStatus(app, sim, round, debug);
            if (app.boardView.DebugVisible)
            {
                DrawDesktopDebugPanel(app, sim);
            }
            DrawDesktopControls(app, sim, round, debug);
            if (round.Phase == RoundPhase.AwaitingLight)
            {
                DrawDesktopAimBox(app, sim, round);
            }
            if (app.Torch.ScreenAlpha > 0)
            {
                Color saved = GUI.color;
                GUI.color = new Color(1, 1, .8f, app.Torch.ScreenAlpha);
                GUI.DrawTexture(new Rect(0, 0, Width, Height), Texture2D.whiteTexture);
                GUI.color = saved;
            }
            ScaledGui.Label(new Rect(Width * .5f - 8, Height * .5f - 17, 30, 35), "+", 24);
            ScaledGui.End();
        }
    }
}
