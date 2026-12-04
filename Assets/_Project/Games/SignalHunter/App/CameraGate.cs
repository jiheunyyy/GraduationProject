using ArHunt;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The camera permission. It is asked for with the microphone when the game is first entered from the title;
    /// where AR starts (an exploration, a boss stage) it is asked for again if it is still missing, and a refusal
    /// there shows the way to the app's settings instead of an AR view that never comes up.
    /// </summary>
    internal sealed class CameraGate
    {
        readonly SignalHunterApp game;
        readonly HuntSession session;

        // What to enter once the camera is allowed; null when nothing waits for an answer.
        System.Action cameraEntry;
        string cameraNote;

        public CameraGate(SignalHunterApp game)
        {
            this.game = game;
            session = game.session;
        }

        SignalText Words => game.Words;

        /// <summary>The camera was refused and the notice about it is up.</summary>
        public bool Refused { get; private set; }

        /// <summary>
        /// Whether AR may start now. Without the camera permission this asks for it and returns false: the entry runs
        /// when the permission is given, and a refusal opens the notice that leads to the app's settings.
        /// </summary>
        public bool Allowed(System.Action enter)
        {
            if (!game.NeedsDevice || DevicePermissions.CameraGranted)
                return true;
            cameraEntry = enter;
            DevicePermissions.RequestCamera();
            return false;
        }

        public void Tick()
        {
            if (cameraEntry == null)
                return;
            var answer = DevicePermissions.TakeCameraAnswer();
            if (answer == DevicePermissions.Answer.None)
                return;
            var enter = cameraEntry;
            cameraEntry = null;
            if (answer == DevicePermissions.Answer.Granted)
            {
                enter();
                return;
            }
            Refused = true;
            cameraNote = null;
            SignalAudio.Play(SignalSound.Error);
        }

        public void CloseNotice()
        {
            Refused = false;
            cameraNote = null;
        }

        /// <summary>The notice after the camera was refused: why it is needed, and the way to the app's settings.</summary>
        public void DrawNotice(float w, float h)
        {
            if (!Refused)
                return;
            if (!session.Opening || session.Boss.Active)
            {
                CloseNotice();
                return;
            }
            if (Event.current.type == EventType.Repaint)
                CozyGui.Box(new Rect(-20, -20, w + 40, h + 40), SignalSkin.Scrim, 0);
            var panel = new Rect(48, (h - 280) * .5f, w - 96, 280);
            SignalSkin.Popup(panel);
            CozyGui.Title(
                new Rect(panel.x + 20, panel.y + 24, panel.width - 40, 36),
                Words.permissions.title,
                22,
                SignalSkin.Ink,
                TextAnchor.MiddleCenter,
                true
            );
            SignalSkin.Text(
                new Rect(panel.x + 24, panel.y + 70, panel.width - 48, 110),
                cameraNote ?? Words.permissions.explain,
                18,
                true,
                TextAnchor.UpperCenter
            );
            float half = (panel.width - 52) * .5f,
                by = panel.yMax - 28 - SignalSkin.ControlHeight - 6;
            if (
                SignalSkin.Button(
                    new Rect(panel.x + 20, by, half, SignalSkin.ControlHeight + 6),
                    Words.common.close,
                    SignalSkin.Tone.Wood,
                    true,
                    20
                )
            )
            {
                CloseNotice();
                return;
            }
            if (
                SignalSkin.Button(
                    new Rect(panel.x + 32 + half, by, half, SignalSkin.ControlHeight + 6),
                    Words.permissions.openSettings,
                    SignalSkin.Tone.Gold,
                    true,
                    20
                )
            )
            {
                if (DevicePermissions.OpenAppSettings())
                    CloseNotice();
                else
                    cameraNote = Words.permissions.settingsFailed;
                return;
            }
            if (CozyGui.Clickable(new Rect(0, 0, w, h), true, out _) && !panel.Contains(Event.current.mousePosition))
                CloseNotice();
        }
    }
}
