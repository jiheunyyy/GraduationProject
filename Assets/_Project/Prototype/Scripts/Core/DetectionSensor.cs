using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public struct SensorRules
    {
        public int Limit; public float EnterRadius, ExitRadius, MinimumSpacing;
        public static SensorRules Default => new SensorRules { Limit = 2, EnterRadius = .5f, ExitRadius = .7f, MinimumSpacing = .3f };
    }

    /// <summary>
    /// A player-placed detection sensor (expansion plan decision 10). It never touches the mole's world: it only
    /// watches the segments the simulation actually moved along and says when the mole came in from outside.
    /// Enter and exit radii differ (hysteresis) so a mole lingering on the edge does not ring it repeatedly, and a
    /// sensor placed over a mole that is already inside starts "inside" without an event.
    /// </summary>
    public sealed class DetectionSensor
    {
        public readonly int Id; public readonly Vector2 Position; public readonly float EnterRadius, ExitRadius;
        public bool Inside { get; private set; }
        public int Detections { get; private set; }
        public float LastDetectionTime { get; private set; } = float.NegativeInfinity;
        public DetectionSensor(int id, Vector2 position, float enterRadius, float exitRadius, Vector2 molePosition)
        {
            Id = id; Position = position; EnterRadius = enterRadius; ExitRadius = Mathf.Max(enterRadius, exitRadius);
            Inside = Vector2.Distance(molePosition, position) <= EnterRadius;
        }
        /// <summary>One movement segment. True when the mole entered from outside during it (even if it left again before the end).</summary>
        public bool Observe(Vector2 from, Vector2 to, float time)
        {
            bool entered = false;
            if (!Inside && HuntNavigation.DistanceToSegment(Position, from, to) <= EnterRadius) { Inside = true; entered = true; Detections++; LastDetectionTime = time; }
            if (Inside && Vector2.Distance(to, Position) > ExitRadius) Inside = false;
            return entered;
        }
        /// <summary>After a pause or a tracking gap: adopt the mole's current side without an event.</summary>
        public void Sync(Vector2 molePosition) { Inside = Vector2.Distance(molePosition, Position) <= EnterRadius; }
    }

    /// <summary>The round's sensors (at most Limit), independent of the obstacle list and of the navigation.</summary>
    public sealed class SensorField
    {
        readonly List<DetectionSensor> sensors = new List<DetectionSensor>();
        public readonly SensorRules Rules;
        public IReadOnlyList<DetectionSensor> Sensors => sensors;
        public int Count => sensors.Count;
        public int Placed { get; private set; }
        public int Detections { get; private set; }
        public const int FirstId = 100;   // keeps sensor ids apart from obstacle ids in the event log
        int nextId = FirstId;
        public SensorField(SensorRules rules) { Rules = rules; }
        public string PlacementIssue(Vector2 point, FloorGrid grid)
        {
            if (!HuntNavigation.Finite(point) || grid != null && !grid.IsWalkable(point)) return "센서 설치 불가 · 게임판 밖";
            if (sensors.Count >= Rules.Limit) return $"센서 설치 불가 · 동시 {Rules.Limit}개까지";
            foreach (var s in sensors) if (Vector2.Distance(s.Position, point) < Rules.MinimumSpacing) return "이미 센서가 있는 자리";
            return null;
        }
        public DetectionSensor Add(Vector2 point, Vector2 molePosition)
        {
            var sensor = new DetectionSensor(nextId++, point, Rules.EnterRadius, Rules.ExitRadius, molePosition);
            sensors.Add(sensor); Placed++; return sensor;
        }
        public DetectionSensor Find(int id) { foreach (var s in sensors) if (s.Id == id) return s; return null; }
        public bool Remove(int id) { var s = Find(id); if (s == null) return false; sensors.Remove(s); return true; }
        public void Clear() { sensors.Clear(); }
        /// <summary>Feeds every segment to every sensor; entered sensors are recorded as SensorEntered events (never as stimuli).</summary>
        public int Observe(IReadOnlyList<(Vector2 from, Vector2 to)> segments, float time, RoundEventLog events)
        {
            int entered = 0;
            foreach (var sensor in sensors)
                foreach (var (from, to) in segments)
                    if (sensor.Observe(from, to, time)) { entered++; Detections++; events?.Record(time, RoundEventKind.SensorEntered, RoundEventSource.System, sensor.Id, sensor.Position); }
            return entered;
        }
        public void Sync(Vector2 molePosition) { foreach (var s in sensors) s.Sync(molePosition); }
    }
}
