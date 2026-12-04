using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Where the mole could go from where it stands: the routes to every hole, and which of them roaming, fleeing
    /// and tiring would take. It reads the simulation and changes nothing; the simulation decides and moves.
    /// </summary>
    internal sealed class HuntRouteChoice
    {
        readonly HuntSimulation mole;
        readonly HuntRules rules;

        /// <summary>The simulation's own random: a flight from the exact spot of a sound draws its direction from it.</summary>
        readonly System.Random random;

        public HuntRouteChoice(HuntSimulation mole, HuntRules rules, System.Random random)
        {
            this.mole = mole;
            this.rules = rules;
            this.random = random;
        }

        HuntNavigation Navigation => mole.Navigation;
        RouteMotion Motion => mole.Motion;
        PlayerPose Player => mole.Player;
        int TrapHole => mole.TrapHole;
        int CurrentHole => mole.CurrentHole;
        int PreviousHole => mole.PreviousHole;

        public List<HuntPath> Paths(PathSafety safety)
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

        public List<HuntPath> NormalCandidates(List<HuntPath> paths, bool allowPrevious)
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

        public List<HuntPath> Open(List<HuntPath> paths) => paths.FindAll(p => !Shadowed(p.Hole));

        // Each choice prefers unblocked directions and relaxes the object cones only when nothing else remains.
        public HuntPath ExhaustedChoice(List<HuntPath> paths, bool includeTrap) =>
            Nearest(Open(paths), includeTrap) ?? Nearest(paths, includeTrap);

        public HuntPath EscapeChoice(List<HuntPath> paths, Vector2 sound, bool fromPlayer = true) =>
            SelectEscape(Open(paths), sound, fromPlayer) ?? SelectEscape(paths, sound, fromPlayer);

        public List<HuntPath> NormalChoices(List<HuntPath> paths)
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

        // The player stands where the sound came from: a route that would bring the mole closer to the sound than it
        // already is runs past the player, so it counts as blocked ("standing on a route closes it").
        internal bool PassesPlayer(HuntPath path, Vector2 sound)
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
        internal Vector2 AwayFrom(Vector2 sound, bool fromPlayer)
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

        internal HuntPath SelectEscape(List<HuntPath> paths, Vector2 soundPosition, bool fromPlayer = true)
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
    }
}
