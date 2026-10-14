using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public enum MoleState { Normal, Startled, Exhausted }
    public enum ExhaustionCause { None, Natural, Scare }

    public sealed class HuntSimulation
    {
        readonly HuntRules rules;
        readonly PrototypeInputQueue inputs;
        readonly System.Random random;
        readonly List<string> recoveryLog = new List<string>();
        float pauseRemaining, retryRemaining, blockedSeconds;
        ExhaustionCause crossingCause;
        HuntPath escape;
        public HuntNavigation Navigation { get; }
        public RouteMotion Motion { get; }
        public PlayerPose Player { get; set; }
        public MoleState State { get; private set; }
        public ExhaustionCause Cause { get; private set; }
        public float Breath { get; private set; } = 1;
        public float Elapsed { get; private set; }
        public int CurrentHole { get; private set; }
        public int PreviousHole { get; private set; } = -1;
        public int Destination { get; private set; } = -1;
        public int TrapHole { get; }
        public bool Surfaced { get; private set; }
        public bool Moving => !Surfaced && State != MoleState.Startled && Motion.Moving;
        public float Speed => rules.Speed * (State == MoleState.Exhausted ? rules.ExhaustedMultiplier : 1);
        public float PauseRemaining => pauseRemaining;
        public int RecoveryCount { get; private set; }
        public IReadOnlyList<string> RecoveryLog => recoveryLog.AsReadOnly();
        public PathSafety ActiveSafety { get; private set; }
        public string LastDecision { get; private set; } = "평소 목적지 선택";
        public string ObstacleFeedback { get; private set; }
        public string ObstacleDecision { get; private set; }
        public int ObstacleDecisions { get; private set; }
        public Vector2 LastObstaclePoint { get; private set; }
        public int InputCount { get; private set; }
        public int StompInputs { get; private set; }
        public int ObstacleInputs { get; private set; }
        public int FlashInputs { get; private set; }
        public int ScareCount { get; private set; }
        public PrototypeInput LastInput { get; private set; }

        public HuntSimulation(HuntNavigation navigation, HuntRules rules, PrototypeInputQueue inputs,
            int startHole = 0, int seed = 1)
        {
            rules.Validate();
            if (navigation.Holes.Count < 2 || startHole < 0 || startHole >= navigation.Holes.Count)
                throw new ArgumentException("At least two holes and a valid starting hole are required.");
            this.rules = rules; this.inputs = inputs; Navigation = navigation; random = new System.Random(seed);
            CurrentHole = startHole; Motion = new RouteMotion(navigation.Holes[startHole]);
            TrapHole = FarthestHole(navigation, startHole);
            if (TrapHole < 0) throw new ArgumentException("No connected trap hole.");
            TryDestination();
        }

        public static int FarthestHole(HuntNavigation navigation, int start)
        {
            int best = -1; float distance = -1;
            for (int i = 0; i < navigation.Holes.Count; i++)
            {
                if (i == start) continue;
                var path = navigation.Find(navigation.Holes[start], i);
                if (path != null && path.Length > distance + .00001f) { best = i; distance = path.Length; }
            }
            return best;
        }

        List<HuntPath> Paths(PathSafety safety)
        {
            var result = new List<HuntPath>();
            for (int i = 0; i < Navigation.Holes.Count; i++)
            {
                var p = Navigation.Find(Motion.Position, i, safety);
                if (p != null) result.Add(p);
            }
            return result;
        }
        List<HuntPath> NormalCandidates(List<HuntPath> paths, bool allowPrevious)
        {
            var sorted = paths.FindAll(p => p.Hole != TrapHole && p.Hole != CurrentHole
                && (allowPrevious || p.Hole != PreviousHole) && p.Length > .00001f);
            sorted.Sort((a, b) => {
                int d = Vector2.Distance(Motion.Position, Navigation.Holes[a.Hole]).CompareTo(
                    Vector2.Distance(Motion.Position, Navigation.Holes[b.Hole]));
                return d != 0 ? d : a.Hole.CompareTo(b.Hole);
            });
            // Near-to-far suppression: retain only the nearer hole inside each overlapping cone.
            var result = new List<HuntPath>();
            foreach (var path in sorted)
            {
                Vector2 direction = Navigation.Holes[path.Hole] - Motion.Position;
                if (!result.Exists(p => Vector2.Angle(direction, Navigation.Holes[p.Hole] - Motion.Position) <= rules.DirectionOverlap))
                    result.Add(path);
            }
            return result;
        }
        HuntPath Nearest(List<HuntPath> paths, bool includeTrap)
        {
            HuntPath best = null;
            foreach (var p in paths)
                if ((includeTrap || p.Hole != TrapHole) && (best == null || p.Length < best.Length - .00001f
                    || Mathf.Abs(p.Length - best.Length) <= .00001f && p.Hole < best.Hole)) best = p;
            return best;
        }
        public HuntPath PreviewExhausted(bool fromScare) => Nearest(Paths(PathSafety.Normal), fromScare);
        public HuntPath PreviewScare(Vector2 soundPosition) => SelectEscape(Paths(PathSafety.Normal), soundPosition);
        public IReadOnlyList<HuntPath> DebugPaths() => Paths(PathSafety.Normal).AsReadOnly();
        public IReadOnlyList<HuntPath> PreviewNormalCandidates(bool allowPrevious = false) => NormalCandidates(Paths(PathSafety.Normal), allowPrevious).AsReadOnly();
        HuntPath SelectEscape(List<HuntPath> paths, Vector2 soundPosition)
        {
            Vector2 away = (Motion.Position - soundPosition).normalized;
            // Prefer a longer escape away from the player, with short paths as a fallback.
            var longer = paths.FindAll(p => p.Length >= rules.MinimumEscapeDistance && p.Length > .00001f
                && Vector2.Angle(away, p.FirstDirection(rules.EscapeSampleLength)) <= 90);
            if (rules.MinimumEscapeDistance > 0 && longer.Count > 0) paths = longer;
            HuntPath best = null; float bestAngle = 180;
            foreach (var p in paths)
                if (p.Length >= .00001f) bestAngle = Mathf.Min(bestAngle, Vector2.Angle(away, p.FirstDirection(rules.EscapeSampleLength)));
            foreach (var p in paths)
            {
                if (p.Length < .00001f) continue;
                float angle = Vector2.Angle(away, p.FirstDirection(rules.EscapeSampleLength));
                if (angle > bestAngle + rules.EscapeTieDegrees + .00001f) continue;
                if (best == null || p.Length < best.Length - .00001f
                    || Mathf.Abs(p.Length - best.Length) <= .00001f && p.Hole < best.Hole) best = p;
            }
            return best;
        }

        void Follow(HuntPath path)
        {
            Destination = path.Hole; ActiveSafety = path.Safety;
            Motion.Follow(path.Points); blockedSeconds = 0; retryRemaining = rules.RetrySeconds;
        }
        void Stop() { Motion.Follow(Array.Empty<Vector2>()); Destination = -1; }
        bool TryDestination()
        {
            var paths = Paths(PathSafety.Normal);
            if (Choose(paths)) return true;
            // Relax masks only after *all* normal reachable choices fail and the wait has elapsed.
            // Choose already exhausted the normal candidate rules, including previous-hole relaxation.
            // A reachable trap alone must not prevent recovery of a legal roaming destination.
            if (blockedSeconds + .00001f < rules.RecoverySeconds) return false;
            foreach (PathSafety safety in new[] { PathSafety.IgnoreOtherHoles, PathSafety.IgnoreObstacles })
            {
                if (!Choose(Paths(safety))) continue;
                RecoveryCount++;
                string reason = State == MoleState.Exhausted ? "숨 찬 상태: 도달 가능한 굴 없음" : "평소: 도달 가능한 다른 굴 없음";
                string entry = $"{Elapsed:F1}s · {reason} → {safety}";
                recoveryLog.Add(entry); LastDecision = entry;
                return true;
            }
            LastDecision = "이동 범위 연결 없음: 범위 안에서 대기·재탐색";
            return false;
        }
        bool Choose(List<HuntPath> paths)
        {
            HuntPath choice;
            if (State == MoleState.Exhausted) choice = Nearest(paths, Cause == ExhaustionCause.Scare);
            else
            {
                var candidates = NormalCandidates(paths, false);
                if (candidates.Count == 0) candidates = NormalCandidates(paths, true);
                choice = candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
            }
            if (choice == null) return false;
            Follow(choice); return true;
        }
        void Exhaust()
        {
            State = MoleState.Exhausted;
            Cause = crossingCause == ExhaustionCause.None ? ExhaustionCause.Natural : crossingCause;
            escape = null; Stop(); blockedSeconds = 0;
            LastDecision = Cause == ExhaustionCause.Scare ? "놀람으로 숨 참: 가장 가까운 굴 재선택" : "자연 감소로 숨 참: 덫 제외";
            TryDestination();
        }
        void Scare(Vector2 sound)
        {
            if (Surfaced || State != MoleState.Normal || Vector2.Distance(sound, Motion.Position) > rules.StompRange) return;
            escape = PreviewScare(sound); Stop();
            float previous = Breath; Breath = Mathf.Max(0, Breath - rules.ScareLoss);
            if (previous > rules.Threshold && Breath <= rules.Threshold) crossingCause = ExhaustionCause.Scare;
            State = MoleState.Startled; ScareCount++; pauseRemaining = rules.PauseSeconds;
            Destination = escape?.Hole ?? -1;
            LastDecision = escape == null ? "놀람: 도망갈 굴 없음 · 정지 후 평소 복귀" : $"놀람 순간 도망 굴 {escape.Hole + 1} 결정";
        }

        // Player-facing wording never names the mole, its route or a hole number; LastDecision stays debug-only.
        bool RejectObstacle(string decision, string feedback)
        { LastDecision = ObstacleDecision = decision; ObstacleFeedback = feedback; return false; }
        public bool RegisterObstacle(Vector2 point)
        {
            ObstacleDecisions++; LastObstaclePoint = point;
            if (Surfaced || !HuntNavigation.Finite(point) || !Navigation.Grid.IsWalkable(point))
                return RejectObstacle("장애물 거부: 시험 종료 또는 이동 범위 밖", "물건 등록 불가 · 게임판 밖");
            if (Navigation.Obstacles.Count >= rules.ObstacleLimit)
                return RejectObstacle("장애물 거부: 개수 제한", "물건 등록 불가 · 개수 제한");
            foreach (var hole in Navigation.Holes)
                if (Vector2.Distance(hole, point) < rules.HolePlacementExclusionRadius)
                    return RejectObstacle("장애물 거부: 굴 보호 범위와 겹침", "물건 등록 불가 · 굴과 너무 가까움");
            foreach (var obstacle in Navigation.Obstacles)
                if (Vector2.Distance(obstacle, point) < rules.ObstacleRadius)
                    return RejectObstacle("장애물 거부: 이미 등록된 물건", "이미 등록된 물건");
            Navigation.AddObstacle(point);
            // Admission never uses recovery. Preserve all directed hole connections and a route from the mole.
            bool valid = Paths(PathSafety.Normal).Count > 0;
            for (int a = 0; valid && a < Navigation.Holes.Count; a++)
            for (int b = 0; valid && b < Navigation.Holes.Count; b++)
                if (a != b && Navigation.Find(Navigation.Holes[a], b) == null) valid = false;
            if (!valid)
            {
                Navigation.UndoCandidateObstacle();
                return RejectObstacle("장애물 거부: 굴 또는 두더지 고립", "물건 등록 불가 · 이 위치에는 놓을 수 없음");
            }
            LastDecision = ObstacleDecision = "장애물 승인: 현재 위치에서 경로 재계산"; ObstacleFeedback = "물건 등록됨";
            if (State == MoleState.Startled)
            {
                // Keep the instant-of-scare destination; update only its route after topology changes.
                escape = escape == null ? null : Navigation.Find(Motion.Position, escape.Hole);
                Destination = escape?.Hole ?? -1;
            }
            else if (Destination >= 0)
            {
                var path = Navigation.Find(Motion.Position, Destination);
                if (path != null) Follow(path);
                else
                {
                    Stop(); blockedSeconds = 0;
                    // Normal chooses a new roaming target; exhausted retains its cause and nearest-hole rule.
                    TryDestination();
                }
            }
            else TryDestination();
            Scare(point); return true;
        }

        public void Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            while (inputs.TryRead(out var input))
            {
                LastInput = input; InputCount++;
                if (input.Kind == PrototypeInputKind.Stomp) { StompInputs++; if (HuntNavigation.Finite(input.GroundPosition)) Scare(input.GroundPosition); }
                else if (input.Kind == PrototypeInputKind.ObstacleRequested) { ObstacleInputs++; RegisterObstacle(input.GroundPosition); }
                else { FlashInputs++; LastDecision = "빛 입력은 한 판 진행기가 처리합니다"; }
            }
            // Split at state boundaries, arrivals and retry times so long frames cannot skip breath crossings.
            while (seconds > .000001f && !Surfaced)
            {
                if (State == MoleState.Startled)
                {
                    float dt = Mathf.Min(seconds, pauseRemaining); Advance(dt); seconds -= dt; pauseRemaining -= dt;
                    if (pauseRemaining > .000001f) continue;
                    if (Breath <= rules.Threshold) Exhaust();
                    else { State = MoleState.Normal; if (escape != null) Follow(escape); else { Stop(); TryDestination(); } escape = null; }
                    continue;
                }
                if (State == MoleState.Normal && Breath <= rules.Threshold + .0000001f) { Exhaust(); continue; }
                if (!Motion.Moving)
                {
                    float dt = Mathf.Min(seconds, Mathf.Max(.000001f, retryRemaining));
                    Advance(dt); seconds -= dt; retryRemaining -= dt; blockedSeconds += dt;
                    if (retryRemaining <= .000001f) { retryRemaining = rules.RetrySeconds; TryDestination(); }
                    continue;
                }
                float remaining = Motion.RemainingDistance;
                float step = Mathf.Min(seconds, remaining / Speed);
                if (State == MoleState.Normal) step = Mathf.Min(step, Mathf.Max(0, (Breath - rules.Threshold) * rules.BreathSeconds));
                Motion.Tick(step, Speed); Advance(step); seconds -= step;
                if (State == MoleState.Normal)
                {
                    Breath = Mathf.Max(0, Breath - step / rules.BreathSeconds);
                    if (Breath <= rules.Threshold + .0000001f)
                    { Breath = rules.Threshold; crossingCause = ExhaustionCause.Natural; Exhaust(); continue; }
                }
                else Breath = Mathf.Max(0, Breath - step / rules.BreathSeconds);
                if (Motion.RemainingDistance < .00001f)
                {
                    Motion.Tick(.0001f, Speed);
                    int arrived = Destination;
                    PreviousHole = CurrentHole; CurrentHole = arrived; Stop();
                    if (State == MoleState.Exhausted) { Surfaced = true; LastDecision = "굴 도착"; }
                    else TryDestination();
                }
            }
        }
        void Advance(float dt) { Elapsed += dt; }

        public void ResumeAfterLight(float restoredBreath)
        {
            if (!Surfaced) throw new InvalidOperationException("Light rescue requires a surfaced mole.");
            if (!(restoredBreath > rules.Threshold && restoredBreath <= 1))
                throw new ArgumentOutOfRangeException(nameof(restoredBreath));
            Surfaced = false; Breath = restoredBreath; State = MoleState.Normal;
            Cause = ExhaustionCause.None; crossingCause = ExhaustionCause.None;
            pauseRemaining = blockedSeconds = 0; escape = null; Stop();
            LastDecision = "빛 만회 성공 · 숨 회복 후 배회"; TryDestination();
        }
    }
}
