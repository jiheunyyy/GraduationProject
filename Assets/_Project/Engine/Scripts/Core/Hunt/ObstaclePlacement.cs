using UnityEngine;

namespace ArHunt.Core
{
    public enum ObstacleIssue
    {
        None,
        OutsideBoard,
        LimitReached,
        NearHole,
        AlreadyRegistered,
        Isolating,
    }

    /// <summary>
    /// Whether a spot can take one of the player's obstacles, and how a refusal reads. A judgement only: it looks at
    /// the field and the mole and changes neither, so a preview and the registration itself give the same answer.
    /// </summary>
    internal static class ObstaclePlacement
    {
        /// <summary>
        /// Why <paramref name="point"/> cannot take an obstacle, or None. An obstacle may not leave a hole, or the
        /// mole where it stands, without a way to every hole.
        /// </summary>
        public static ObstacleIssue IssueAt(
            Vector2 point,
            HuntNavigation navigation,
            HuntRules rules,
            Vector2 mole,
            bool surfaced
        )
        {
            if (surfaced || !HuntNavigation.Finite(point) || !navigation.Grid.IsWalkable(point))
                return ObstacleIssue.OutsideBoard;
            if (navigation.Obstacles.Count >= rules.ObstacleLimit)
                return ObstacleIssue.LimitReached;
            foreach (var hole in navigation.Holes)
                if (Vector2.Distance(hole, point) < rules.HolePlacementExclusionRadius)
                    return ObstacleIssue.NearHole;
            foreach (var obstacle in navigation.Obstacles)
                if (Vector2.Distance(obstacle, point) < rules.ObstacleRadius)
                    return ObstacleIssue.AlreadyRegistered;
            var candidate = navigation.WithCandidate(point);
            bool valid = false;
            for (int h = 0; h < candidate.Holes.Count; h++)
                if (candidate.Find(mole, h) != null)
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

        public static InputReason Reason(ObstacleIssue issue) =>
            issue switch
            {
                ObstacleIssue.OutsideBoard => InputReason.ObstacleOutsideBoard,
                ObstacleIssue.LimitReached => InputReason.ObstacleLimit,
                ObstacleIssue.NearHole => InputReason.ObstacleNearHole,
                ObstacleIssue.AlreadyRegistered => InputReason.ObstacleOccupied,
                ObstacleIssue.Isolating => InputReason.ObstacleIsolating,
                _ => InputReason.None,
            };

        /// <summary>The trace line of a refusal; null when the spot is free.</summary>
        public static string Text(ObstacleIssue issue) =>
            issue switch
            {
                ObstacleIssue.OutsideBoard => "물건 등록 불가 · 게임판 밖",
                ObstacleIssue.LimitReached => "물건 등록 불가 · 개수 제한",
                ObstacleIssue.NearHole => "물건 등록 불가 · 굴과 너무 가까움",
                ObstacleIssue.AlreadyRegistered => "이미 등록된 물건",
                ObstacleIssue.Isolating => "물건 등록 불가 · 굴 또는 몰이 대상이 고립되는 위치",
                _ => null,
            };
    }
}
