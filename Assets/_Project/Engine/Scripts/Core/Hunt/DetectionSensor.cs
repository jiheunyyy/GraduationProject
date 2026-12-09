using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    public struct SensorRules
    {
        public int Limit;
        public float EnterRadius,
            ExitRadius,
            MinimumSpacing;
        public static SensorRules Default =>
            new SensorRules
            {
                Limit = 2,
                EnterRadius = .35f,
                ExitRadius = .45f,
                MinimumSpacing = .3f,
            };
    }

    /// <summary>
    /// A player-placed detection sensor (expansion plan decision 10). It never touches the mole's world: it only
    /// watches the segments the simulation actually moved along and says when the mole came in from outside.
    /// Enter and exit radii differ (hysteresis) so a mole lingering on the edge does not ring it repeatedly, and a
    /// sensor starts with its current occupancy; the round reports initial presence once when installing.
    /// </summary>
    public sealed class DetectionSensor
    {
        public readonly int Id;
        public readonly Vector2 Position;
        public readonly float EnterRadius,
            ExitRadius;
        public int DisplayNumber => Id - SensorField.FirstId + 1;
        public bool Inside { get; private set; }
        public int Detections { get; private set; }
        public float LastDetectionTime { get; private set; } = float.NegativeInfinity;

        public DetectionSensor(int id, Vector2 position, float enterRadius, float exitRadius, Vector2 molePosition)
        {
            Id = id;
            Position = position;
            EnterRadius = enterRadius;
            ExitRadius = Mathf.Max(enterRadius, exitRadius);
            Inside = Vector2.Distance(molePosition, position) <= EnterRadius;
        }

        /// <summary>One movement segment. True when the mole entered from outside during it (even if it left again before the end); entryTime is exact.</summary>
        public bool Observe(MoveSegment segment, out float entryTime)
        {
            bool entered = false;
            entryTime = segment.Start;
            if (!Inside && EntryParameter(segment, out float t))
            {
                Inside = true;
                entered = true;
                Detections++;
                entryTime = segment.TimeAt(t);
                LastDetectionTime = entryTime;
            }
            if (Inside && Vector2.Distance(segment.To, Position) > ExitRadius)
                Inside = false;
            return entered;
        }

        /// <summary>Convenience for tests: a segment that takes no time.</summary>
        public bool Observe(Vector2 from, Vector2 to, float time) =>
            Observe(new MoveSegment(from, to, time, time), out _);

        /// <summary>The first parameter t∈[0,1] along the segment at which the enter circle is touched; false when it never is.</summary>
        bool EntryParameter(MoveSegment s, out float t)
        {
            t = 0;
            Vector2 d = s.To - s.From,
                f = s.From - Position;
            float r = EnterRadius;
            if (f.sqrMagnitude <= r * r)
                return true; // already within the circle at the start
            float a = Vector2.Dot(d, d);
            if (a < 1e-12f)
                return false;
            float b = 2 * Vector2.Dot(f, d),
                c = Vector2.Dot(f, f) - r * r,
                disc = b * b - 4 * a * c;
            if (disc < 0)
                return false;
            float root = Mathf.Sqrt(disc);
            float t0 = (-b - root) / (2 * a);
            if (t0 >= 0 && t0 <= 1)
            {
                t = t0;
                return true;
            }
            return false;
        }

        /// <summary>
        /// After a pause or a tracking gap: adopt the mole's current side without an event. Inside the enter radius it is
        /// inside, outside the exit radius it is outside; between the two the previous state stands, so a mole that was
        /// detected and is lingering on the edge does not ring again when it drifts back in.
        /// </summary>
        internal void ArmInitialPresence()
        {
            Inside = false;
        }

        public void Sync(Vector2 molePosition)
        {
            float distance = Vector2.Distance(molePosition, Position);
            if (distance <= EnterRadius)
                Inside = true;
            else if (distance > ExitRadius)
                Inside = false;
        }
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
        public const int FirstId = 100; // keeps sensor ids apart from obstacle ids in the event log
        int nextId = FirstId;

        public SensorField(SensorRules rules)
        {
            Rules = rules;
        }

        /// <summary>Why a spot cannot take a sensor, or None when it can.</summary>
        public InputReason PlacementReason(Vector2 point, FloorGrid grid)
        {
            if (!HuntNavigation.Finite(point) || grid != null && !grid.IsWalkable(point))
                return InputReason.SensorOutsideBoard;
            if (sensors.Count >= Rules.Limit)
                return InputReason.SensorLimit;
            foreach (var s in sensors)
                if (Vector2.Distance(s.Position, point) < Rules.MinimumSpacing)
                    return InputReason.SensorOccupied;
            return InputReason.None;
        }

        /// <summary>The trace line for PlacementReason, or null when the spot can take a sensor.</summary>
        public string PlacementIssue(Vector2 point, FloorGrid grid) =>
            PlacementReason(point, grid) switch
            {
                InputReason.SensorOutsideBoard => "센서 설치 불가 · 게임판 밖",
                InputReason.SensorLimit => $"센서 설치 불가 · 동시 {Rules.Limit}개까지",
                InputReason.SensorOccupied => "이미 센서가 있는 자리",
                _ => null,
            };

        public DetectionSensor Add(Vector2 point, Vector2 molePosition)
        {
            var sensor = new DetectionSensor(nextId++, point, Rules.EnterRadius, Rules.ExitRadius, molePosition);
            sensors.Add(sensor);
            Placed++;
            return sensor;
        }

        public void DetectInitialPresence(DetectionSensor sensor, float time, RoundEventLog events)
        {
            if (!sensor.Inside || sensor.Detections != 0)
                return;
            // Reuse the entry calculation so count, timestamp, sound and quest events stay consistent.
            sensor.ArmInitialPresence();
            if (sensor.Observe(new MoveSegment(sensor.Position, sensor.Position, time, time), out float entered))
            {
                Detections++;
                events?.Record(
                    entered,
                    RoundEventKind.SensorEntered,
                    RoundEventSource.System,
                    sensor.Id,
                    sensor.Position
                );
            }
        }

        public DetectionSensor Find(int id)
        {
            foreach (var s in sensors)
                if (s.Id == id)
                    return s;
            return null;
        }

        public bool Remove(int id)
        {
            var s = Find(id);
            if (s == null)
                return false;
            sensors.Remove(s);
            return true;
        }

        public void Clear()
        {
            sensors.Clear();
        }

        /// <summary>Feeds every segment, in order, to every sensor; entries are recorded in the order they happened, at their exact time (never as stimuli).</summary>
        public int Observe(IReadOnlyList<MoveSegment> segments, RoundEventLog events)
        {
            int entered = 0;
            var batch = new List<(float time, DetectionSensor sensor)>();
            foreach (var segment in segments)
            {
                batch.Clear();
                foreach (var sensor in sensors)
                    if (sensor.Observe(segment, out float time))
                        batch.Add((time, sensor));
                batch.Sort((x, y) => x.time != y.time ? x.time.CompareTo(y.time) : x.sensor.Id.CompareTo(y.sensor.Id));
                foreach (var (time, sensor) in batch)
                {
                    entered++;
                    Detections++;
                    events?.Record(
                        time,
                        RoundEventKind.SensorEntered,
                        RoundEventSource.System,
                        sensor.Id,
                        sensor.Position
                    );
                }
            }
            return entered;
        }

        public void Sync(Vector2 molePosition)
        {
            foreach (var s in sensors)
                s.Sync(molePosition);
        }
    }
}
