using System;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The cut between the game's places (menu, hunt, battle) goes through black: the screen darkens, the place
    /// changes while nothing is seen, and the new one comes up. Where the camera has to start (from the menu into a
    /// hunt or a boss battle) the black holds until the camera sees, for a moment at most. A monster just caught is
    /// seen for a beat before its battle. Touches and keys are swallowed meanwhile.
    /// Only the buttons go through it: the methods they call (BeginExploration, BeginStage, ...) still change the
    /// place at once, and in verification mode there is no fade at all.
    /// </summary>
    public sealed partial class SignalHunterApp
    {
        const float FadeOutSeconds = .22f,
            FadeInSeconds = .35f,
            FadeHoldMaximum = 1.5f,
            CatchBeatSeconds = .45f;

        // 0: none, 1: darkening, 2: black (the place has changed; waiting for it to be ready), 3: coming up.
        int fadeStage,
            fadeCoveredFrame;
        float fadeSince;
        Action fadeChange;
        Func<bool> fadeReady;
        public bool Fading => fadeStage != 0;

        /// <summary>Reviews: lets the fades run in verification mode too, to look at them without touching a save.</summary>
        public bool FadeInVerification;

        /// <summary>How black the screen is now (0..1).</summary>
        public float FadeAlpha =>
            fadeStage == 1 ? Mathf.Clamp01((Time.unscaledTime - fadeSince) / FadeOutSeconds)
            : fadeStage == 2 ? 1
            : fadeStage == 3 ? 1 - Mathf.Clamp01((Time.unscaledTime - fadeSince) / FadeInSeconds)
            : 0;
        bool CameraSees => session.Desktop || session.arInput.Tracking;

        /// <summary>
        /// Darkens the screen, makes the change once it is black, and comes up again when <paramref name="ready"/>
        /// says so (or after a moment). A change asked for while a fade is running is made at once: none is lost.
        /// </summary>
        void FadeThrough(Action change, Func<bool> ready = null)
        {
            if (VerificationMode && !FadeInVerification || Fading)
            {
                change();
                return;
            }
            useGUILayout = false;
            fadeStage = 1;
            fadeSince = Time.unscaledTime;
            fadeChange = change;
            fadeReady = ready;
        }

        void TickFade()
        {
            if (fadeStage == 0)
                return;
            float t = Time.unscaledTime - fadeSince;
            if (fadeStage == 1 && t >= FadeOutSeconds)
            {
                fadeStage = 2;
                fadeSince = Time.unscaledTime;
                fadeCoveredFrame = Time.frameCount;
                var change = fadeChange;
                fadeChange = null;
                try
                {
                    change?.Invoke();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            }
            // Two frames under black at least, so that the new place has drawn itself before it is shown.
            else if (
                fadeStage == 2
                && Time.frameCount - fadeCoveredFrame >= 2
                && (fadeReady == null || t > FadeHoldMaximum || fadeReady())
            )
            {
                fadeStage = 3;
                fadeSince = Time.unscaledTime;
                fadeReady = null;
            }
            else if (fadeStage == 3 && t >= FadeInSeconds)
                fadeStage = 0;
        }

        // Drawn over everything else (the lowest depth draws last and is asked first), in screen pixels.
        void OnGUI()
        {
            if (fadeStage == 0)
                return;
            GUI.depth = -1000;
            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                var color = GUI.color;
                GUI.color = new Color(0, 0, 0, FadeAlpha);
                GUI.DrawTexture(
                    new Rect(0, 0, Screen.width, Screen.height),
                    Texture2D.whiteTexture,
                    ScaleMode.StretchToFill,
                    true
                );
                GUI.color = color;
            }
            else if (
                e.isMouse
                || e.isKey
                || e.isScrollWheel
                || e.type == EventType.TouchDown
                || e.type == EventType.TouchUp
                || e.type == EventType.TouchMove
            )
                e.Use();
        }

        HuntRound caughtRound;
        float caughtAt;
        bool caughtCovered;

        /// <summary>
        /// Asked by the session before a caught monster's battle begins: true holds it back. The catch is seen for
        /// a beat, the screen goes black, and only then is the battle let through, so that it comes up out of black.
        /// </summary>
        bool HoldCapturedBattle(HuntRound round)
        {
            if (VerificationMode && !FadeInVerification)
                return false;
            if (!ReferenceEquals(caughtRound, round))
            {
                caughtRound = round;
                caughtAt = Time.unscaledTime;
                caughtCovered = false;
            }
            if (caughtCovered)
                return false;
            if (Time.unscaledTime - caughtAt >= CatchBeatSeconds && !Fading)
                FadeThrough(() => caughtCovered = true, () => session.Boss.Active);
            return true;
        }
    }
}
