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

    public sealed partial class HuntSimulation
    {
        readonly HuntRules rules;
        readonly HuntInputQueue inputs;
        readonly System.Random random;
        readonly List<string> recoveryLog = new List<string>();
        internal readonly HuntRouteChoice routes;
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
        public int InputCount { get; private set; }
        public int StompInputs { get; private set; }
        public int ObstacleInputs { get; private set; }
        public int FlashInputs { get; private set; }
        public int ScareCount { get; private set; }

        /// <summary>Voice/stomp sounds that actually startled the mole (result screen count).</summary>
        public int EffectiveStomps { get; private set; }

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
            routes = new HuntRouteChoice(this, rules, random);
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

        // Where the mole could go is HuntRouteChoice's; these let the debug views and the verifications read it.
        public bool Shadowed(int hole) => routes.Shadowed(hole);

        public HuntPath PreviewExhausted(bool fromScare) =>
            routes.ExhaustedChoice(routes.Paths(PathSafety.Normal), fromScare);

        public HuntPath PreviewScare(Vector2 soundPosition, bool fromPlayer = true) =>
            routes.EscapeChoice(routes.Paths(PathSafety.Normal), soundPosition, fromPlayer);

        public IReadOnlyList<HuntPath> DebugPaths() => routes.Paths(PathSafety.Normal).AsReadOnly();

        public IReadOnlyList<HuntPath> PreviewNormalCandidates(bool allowPrevious = false) =>
            routes.NormalCandidates(routes.Open(routes.Paths(PathSafety.Normal)), allowPrevious).AsReadOnly();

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
            var paths = routes.Paths(PathSafety.Normal);
            if (Choose(paths))
                return true;
            // Relax masks only after *all* normal reachable choices fail and the wait has elapsed.
            // Choose already exhausted the normal candidate rules, including previous-hole relaxation.
            // A reachable trap alone must not prevent recovery of a legal roaming destination.
            if (blockedSeconds + .00001f < rules.RecoverySeconds)
                return false;
            foreach (PathSafety safety in new[] { PathSafety.IgnoreOtherHoles, PathSafety.IgnoreObstacles })
            {
                if (!Choose(routes.Paths(safety)))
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
                choice = routes.ExhaustedChoice(paths, Cause == ExhaustionCause.Scare);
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
                var candidates = routes.NormalChoices(paths);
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
            ReadInputs();
            // Split at state boundaries, arrivals and retry times so long frames cannot skip breath crossings.
            while (seconds > .000001f && !Surfaced)
                seconds -= Step(seconds);
        }

        /// <summary>Takes the queued inputs: scares (voice, object, obstacle) first, lures after, so in one tick a scare always beats a lure.</summary>
        void ReadInputs()
        {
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
                else if (
                    input.Kind == HuntInputKind.FlashRequested
                    || input.Kind == HuntInputKind.SensorRequested
                    || input.Kind == HuntInputKind.SensorReleaseRequested
                )
                {
                    // The round takes the light and the sensors itself (HuntRound.Take); one that still arrives is refused.
                    if (input.Kind == HuntInputKind.FlashRequested)
                        FlashInputs++;
                    LastDecision = "빛 입력은 한 판 진행기가 처리해요";
                    input.Complete(false, LastDecision);
                }
                else
                    throw new InvalidOperationException($"HuntSimulation has no rule for the input kind {input.Kind}.");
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
        }

        /// <summary>
        /// One slice of mole time, ending at the next state boundary, arrival or retry. Returns the seconds it took
        /// (none when it only changed the state).
        /// </summary>
        float Step(float seconds)
        {
            if (FreezeRemaining > 0)
            {
                float frozen = Mathf.Min(seconds, FreezeRemaining);
                Advance(frozen);
                FreezeRemaining = Mathf.Max(0, FreezeRemaining - frozen);
                return frozen;
            }
            if (State == TargetState.Startled)
            {
                float dt = Mathf.Min(seconds, pauseRemaining);
                Advance(dt);
                pauseRemaining -= dt;
                if (pauseRemaining <= .000001f)
                    FinishStartle();
                return dt;
            }
            if (State == TargetState.Normal && Breath <= rules.Threshold + .0000001f)
            {
                Exhaust();
                return 0;
            }
            // A lure not reached in time is given up before anything else moves (its limit is a step boundary below).
            if (LureTravelling && Elapsed >= lureUntil - .0000001f)
            {
                EndLure(RoundEventReason.Timeout);
                return 0;
            }
            // At the lure spot: stand still for the dwell time (mole time only, so a paused game pauses the stay),
            // then roam again. Breath does not drain while standing, as when waiting for a route.
            if (LureDwelling)
            {
                float dt = Mathf.Min(seconds, Mathf.Max(0, lureDwellUntil - Elapsed));
                Advance(dt);
                if (Elapsed >= lureDwellUntil - DwellTolerance)
                    EndLure(RoundEventReason.DwellDone);
                return dt;
            }
            if (!Motion.Moving)
            {
                float dt = Mathf.Min(seconds, Mathf.Max(.000001f, retryRemaining));
                if (LureTravelling)
                    dt = Mathf.Min(dt, Mathf.Max(.000001f, lureUntil - Elapsed));
                Advance(dt);
                retryRemaining -= dt;
                blockedSeconds += dt;
                if (retryRemaining <= .000001f)
                {
                    retryRemaining = rules.RetrySeconds;
                    TryDestination();
                }
                return dt;
            }
            return Walk(seconds);
        }

        /// <summary>One constant-speed step along the route, with the breath it costs and what arriving brings.</summary>
        float Walk(float seconds)
        {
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
            if (State == TargetState.Normal)
            {
                Breath = Mathf.Max(0, Breath - step / rules.BreathSeconds);
                if (Breath <= rules.Threshold + .0000001f)
                {
                    Breath = rules.Threshold;
                    crossingCause = ExhaustionCause.Natural;
                    Exhaust();
                    return step;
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
                return step;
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
                    return step;
                }
                ArriveAtHole(Destination);
            }
            return step;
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
