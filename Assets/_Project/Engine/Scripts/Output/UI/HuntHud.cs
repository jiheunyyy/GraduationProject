using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    /// <summary>
    /// The hunt screen. It owns what both of its views read (the debug report, the notices, the result screen and
    /// the quest panel) and hands each frame to one of them: PhoneHuntHud on a phone and on a PC showing the phone
    /// screens, DesktopHuntHud (the developer overlay) on a PC.
    /// </summary>
    public sealed class HuntHud : MonoBehaviour
    {
        public HuntSession bootstrap;

        /// <summary>Editor: draw the phone HUD on the desktop build for previewing.</summary>
        public bool PhonePreview;
        public HuntResultScreen ResultScreen { get; } = new HuntResultScreen();

        /// <summary>The quest toggle and its list: the map review (FlowHud) and the hunt draw the same one.</summary>
        public QuestPanel Quests { get; } = new QuestPanel();
        readonly HuntDebugReport debugReport = new HuntDebugReport();
        internal readonly ObstacleNotice obstacleNotice = new ObstacleNotice();
        readonly ReactionFeedbackState reactionFeedback = new ReactionFeedbackState();
        PhoneHuntHud phone;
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
            if (!app.Platform.HasPointer || PhonePreview)
            {
                phone ??= new PhoneHuntHud(debugReport, obstacleNotice, reactionFeedback, ResultScreen, Quests);
                phone.Draw(app);
                if (app.Platform.HasPointer)
                    DesktopHuntHud.DrawStart(app);
                return;
            }
            desktop ??= new DesktopHuntHud(debugReport, obstacleNotice, reactionFeedback);
            desktop.Draw(app);
        }

        /// <summary>Consume the down event: dismissal must not also select a background control or touch the field.</summary>
        public static bool DismissOutside(Rect popup, Event input)
        {
            if (
                input == null
                || input.type != EventType.MouseDown
                || input.button != 0
                || popup.Contains(input.mousePosition)
            )
                return false;
            GUIUtility.hotControl = 0;
            input.Use();
            return true;
        }

        /// <summary>A one-line note card with an accent bar, as under the status card.</summary>
        public static void Note(Rect r, string text, Color accent)
        {
            CozyGui.Card(r);
            CozyGui.Box(new Rect(r.x + 12, r.y + 12, 4, r.height - 24), accent);
            CozyGui.Text(
                new Rect(r.x + 24, r.y, r.width - 40, r.height),
                text,
                CozyGui.BodySize,
                CozyGui.Ink,
                TextAnchor.MiddleLeft
            );
        }
    }
}
