using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>What the mole makes of a scare or a lure.</summary>
    public sealed partial class HuntSimulation
    {
        // Stage 4 lure (Normal state only): the mole walks to the lure spot (Destination = -1 on the way), stays there
        // for the dwell time, then roams again. Not there within the lure's duration → it gives up and roams.
        // The stay ends at a deadline on the simulation clock, not by subtracting each tick: fifty 50 ms ticks do not
        // sum to exactly 2.5 s in float, and the dwell-done event then depended on the tick size (EventVerification 2026-11-01).
        Vector2 lurePosition;
        float lureUntil,
            lureDwellSeconds,
            lureDwellUntil;
        LurePhase lurePhase;
        RoundEventSource lureSource = RoundEventSource.Object;

        enum LurePhase
        {
            None,
            Travelling,
            Dwelling,
        }

        public int LureCount { get; internal set; }
        public int LureInputs { get; private set; }
        public int ObjectScareInputs { get; private set; }
        public bool LureActive => lurePhase != LurePhase.None;

        /// <summary>A lure no longer targets a hole (the mole walks to the object itself); kept for debug readers, always -1.</summary>
        public int LureHole => -1;

        /// <summary>The spot a running lure pulls the mole to (undefined when no lure is active).</summary>
        public Vector2 LurePosition => lurePosition;

        /// <summary>Original object position, before navigation snaps the destination to walkable ground.</summary>
        public Vector2 LureSourcePosition { get; private set; }

        /// <summary>On the way to the lure spot (the give-up timer is running).</summary>
        public bool LureTravelling => lurePhase == LurePhase.Travelling;

        /// <summary>Standing at the lure spot for the dwell time.</summary>
        public bool LureDwelling => lurePhase == LurePhase.Dwelling;

        /// <summary>Seconds of mole time left before a travelling lure is given up; 0 once there or without a lure.</summary>
        public float LureRemaining => LureTravelling ? Mathf.Max(0, lureUntil - Elapsed) : 0;

        /// <summary>Seconds of mole time the mole still stays at the lure spot; 0 unless dwelling.</summary>
        public float LureDwellRemaining => LureDwelling ? Mathf.Max(0, lureDwellUntil - Elapsed) : 0;
        public string LastLureResult { get; private set; }

        /// <summary>
        /// A scare at <paramref name="sound"/>. fromPlayer: the player's own voice (range = StompRange, flees the way
        /// the player faces when underfoot). Otherwise an object's scare with its own range, always fleeing from the
        /// object. A successful scare cancels a running lure so the mole is not pulled straight back.
        /// </summary>
        bool Scare(Vector2 sound, float range, bool fromPlayer, RoundEventSource source)
        {
            float distance = Vector2.Distance(sound, Motion.Position);
            if (Surfaced)
            {
                LastSoundResult = "소리 무시: 굴 밖으로 나온 뒤";
                soundReason = InputReason.Surfaced;
                Events.Record(Elapsed, RoundEventKind.ScareIgnored, source, -1, sound, RoundEventReason.Surfaced);
                return false;
            }
            if (State == TargetState.Exhausted)
            {
                LastSoundResult = "소리 무시: 숨이 부족해 굴로 올라가는 중";
                soundReason = InputReason.Exhausted;
                Events.Record(Elapsed, RoundEventKind.ScareIgnored, source, -1, sound, RoundEventReason.Exhausted);
                return false;
            }
            if (State == TargetState.Startled)
            {
                LastSoundResult = "소리 무시: 이미 놀라 멈춘 중";
                soundReason = InputReason.Startled;
                Events.Record(Elapsed, RoundEventKind.ScareIgnored, source, -1, sound, RoundEventReason.Startled);
                return false;
            }
            if (distance > range)
            {
                LastSoundResult = $"소리 무시: 거리 {distance:F2}m > {range:F1}m";
                soundReason = InputReason.TooFar;
                Events.Record(Elapsed, RoundEventKind.ScareIgnored, source, -1, sound, RoundEventReason.Distance);
                return false;
            }
            RecordLureEnd(RoundEventReason.Scared);
            escape = PreviewScare(sound, fromPlayer);
            Stop();
            float previous = Breath;
            Breath = Mathf.Max(0, Breath - rules.ScareLoss);
            if (previous > rules.Threshold && Breath <= rules.Threshold)
                crossingCause = ExhaustionCause.Scare;
            LastSoundResult = $"소리 인정: 거리 {distance:F2}m";
            soundReason = InputReason.None;
            State = TargetState.Startled;
            ScareCount++;
            pauseRemaining = rules.PauseSeconds;
            Destination = escape?.Hole ?? -1;
            Events.Record(
                Elapsed,
                RoundEventKind.ScareAccepted,
                source,
                -1,
                sound,
                escape == null ? RoundEventReason.NoEscape : RoundEventReason.Hole(escape.Hole)
            );
            LastDecision =
                escape == null
                    ? "놀람: 도망갈 굴 없음 · 정지 후 평소 복귀"
                    : $"놀람 순간 도망 굴 {escape.Hole + 1} 결정";
            return true;
        }

        /// <summary>
        /// A lure at <paramref name="position"/>: within its radius a roaming mole walks to that spot, stays there for
        /// <paramref name="dwell"/> seconds of mole time, then roams again. Not there within <paramref name="duration"/>
        /// seconds it gives up (both timers run only inside Tick, so pauses pause them). A startled or tired mole
        /// ignores it; a newer lure replaces an older one; a spot with no route is ignored.
        /// <paramref name="ignored"/> is why nothing came of it (the event's detail), or null.
        /// </summary>
        bool Lure(
            Vector2 position,
            float radius,
            float duration,
            float dwell,
            RoundEventSource source,
            out string ignored
        )
        {
            ignored = null;
            float distance = Vector2.Distance(position, Motion.Position);
            if (Surfaced)
            {
                LastLureResult = "끌기 무시: 굴 밖으로 나온 뒤";
                ignored = RoundEventReason.Surfaced;
                Events.Record(Elapsed, RoundEventKind.LureIgnored, source, -1, position, ignored);
                return false;
            }
            if (State == TargetState.Startled)
            {
                LastLureResult = "끌기 무시: 놀라 멈춘 중";
                ignored = RoundEventReason.Startled;
                Events.Record(Elapsed, RoundEventKind.LureIgnored, source, -1, position, ignored);
                return false;
            }
            if (State == TargetState.Exhausted)
            {
                LastLureResult = "끌기 무시: 숨 찬 상태";
                ignored = RoundEventReason.Exhausted;
                Events.Record(Elapsed, RoundEventKind.LureIgnored, source, -1, position, ignored);
                return false;
            }
            if (distance > radius)
            {
                LastLureResult = $"끌기 무시: 거리 {distance:F2}m > {radius:F1}m";
                ignored = RoundEventReason.Distance;
                Events.Record(Elapsed, RoundEventKind.LureIgnored, source, -1, position, ignored);
                return false;
            }
            var route = Navigation.Find(Motion.Position, position);
            if (route == null)
            {
                LastLureResult = "끌기 무시: 유인 지점까지 길 없음";
                ignored = RoundEventReason.NoPath;
                Events.Record(Elapsed, RoundEventKind.LureIgnored, source, -1, position, ignored);
                return false;
            }
            // A zero duration follows the object until arrival; slow biomes must not consume the stay.
            RecordLureEnd(RoundEventReason.Replaced);
            LureSourcePosition = position;
            lureSource = source;
            lurePosition = route.Target;
            lureUntil = duration > 0 ? Elapsed + duration : float.PositiveInfinity;
            lureDwellSeconds = Mathf.Max(0, dwell);
            lurePhase = LurePhase.Travelling;
            LureCount++;
            Events.Record(Elapsed, RoundEventKind.LureAccepted, source, -1, position, $"route:{route.Length:F2}");
            LastLureResult =
                $"끌기 인정: 거리 {distance:F2}m · 유인 지점으로 ({(duration > 0 ? $"제한 {duration:F1}초" : "도착까지")} · 머무름 {dwell:F1}초)";
            LastDecision = LastLureResult;
            // Already on the spot: nothing to walk, the stay starts now.
            if (route.Length < .00001f)
                ArriveAtLure();
            else
                Follow(route);
            return true;
        }

        /// <summary>
        /// A hunt item's lure (the lure bell): the same rules as an object's, logged as the item's doing, with no
        /// limit on the way there. Called between ticks, as the other item effects are.
        /// </summary>
        internal bool Lure(Vector2 position, float radius, float dwell, out string ignored)
        {
            ignored = RoundEventReason.Invalid;
            return HuntNavigation.Finite(position)
                && Lure(position, radius, 0, dwell, RoundEventSource.Item, out ignored);
        }

        const float DwellTolerance = .0005f; // half a millisecond: below the ±1 ms the event log is compared with

        void ClearLure()
        {
            lurePhase = LurePhase.None;
        }

        /// <summary>The mole reached the lure spot: it stands there for the dwell time (the give-up timer no longer matters).</summary>
        void ArriveAtLure()
        {
            Stop();
            lurePhase = LurePhase.Dwelling;
            lureDwellUntil = Elapsed + lureDwellSeconds;
            LastDecision = lureDwellSeconds > .000001f ? "유인 지점 도착: 머무름" : "유인 지점 도착";
        }

        /// <summary>End an active lure once without choosing a destination or consuming randomness.</summary>
        void RecordLureEnd(string detail)
        {
            if (!LureActive)
                return;
            ClearLure();
            Events.Record(Elapsed, RoundEventKind.LureExpired, lureSource, -1, lurePosition, detail);
        }

        void EndLure(string detail)
        {
            RecordLureEnd(detail);
            if (State != TargetState.Normal)
                return;
            Stop();
            LastDecision =
                detail == RoundEventReason.DwellDone
                    ? "끌기 끝(머무름 뒤): 평소 목적지 선택"
                    : "끌기 끝(제한 시간): 평소 목적지 선택";
            TryDestination();
        }
    }
}
