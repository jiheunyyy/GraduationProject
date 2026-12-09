using System;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>Runs a scene change under a black overlay and holds input until the new view is ready.
    /// A captured monster stays visible for a beat before its battle starts.</summary>
    internal sealed class SignalHunterFade
    {
        const float FadeOutSeconds = .22f,
            FadeInSeconds = .35f,
            FadeHoldMaximum = 1.5f,
            CatchBeatSeconds = .45f;

        enum Phase
        {
            Idle,
            Darkening,
            Covered,
            Revealing,
        }

        readonly Func<bool> battleReady;
        readonly Func<bool> skip;
        Phase phase;
        int fadeCoveredFrame;
        float fadeSince;
        Action fadeChange;
        Func<bool> fadeReady;
        public bool Fading => phase != Phase.Idle;

        /// <summary>While <paramref name="skip"/> says so (a session without transitions), changes are made at once.</summary>
        public SignalHunterFade(Func<bool> battleReady, Func<bool> skip)
        {
            this.battleReady = battleReady;
            this.skip = skip;
        }

        /// <summary>Makes the change under the fade, or at once where transitions are off.</summary>
        public void Through(Action change, Func<bool> ready = null)
        {
            if (skip())
                change();
            else
                Begin(change, ready);
        }

        /// <summary>How black the screen is now (0..1).</summary>
        public float Alpha =>
            phase == Phase.Darkening ? Mathf.Clamp01((Time.unscaledTime - fadeSince) / FadeOutSeconds)
            : phase == Phase.Covered ? 1
            : phase == Phase.Revealing ? 1 - Mathf.Clamp01((Time.unscaledTime - fadeSince) / FadeInSeconds)
            : 0;

        /// <summary>
        /// Darkens the screen, makes the change once it is black, and comes up again when <paramref name="ready"/>
        /// says so (or after a moment). A change asked for while a fade is running is made at once: none is lost.
        /// </summary>
        public void Begin(Action change, Func<bool> ready = null)
        {
            if (Fading)
            {
                change();
                return;
            }
            phase = Phase.Darkening;
            fadeSince = Time.unscaledTime;
            fadeChange = change;
            fadeReady = ready;
        }

        public void Tick()
        {
            if (phase == Phase.Idle)
                return;
            float t = Time.unscaledTime - fadeSince;
            if (phase == Phase.Darkening && t >= FadeOutSeconds)
            {
                phase = Phase.Covered;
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
                phase == Phase.Covered
                && Time.frameCount - fadeCoveredFrame >= 2
                && (fadeReady == null || t > FadeHoldMaximum || fadeReady())
            )
            {
                phase = Phase.Revealing;
                fadeSince = Time.unscaledTime;
                fadeReady = null;
            }
            else if (phase == Phase.Revealing && t >= FadeInSeconds)
                phase = Phase.Idle;
        }

        // Drawn over everything else (the lowest depth draws last and is asked first), in screen pixels.
        public void Draw()
        {
            if (phase == Phase.Idle)
                return;
            GUI.depth = -1000;
            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                var color = GUI.color;
                GUI.color = new Color(0, 0, 0, Alpha);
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
        public bool HoldCapture(HuntRound round)
        {
            if (skip())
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
                Begin(() => caughtCovered = true, battleReady);
            return true;
        }
    }
}
