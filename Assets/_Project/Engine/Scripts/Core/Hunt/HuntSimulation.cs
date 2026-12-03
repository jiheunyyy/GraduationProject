using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public enum TargetState
    {
        Normal,
        Startled,
        Exhausted,
    }

    public enum ExhaustionCause
    {
        None,
        Natural,
        Scare,
    }

    /// <summary>Why a spot cannot take an obstacle; None when it can.</summary>
    public enum ObstacleIssue
    {
        None,
        OutsideBoard,
        LimitReached,
        NearHole,
        AlreadyRegistered,
        Isolating,
    }

    /// <summary>One constant-speed piece of the mole's movement with its time span (review fix 7).</summary>
    public readonly struct MoveSegment
    {
        public readonly Vector2 From,
            To;
        public readonly float Start,
            End;

        public MoveSegment(Vector2 from, Vector2 to, float start, float end)
        {
            From = from;
            To = to;
            Start = start;
            End = end;
        }

        public Vector2 At(float t) => Vector2.Lerp(From, To, t);

        public float TimeAt(float t) => Mathf.Lerp(Start, End, Mathf.Clamp01(t));

        public float Length => Vector2.Distance(From, To);
    }

    public sealed class HuntSimulation
    {
        readonly HuntRules rules;
        readonly HuntInputQueue inputs;
        readonly System.Random random;
        readonly List<string> recoveryLog = new List<string>();
        float pauseRemaining,
            retryRemaining,
            blockedSeconds;
        bool fleeing;
        ExhaustionCause crossingCause;
        HuntPath escape;
        public HuntNavigation Navigation { get; }
        public RouteMotion Motion { get; }
        public PlayerPose Player { get; set; }
        public TargetState State { get; private set; }
        public ExhaustionCause Cause { get; private set; }
        public float Breath { get; private set; } = 1;
        public float Elapsed { get; private set; }
        public int CurrentHole { get; private set; }
        public int PreviousHole { get; private set; } = -1;
        public int Destination { get; private set; } = -1;
        public int TrapHole { get; }
        public bool Surfaced { get; private set; }
        public float FreezeRemaining { get; private set; }
        public float RevealRemaining { get; private set; }

        internal void Freeze(float seconds)
        {
            FreezeRemaining = Mathf.Max(FreezeRemaining, seconds);
        }

        internal void Reveal(float seconds)
        {
            RevealRemaining = Mathf.Max(RevealRemaining, seconds);
        }

        public bool Moving => FreezeRemaining <= 0 && !Surfaced && State != TargetState.Startled && Motion.Moving;

        /// <summary>Speed at the mole's current position: the rule speed × tired multiplier × the floor's scale (stage 5).</summary>
        public float Speed => SpeedAt(Motion.Position);
        public float BaseSpeed => rules.Speed * (State == TargetState.Exhausted ? rules.ExhaustedMultiplier : 1);

        /// <summary>Per-position speed multiplier (biome patches); null or 1 = unchanged. Breath stays time-based (decision 12).</summary>
        public Func<Vector2, float> SpeedScale { get; set; }

        public float ScaleAt(Vector2 position)
        {
            float scale = SpeedScale?.Invoke(position) ?? 1;
            return float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0 ? 1 : scale;
        }

        public float SpeedAt(Vector2 position) => BaseSpeed * ScaleAt(position);

        public float PauseRemaining => pauseRemaining;
        public int RecoveryCount { get; private set; }
        public IReadOnlyList<string> RecoveryLog => recoveryLog.AsReadOnly();
        public PathSafety ActiveSafety { get; private set; }
        public string LastDecision { get; private set; } = "평소 목적지 선택";

        // Debug-only: why the last stomp/object sound did or did not startle the mole (names the distance).
        public string LastSoundResult { get; private set; }

        // Why the last scare did nothing (None when it scared); goes out with the input's result.
        InputReason soundReason;
        public string ObstacleFeedback { get; private set; }

        /// <summary>What the last obstacle request came to, for the screen to word (ObstacleFeedback is its trace).</summary>
        public InputReason LastObstacleReason { get; private set; }
        public string ObstacleDecision { get; private set; }
        public int ObstacleDecisions { get; private set; }
        public bool LastObstacleAccepted { get; private set; }
        public Vector2 LastObstaclePoint { get; private set; }
        public int InputCount { get; private set; }
        public int StompInputs { get; private set; }
        public int ObstacleInputs { get; private set; }
        public int FlashInputs { get; private set; }
        public int ScareCount { get; private set; }

        /// <summary>Voice/stomp sounds that actually startled the mole (result screen count).</summary>
        public int EffectiveStomps { get; private set; }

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

        public int LureCount { get; private set; }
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

        /// <summary>Counts each time a fleeing mole crossed the trap with too much breath to be caught; the HUD shows a note.</summary>
        public int TrapPasses { get; private set; }
        public HuntInput LastInput { get; private set; }

        /// <summary>Round facts (expansion plan §2). Shared with the round that owns this simulation; never null.</summary>
        public RoundEventLog Events { get; }

        /// <summary>Set by the round that owns this simulation: it commits the tick's events after its trackers. Standalone (tests) the simulation commits itself.</summary>
        public bool OwnerCommits { get; set; }

        public HuntSimulation(
            HuntNavigation navigation,
            HuntRules rules,
            HuntInputQueue inputs,
            int startHole = 0,
            int seed = 1,
            RoundEventLog events = null
        )
        {
            Events = events ?? new RoundEventLog();
            rules.Validate();
            if (navigation.Holes.Count < 2 || startHole < 0 || startHole >= navigation.Holes.Count)
                throw new ArgumentException("At least two holes and a valid starting hole are required.");
            this.rules = rules;
            this.inputs = inputs;
            Navigation = navigation;
            random = new System.Random(seed);
            CurrentHole = startHole;
            Motion = new RouteMotion(navigation.Holes[startHole]);
            TrapHole = FarthestHole(navigation, startHole);
            if (TrapHole < 0)
                throw new ArgumentException("No connected trap hole.");
            TryDestination();
        }

        public static int FarthestHole(HuntNavigation navigation, int start)
        {
            int best = -1;
            float distance = -1;
            for (int i = 0; i < navigation.Holes.Count; i++)
            {
                if (i == start)
                    continue;
                var path = navigation.Find(navigation.Holes[start], i);
                if (path != null && path.Length > distance + .00001f)
                {
                    best = i;
                    distance = path.Length;
                }
            }
            return best;
        }

        List<HuntPath> Paths(PathSafety safety)
        {
            var result = new List<HuntPath>();
            for (int i = 0; i < Navigation.Holes.Count; i++)
            {
                var p = Navigation.Find(Motion.Position, i, safety);
                if (p != null)
                    result.Add(p);
            }
            return result;
        }

        List<HuntPath> NormalCandidates(List<HuntPath> paths, bool allowPrevious)
        {
            var sorted = paths.FindAll(p =>
                p.Hole != TrapHole
                && p.Hole != CurrentHole
                && (allowPrevious || p.Hole != PreviousHole)
                && p.Length > .00001f
            );
            sorted.Sort(
                (a, b) =>
                {
                    int d = Vector2
                        .Distance(Motion.Position, Navigation.Holes[a.Hole])
                        .CompareTo(Vector2.Distance(Motion.Position, Navigation.Holes[b.Hole]));
                    return d != 0 ? d : a.Hole.CompareTo(b.Hole);
                }
            );
            // Near-to-far suppression: retain only the nearer hole inside each overlapping cone.
            var result = new List<HuntPath>();
            foreach (var path in sorted)
            {
                Vector2 direction = Navigation.Holes[path.Hole] - Motion.Position;
                if (
                    !result.Exists(p =>
                        Vector2.Angle(direction, Navigation.Holes[p.Hole] - Motion.Position) <= rules.DirectionOverlap
                    )
                )
                    result.Add(path);
            }
            return result;
        }

        HuntPath Nearest(List<HuntPath> paths, bool includeTrap)
        {
            HuntPath best = null;
            foreach (var p in paths)
                if (
                    (includeTrap || p.Hole != TrapHole)
                    && (
                        best == null
                        || p.Length < best.Length - .00001f
                        || Mathf.Abs(p.Length - best.Length) <= .00001f && p.Hole < best.Hole
                    )
                )
                    best = p;
            return best;
        }

        // An object acts as a wall in its direction: a hole beyond it, inside its cone, is not a destination.
        public bool Shadowed(int hole)
        {
            Vector2 toHole = Navigation.Holes[hole] - Motion.Position;
            float holeDistance = toHole.magnitude;
            foreach (var obstacle in Navigation.Obstacles)
            {
                Vector2 toObstacle = obstacle - Motion.Position;
                float distance = toObstacle.magnitude;
                // Inside or touching its circle the mole only digs outward (HuntNavigation exit rule); no cone applies.
                if (distance <= rules.ObstacleRadius)
                    continue;
                if (distance < holeDistance && Vector2.Angle(toHole, toObstacle) <= rules.ObstacleBlockDegrees)
                    return true;
            }
            return false;
        }

        List<HuntPath> Open(List<HuntPath> paths) => paths.FindAll(p => !Shadowed(p.Hole));

        // Each choice prefers unblocked directions and relaxes the object cones only when nothing else remains.
        HuntPath ExhaustedChoice(List<HuntPath> paths, bool includeTrap) =>
            Nearest(Open(paths), includeTrap) ?? Nearest(paths, includeTrap);

        HuntPath EscapeChoice(List<HuntPath> paths, Vector2 sound, bool fromPlayer = true) =>
            SelectEscape(Open(paths), sound, fromPlayer) ?? SelectEscape(paths, sound, fromPlayer);

        List<HuntPath> NormalChoices(List<HuntPath> paths)
        {
            var open = Open(paths);
            var candidates = NormalCandidates(open, false);
            if (candidates.Count == 0)
                candidates = NormalCandidates(open, true);
            // The player's objects wall off every roaming hole but the trap is still open: herding sends the mole there.
            // Without objects nothing is shadowed, so normal roaming still never chooses the trap on its own.
            if (candidates.Count == 0 && NormalCandidates(paths, true).Count > 0)
            {
                var trap = open.Find(p => p.Hole == TrapHole && p.Length > .00001f);
                if (trap != null)
                    return new List<HuntPath> { trap };
            }
            if (candidates.Count == 0)
                candidates = NormalCandidates(paths, false);
            if (candidates.Count == 0)
                candidates = NormalCandidates(paths, true);
            return candidates;
        }

        public HuntPath PreviewExhausted(bool fromScare) => ExhaustedChoice(Paths(PathSafety.Normal), fromScare);

        public HuntPath PreviewScare(Vector2 soundPosition, bool fromPlayer = true) =>
            EscapeChoice(Paths(PathSafety.Normal), soundPosition, fromPlayer);

        public IReadOnlyList<HuntPath> DebugPaths() => Paths(PathSafety.Normal).AsReadOnly();

        public IReadOnlyList<HuntPath> PreviewNormalCandidates(bool allowPrevious = false) =>
            NormalCandidates(Open(Paths(PathSafety.Normal)), allowPrevious).AsReadOnly();

        // The player stands where the sound came from: a route that would bring the mole closer to the sound than it
        // already is runs past the player, so it counts as blocked ("standing on a route closes it").
        bool PassesPlayer(HuntPath path, Vector2 sound)
        {
            float limit = Vector2.Distance(Motion.Position, sound) - rules.PlayerPassMargin;
            for (int i = 1; i < path.Points.Count; i++)
                if (HuntNavigation.DistanceToSegment(sound, path.Points[i - 1], path.Points[i]) < limit)
                    return true;
            return false;
        }

        // Scared right under the player the mole-to-sound vector is tracking noise, so the mole flees the way the
        // player is facing (the player is pushing it forward) instead. An object's scare has no player behind it:
        // it always flees from the object; at the exact same spot it reverses its heading, or picks a seeded direction.
        Vector2 AwayFrom(Vector2 sound, bool fromPlayer)
        {
            Vector2 offset = Motion.Position - sound;
            if (fromPlayer)
            {
                if (offset.magnitude >= rules.UnderfootDistance)
                    return offset.normalized;
                Vector3 facing = Player.Rotation * Vector3.forward;
                var ground = new Vector2(facing.x, facing.z);
                return ground.sqrMagnitude > .01f ? ground.normalized : offset.normalized;
            }
            if (offset.sqrMagnitude > .000001f)
                return offset.normalized;
            if (Motion.Moving)
            {
                Vector2 heading = Motion.Route[Motion.Waypoint] - Motion.Position;
                if (heading.sqrMagnitude > .000001f)
                    return -heading.normalized;
            }
            float angle = (float)(random.NextDouble() * Mathf.PI * 2);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        HuntPath SelectEscape(List<HuntPath> paths, Vector2 soundPosition, bool fromPlayer = true)
        {
            Vector2 away = AwayFrom(soundPosition, fromPlayer);
            // Routes past the player are dropped first; then the minimum travel and initial-direction cone relax.
            // Every tier ranks by how well the destination lines up with "away from the sound" (so where the player
            // stands steers the mole); within EscapeTieDegrees the hole farther from the sound wins.
            // Two passes, so the tie window stays anchored at the best alignment and the hole order never matters.
            var allowed = new List<HuntPath>();
            for (int tier = 0; tier < 4 && allowed.Count == 0; tier++)
                foreach (var p in paths)
                {
                    if (p.Length < .00001f || tier == 0 && p.Length < rules.MinimumEscapeDistance)
                        continue;
                    if (
                        tier < 2
                        && Vector2.Angle(away, p.FirstDirection(rules.EscapeSampleLength))
                            > rules.EscapeConeDegrees + .00001f
                    )
                        continue;
                    if (tier < 3 && PassesPlayer(p, soundPosition))
                        continue;
                    allowed.Add(p);
                }
            float bestAngle = float.PositiveInfinity;
            foreach (var p in allowed)
                bestAngle = Mathf.Min(bestAngle, Vector2.Angle(away, Navigation.Holes[p.Hole] - Motion.Position));
            HuntPath best = null;
            float bestDistance = -1;
            foreach (var p in allowed)
            {
                if (
                    Vector2.Angle(away, Navigation.Holes[p.Hole] - Motion.Position)
                    > bestAngle + rules.EscapeTieDegrees
                )
                    continue;
                float distance = Vector2.Distance(Navigation.Holes[p.Hole], soundPosition);
                if (
                    best == null
                    || distance > bestDistance + .00001f
                    || Mathf.Abs(distance - bestDistance) <= .00001f && p.Hole < best.Hole
                )
                {
                    best = p;
                    bestDistance = distance;
                }
            }
            return best;
        }

        void Follow(HuntPath path, bool escaping = false)
        {
            Destination = path.Hole;
            ActiveSafety = path.Safety;
            fleeing = escaping;
            Motion.Follow(path.Points);
            blockedSeconds = 0;
            retryRemaining = rules.RetrySeconds;
        }

        void Stop()
        {
            Motion.Follow(Array.Empty<Vector2>());
            Destination = -1;
            fleeing = false;
        }

        bool TryDestination()
        {
            var paths = Paths(PathSafety.Normal);
            if (Choose(paths))
                return true;
            // Relax masks only after *all* normal reachable choices fail and the wait has elapsed.
            // Choose already exhausted the normal candidate rules, including previous-hole relaxation.
            // A reachable trap alone must not prevent recovery of a legal roaming destination.
            if (blockedSeconds + .00001f < rules.RecoverySeconds)
                return false;
            foreach (PathSafety safety in new[] { PathSafety.IgnoreOtherHoles, PathSafety.IgnoreObstacles })
            {
                if (!Choose(Paths(safety)))
                    continue;
                RecoveryCount++;
                string reason =
                    State == TargetState.Exhausted
                        ? "숨 찬 상태: 도달 가능한 굴 없음"
                        : "평소: 도달 가능한 다른 굴 없음";
                string entry = $"{Elapsed:F1}s · {reason} → {safety}";
                recoveryLog.Add(entry);
                LastDecision = entry;
                return true;
            }
            LastDecision = "이동 범위 연결 없음: 범위 안에서 대기·재탐색";
            return false;
        }

        bool Choose(List<HuntPath> paths)
        {
            HuntPath choice;
            if (State == TargetState.Exhausted)
                choice = ExhaustedChoice(paths, Cause == ExhaustionCause.Scare);
            else
            {
                // A lure on the way owns the destination: re-route to its spot; no route any more → give it up.
                if (LureTravelling)
                {
                    var toLure = Navigation.Find(Motion.Position, lurePosition);
                    if (toLure != null)
                    {
                        Follow(toLure);
                        LastDecision = "끌림: 유인 지점으로 다시 경로";
                        return true;
                    }
                    RecordLureEnd(RoundEventReason.NoPath);
                    LastDecision = "끌기 포기: 유인 지점까지 길 없음";
                }
                var candidates = NormalChoices(paths);
                choice = candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
            }
            if (choice == null)
                return false;
            Follow(choice);
            return true;
        }

        /// <summary>One exit from the startled pause; exhaustion keeps the chosen escape hole.</summary>
        void FinishStartle()
        {
            State = TargetState.Normal;
            if (escape != null)
                Follow(escape, true);
            if (Breath <= rules.Threshold)
            {
                Exhaust();
                return;
            }
            if (escape == null)
            {
                Stop();
                TryDestination();
            }
            escape = null;
        }

        void Exhaust()
        {
            int target = Destination;
            bool towardTrap = State == TargetState.Normal && target == TrapHole;
            // User decision 2026-10-19: a mole running from a scare keeps that escape hole when it runs out of breath.
            bool fleeingRun = State == TargetState.Normal && fleeing && target >= 0;
            State = TargetState.Exhausted;
            Cause = crossingCause == ExhaustionCause.None ? ExhaustionCause.Natural : crossingCause;
            Events.Record(
                Elapsed,
                RoundEventKind.Exhausted,
                RoundEventSource.System,
                -1,
                Motion.Position,
                Cause.ToString()
            );
            // A tired mole follows the exhaustion rules only; a running lure ends here.
            RecordLureEnd(RoundEventReason.Exhausted);
            escape = null;
            Stop();
            blockedSeconds = 0;
            // Only the player's scare can make the trap a destination, so natural exhaustion on that run keeps it.
            if (fleeingRun || towardTrap && Cause == ExhaustionCause.Natural)
            {
                var keep = Navigation.Find(Motion.Position, target);
                if (keep != null)
                {
                    Follow(keep, fleeingRun);
                    LastDecision = fleeingRun ? "도망 중 숨 참: 도망 굴 유지" : "덫으로 가던 중 숨 참: 덫 유지";
                    return;
                }
            }
            LastDecision =
                Cause == ExhaustionCause.Scare
                    ? "놀람으로 숨 참: 도망 굴 없음 · 가장 가까운 굴"
                    : "자연 감소로 숨 참: 덫 제외";
            TryDestination();
        }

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

        // Player-facing wording never names the mole, its route or a hole number; LastDecision stays debug-only.
        bool RejectObstacle(string decision, ObstacleIssue issue)
        {
            LastDecision = ObstacleDecision = decision;
            ObstacleFeedback = IssueText(issue);
            LastObstacleReason = Reason(issue);
            return false;
        }

        public bool RegisterObstacle(Vector2 point)
        {
            ObstacleDecisions++;
            LastObstaclePoint = point;
            LastObstacleAccepted = false;
            var issue = ObstacleIssueAt(point);
            if (issue != ObstacleIssue.None)
                return RejectObstacle(
                    "장애물 거부: " + (issue == ObstacleIssue.NearHole ? "굴 보호 범위와 겹침" : IssueText(issue)),
                    issue
                );
            int id = Navigation.AddObstacle(point);
            ObstaclesRegistered++;
            Events.Record(Elapsed, RoundEventKind.ObstacleRegistered, RoundEventSource.Obstacle, id, point);
            return AcceptObstacle(point, id);
        }

        /// <summary>Obstacles registered this round in total (removed ones included); Navigation.Obstacles.Count is the current number.</summary>
        public int ObstaclesRegistered { get; private set; }
        public int ObstacleRemovals { get; private set; }
        public int ReleaseInputs { get; private set; }
        public string LastReleaseResult { get; private set; }

        /// <summary>
        /// Unregisters an obstacle (stage 1). Routes and destination choices made from now on see the freed floor;
        /// the current plan is kept (it is still valid), nothing is startled and no destination is forced.
        /// </summary>
        public bool RemoveObstacle(int installationId)
        {
            var installation = Navigation.ObstacleById(installationId);
            if (installation == null)
            {
                LastReleaseResult = $"해제 무시: 등록되지 않은 물건 #{installationId}";
                return false;
            }
            Navigation.RemoveObstacle(installationId);
            ObstacleRemovals++;
            Events.Record(
                Elapsed,
                RoundEventKind.ObstacleRemoved,
                RoundEventSource.Obstacle,
                installationId,
                installation.Value.Position
            );
            LastReleaseResult = $"물건 #{installationId} 등록 해제";
            LastDecision = "물건 해제: 다음 결정부터 반영";
            return true;
        }

        /// <summary>The trace line for why a spot cannot take an obstacle, or null when it can.</summary>
        public string ObstaclePlacementIssue(Vector2 point) => IssueText(ObstacleIssueAt(point));

        /// <summary>Why a spot cannot take an obstacle, for the screen to word; None when it can.</summary>
        public InputReason ObstaclePlacementReason(Vector2 point) => Reason(ObstacleIssueAt(point));

        static InputReason Reason(ObstacleIssue issue) =>
            issue switch
            {
                ObstacleIssue.OutsideBoard => InputReason.ObstacleOutsideBoard,
                ObstacleIssue.LimitReached => InputReason.ObstacleLimit,
                ObstacleIssue.NearHole => InputReason.ObstacleNearHole,
                ObstacleIssue.AlreadyRegistered => InputReason.ObstacleOccupied,
                ObstacleIssue.Isolating => InputReason.ObstacleIsolating,
                _ => InputReason.None,
            };

        static string IssueText(ObstacleIssue issue) =>
            issue switch
            {
                ObstacleIssue.OutsideBoard => "물건 등록 불가 · 게임판 밖",
                ObstacleIssue.LimitReached => "물건 등록 불가 · 개수 제한",
                ObstacleIssue.NearHole => "물건 등록 불가 · 굴과 너무 가까움",
                ObstacleIssue.AlreadyRegistered => "이미 등록된 물건",
                ObstacleIssue.Isolating => "물건 등록 불가 · 굴 또는 몰이 대상이 고립되는 위치",
                _ => null,
            };

        /// <summary>Checks the same admission rules as registration, without changing gameplay state.</summary>
        public ObstacleIssue ObstacleIssueAt(Vector2 point)
        {
            if (Surfaced || !HuntNavigation.Finite(point) || !Navigation.Grid.IsWalkable(point))
                return ObstacleIssue.OutsideBoard;
            if (Navigation.Obstacles.Count >= rules.ObstacleLimit)
                return ObstacleIssue.LimitReached;
            foreach (var hole in Navigation.Holes)
                if (Vector2.Distance(hole, point) < rules.HolePlacementExclusionRadius)
                    return ObstacleIssue.NearHole;
            foreach (var obstacle in Navigation.Obstacles)
                if (Vector2.Distance(obstacle, point) < rules.ObstacleRadius)
                    return ObstacleIssue.AlreadyRegistered;
            var candidate = Navigation.WithCandidate(point);
            bool valid = false;
            for (int h = 0; h < candidate.Holes.Count; h++)
                if (candidate.Find(Motion.Position, h) != null)
                {
                    valid = true;
                    break;
                }
            for (int a = 0; valid && a < candidate.Holes.Count; a++)
            for (int b = 0; valid && b < candidate.Holes.Count; b++)
                if (a != b && candidate.Find(candidate.Holes[a], b) == null)
                    valid = false;
            return valid ? ObstacleIssue.None : ObstacleIssue.Isolating;
        }

        bool AcceptObstacle(Vector2 point, int installationId)
        {
            LastObstacleAccepted = true;
            // Snapshot the plan before the obstacle is processed: only a real change of destination or route is an event.
            int destinationBefore = Destination;
            var routeBefore = new List<Vector2>();
            for (int i = Motion.Waypoint; i < Motion.Route.Count; i++)
                routeBefore.Add(Motion.Route[i]);
            LastDecision = ObstacleDecision = "장애물 승인: 현재 위치에서 경로 재계산";
            ObstacleFeedback = "물건 등록됨";
            LastObstacleReason = InputReason.ObstacleRegistered;
            if (State == TargetState.Startled)
            {
                // Keep the instant-of-scare destination; update only its route after topology changes.
                escape = escape == null ? null : Navigation.Find(Motion.Position, escape.Hole);
                Destination = escape?.Hole ?? -1;
            }
            else if (LureTravelling)
            {
                // On the way to a lure: re-route to its spot around the object, or give the lure up when it is cut off.
                var path = Navigation.Find(Motion.Position, lurePosition);
                if (path != null)
                    Follow(path);
                else
                {
                    Stop();
                    blockedSeconds = 0;
                    LastDecision = "물건이 길을 막음: 끌기 포기";
                    EndLure(RoundEventReason.Blocked);
                }
            }
            else if (LureDwelling) { } // standing at the lure spot: the stay goes on
            else if (Destination >= 0)
            {
                // An object on the current route, or walling off the destination, turns the mole away instead of
                // letting it skirt the object. Out of stomp range this is silent: no "!", pause or breath loss.
                bool blocked = RouteTouches(point) || Shadowed(Destination);
                var path = blocked ? null : Navigation.Find(Motion.Position, Destination);
                if (path != null)
                    Follow(path, fleeing);
                else
                {
                    Stop();
                    blockedSeconds = 0;
                    if (blocked)
                        LastDecision = "물건이 길을 막음: 목적지 변경";
                    // Normal chooses a new roaming target; exhausted retains its cause and nearest-hole rule.
                    TryDestination();
                }
            }
            else
                TryDestination();
            RecordRouteChange(destinationBefore, routeBefore, installationId);
            Scare(point, rules.StompRange, true, RoundEventSource.Obstacle);
            return true;
        }

        void RecordRouteChange(int destinationBefore, List<Vector2> routeBefore, int installationId)
        {
            // A re-found route from mid-way is never point-for-point identical to the old remainder, so "route" means
            // the new line actually leaves the old one: some new point lies farther than the obstacle radius from the
            // old polyline, or the length differs by more than a tenth of a metre.
            string change = null;
            if (Destination != destinationBefore)
                change = RoundEventReason.Destination;
            else if (Destination >= 0 || Motion.Moving || routeBefore.Count > 0) // a hole, or a lure spot, as the goal
            {
                float oldLength = 0,
                    newLength = 0;
                Vector2 from = Motion.Position;
                for (int i = 0; i < routeBefore.Count; i++)
                {
                    oldLength += Vector2.Distance(from, routeBefore[i]);
                    from = routeBefore[i];
                }
                from = Motion.Position;
                float deviation = 0;
                for (int i = Motion.Waypoint; i < Motion.Route.Count; i++)
                {
                    newLength += Vector2.Distance(from, Motion.Route[i]);
                    from = Motion.Route[i];
                    float nearest = float.PositiveInfinity;
                    Vector2 a = Motion.Position;
                    for (int k = 0; k < routeBefore.Count; k++)
                    {
                        nearest = Mathf.Min(
                            nearest,
                            HuntNavigation.DistanceToSegment(Motion.Route[i], a, routeBefore[k])
                        );
                        a = routeBefore[k];
                    }
                    if (routeBefore.Count == 0)
                        nearest = Vector2.Distance(Motion.Route[i], Motion.Position);
                    deviation = Mathf.Max(deviation, nearest);
                }
                if (deviation > rules.ObstacleRadius || Mathf.Abs(newLength - oldLength) > .1f)
                    change = RoundEventReason.Route;
            }
            if (change != null)
                Events.Record(
                    Elapsed,
                    RoundEventKind.RouteChanged,
                    RoundEventSource.Obstacle,
                    installationId,
                    Motion.Position,
                    change
                );
        }

        bool RouteTouches(Vector2 obstacle)
        {
            Vector2 from = Motion.Position;
            for (int i = Motion.Waypoint; i < Motion.Route.Count; i++)
            {
                if (HuntNavigation.DistanceToSegment(obstacle, from, Motion.Route[i]) < rules.ObstacleRadius)
                    return true;
                from = Motion.Route[i];
            }
            return false;
        }

        void ArriveAtHole(int hole, bool captured = false)
        {
            PreviousHole = CurrentHole;
            CurrentHole = hole;
            Stop();
            if (captured)
            {
                Surfaced = true;
                LastDecision = "덫 굴 반경 진입: 포획";
                Events.Record(
                    Elapsed,
                    RoundEventKind.Captured,
                    RoundEventSource.System,
                    -1,
                    Navigation.Holes[hole],
                    RoundEventReason.Hole(hole)
                );
                return;
            }
            if (hole == TrapHole && State == TargetState.Normal)
            {
                TrapPasses++;
                LastDecision = $"덫 통과: 숨 {Breath:P0} > {rules.TrapCaptureBreath:P0}";
            }
            if (State == TargetState.Exhausted)
            {
                Surfaced = true;
                LastDecision = "굴 도착";
                Events.Record(
                    Elapsed,
                    RoundEventKind.Emerged,
                    RoundEventSource.System,
                    -1,
                    Navigation.Holes[hole],
                    RoundEventReason.Hole(hole)
                );
            }
            else
                TryDestination();
        }

        /// <summary>
        /// The straight pieces the mole moved along in the last Tick, each with the mole time it started and ended
        /// (one piece is one constant-speed step, so a point along it has an exact time). Sensors and biome visits
        /// read these, never just the end position.
        /// </summary>
        public IReadOnlyList<MoveSegment> Segments => segments;
        readonly List<MoveSegment> segments = new List<MoveSegment>();

        void Move(float step, float speed)
        {
            Vector2 from = Motion.Position;
            Motion.Tick(step, speed);
            if ((Motion.Position - from).sqrMagnitude > 0)
                segments.Add(new MoveSegment(from, Motion.Position, Elapsed, Elapsed + step));
        }

        public void Tick(float seconds)
        {
            TickCore(seconds);
            if (!OwnerCommits)
                Events.Commit();
        }

        void TickCore(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            segments.Clear();
            Events.BeginTick();
            // Scares (voice, object, obstacle) first, lures after: in one tick a scare always beats a lure.
            var lures = new List<HuntInput>();
            while (inputs.TryRead(out var input))
            {
                LastInput = input;
                InputCount++;
                if (input.Kind == HuntInputKind.Stomp)
                {
                    StompInputs++;
                    bool accepted =
                        HuntNavigation.Finite(input.GroundPosition)
                        && Scare(input.GroundPosition, rules.StompRange, true, RoundEventSource.Voice);
                    if (accepted)
                        EffectiveStomps++;
                    input.Complete(
                        accepted,
                        HuntNavigation.Finite(input.GroundPosition) ? LastSoundResult : "유효하지 않은 위치",
                        HuntNavigation.Finite(input.GroundPosition) ? soundReason : InputReason.InvalidPosition
                    );
                }
                else if (input.Kind == HuntInputKind.ScareAt)
                {
                    ObjectScareInputs++;
                    bool accepted =
                        HuntNavigation.Finite(input.GroundPosition)
                        && Scare(input.GroundPosition, input.Radius, false, RoundEventSource.Object);
                    input.Complete(
                        accepted,
                        HuntNavigation.Finite(input.GroundPosition) ? LastSoundResult : "유효하지 않은 위치",
                        HuntNavigation.Finite(input.GroundPosition) ? soundReason : InputReason.InvalidPosition
                    );
                }
                else if (input.Kind == HuntInputKind.LureAt)
                    lures.Add(input);
                else if (input.Kind == HuntInputKind.ObstacleRequested)
                {
                    ObstacleInputs++;
                    bool accepted = RegisterObstacle(input.GroundPosition);
                    input.Complete(accepted, ObstacleFeedback, LastObstacleReason);
                }
                else if (input.Kind == HuntInputKind.ObstacleReleaseRequested)
                {
                    ReleaseInputs++;
                    bool accepted = RemoveObstacle(input.InstallationId);
                    input.Complete(accepted, accepted ? "장애물 해제" : "이미 해제된 장애물");
                }
                else
                {
                    FlashInputs++;
                    LastDecision = "빛 입력은 한 판 진행기가 처리해요";
                    input.Complete(false, LastDecision);
                }
            }
            foreach (var lure in lures)
            {
                LureInputs++;
                bool accepted =
                    HuntNavigation.Finite(lure.GroundPosition)
                    && Lure(
                        lure.GroundPosition,
                        lure.Radius,
                        lure.Duration,
                        lure.LureDwell,
                        RoundEventSource.Object,
                        out _
                    );
                lure.Complete(
                    accepted,
                    HuntNavigation.Finite(lure.GroundPosition) ? LastLureResult : "유효하지 않은 위치"
                );
            }
            // Split at state boundaries, arrivals and retry times so long frames cannot skip breath crossings.
            while (seconds > .000001f && !Surfaced)
            {
                if (FreezeRemaining > 0)
                {
                    float frozen = Mathf.Min(seconds, FreezeRemaining);
                    Advance(frozen);
                    seconds -= frozen;
                    FreezeRemaining = Mathf.Max(0, FreezeRemaining - frozen);
                    continue;
                }
                if (State == TargetState.Startled)
                {
                    float dt = Mathf.Min(seconds, pauseRemaining);
                    Advance(dt);
                    seconds -= dt;
                    pauseRemaining -= dt;
                    if (pauseRemaining > .000001f)
                        continue;
                    FinishStartle();
                    continue;
                }
                if (State == TargetState.Normal && Breath <= rules.Threshold + .0000001f)
                {
                    Exhaust();
                    continue;
                }
                // A lure not reached in time is given up before anything else moves (its limit is a step boundary below).
                if (LureTravelling && Elapsed >= lureUntil - .0000001f)
                {
                    EndLure(RoundEventReason.Timeout);
                    continue;
                }
                // At the lure spot: stand still for the dwell time (mole time only, so a paused game pauses the stay),
                // then roam again. Breath does not drain while standing, as when waiting for a route.
                if (LureDwelling)
                {
                    float dt = Mathf.Min(seconds, Mathf.Max(0, lureDwellUntil - Elapsed));
                    Advance(dt);
                    seconds -= dt;
                    if (Elapsed >= lureDwellUntil - DwellTolerance)
                        EndLure(RoundEventReason.DwellDone);
                    continue;
                }
                if (!Motion.Moving)
                {
                    float dt = Mathf.Min(seconds, Mathf.Max(.000001f, retryRemaining));
                    if (LureTravelling)
                        dt = Mathf.Min(dt, Mathf.Max(.000001f, lureUntil - Elapsed));
                    Advance(dt);
                    seconds -= dt;
                    retryRemaining -= dt;
                    blockedSeconds += dt;
                    if (retryRemaining <= .000001f)
                    {
                        retryRemaining = rules.RetrySeconds;
                        TryDestination();
                    }
                    continue;
                }
                float remaining = Motion.RemainingDistance;
                // Step boundaries: the end of the current route segment (stage 4), the lure's expiry (stage 4) and the
                // next grid line (stage 5). A step never crosses one, so one speed — sampled at the middle of the slice
                // it covers — is exact for the whole step; a zero-length remainder still advances by a hair so the loop
                // cannot stall, with its time and breath accounted for.
                float slice = Mathf.Max(
                    Mathf.Min(Motion.DistanceToWaypoint, Motion.DistanceToCellBoundary(Navigation.Grid.CellSize)),
                    .00001f
                );
                float speed = SpeedAt(Motion.Position + Motion.Heading * (slice * .5f));
                float step = Mathf.Min(seconds, remaining / speed);
                if (State == TargetState.Normal)
                    step = Mathf.Min(step, Mathf.Max(0, (Breath - rules.Threshold) * rules.BreathSeconds));
                // Stop exactly at the trap radius so capture timing does not depend on frame length.
                bool towardTrap = Destination == TrapHole;
                if (towardTrap && remaining > rules.HoleRadius + .00001f)
                    step = Mathf.Min(step, (remaining - rules.HoleRadius) / speed);
                step = Mathf.Min(step, slice / speed);
                if (LureTravelling)
                    step = Mathf.Min(step, Mathf.Max(.000001f, lureUntil - Elapsed));
                Move(step, speed);
                Advance(step);
                seconds -= step;
                if (State == TargetState.Normal)
                {
                    Breath = Mathf.Max(0, Breath - step / rules.BreathSeconds);
                    if (Breath <= rules.Threshold + .0000001f)
                    {
                        Breath = rules.Threshold;
                        crossingCause = ExhaustionCause.Natural;
                        Exhaust();
                        continue;
                    }
                }
                else
                    Breath = Mathf.Max(0, Breath - step / rules.BreathSeconds);
                // The trap becomes a destination only through the player's scares; entering its radius tired enough wins.
                if (
                    towardTrap
                    && Motion.RemainingDistance <= rules.HoleRadius + .00001f
                    && Breath <= rules.TrapCaptureBreath + .0000001f
                )
                {
                    ArriveAtHole(TrapHole, true);
                    continue;
                }
                if (Motion.RemainingDistance < .00001f)
                {
                    {
                        Vector2 f = Motion.Position;
                        Motion.Tick(.0001f, Speed);
                        if ((Motion.Position - f).sqrMagnitude > 0)
                            segments.Add(new MoveSegment(f, Motion.Position, Elapsed, Elapsed));
                    }
                    // The end of a lure route is the object, not a hole: the stay begins, the hole bookkeeping is untouched.
                    if (LureTravelling && Destination < 0)
                    {
                        ArriveAtLure();
                        continue;
                    }
                    ArriveAtHole(Destination);
                }
            }
        }

        // Burrow time: both item timers count only while the target is underground, so a surfaced target
        // never consumes seconds the player cannot benefit from. Freeze is consumed in the frozen slice above.
        void Advance(float dt)
        {
            Elapsed += dt;
            RevealRemaining = Mathf.Max(0, RevealRemaining - dt);
        }

        public void ResumeAfterLight(float restoredBreath)
        {
            if (!Surfaced)
                throw new InvalidOperationException("Light rescue requires a surfaced mole.");
            if (!(restoredBreath > rules.Threshold && restoredBreath <= 1))
                throw new ArgumentOutOfRangeException(nameof(restoredBreath));
            Surfaced = false;
            Breath = restoredBreath;
            State = TargetState.Normal;
            Cause = ExhaustionCause.None;
            crossingCause = ExhaustionCause.None;
            pauseRemaining = blockedSeconds = 0;
            escape = null;
            ClearLure();
            Stop();
            Events.Record(Elapsed, RoundEventKind.Resumed, RoundEventSource.Light, -1, Motion.Position);
            LastDecision = "빛 만회 성공 · 숨 회복 후 배회";
            TryDestination();
        }
    }
}
