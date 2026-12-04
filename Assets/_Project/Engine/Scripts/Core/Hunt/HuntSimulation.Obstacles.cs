using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>The player's obstacles: where one may stand, and what the mole does when one appears on its way.</summary>
    public sealed partial class HuntSimulation
    {
        public string ObstacleFeedback { get; private set; }

        /// <summary>What the last obstacle request came to, for the screen to word (ObstacleFeedback is its trace).</summary>
        public InputReason LastObstacleReason { get; private set; }
        public string ObstacleDecision { get; private set; }
        public int ObstacleDecisions { get; private set; }
        public bool LastObstacleAccepted { get; private set; }
        public Vector2 LastObstaclePoint { get; private set; }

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
    }
}
