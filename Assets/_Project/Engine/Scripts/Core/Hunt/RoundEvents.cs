using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// What happened in a round, as facts (expansion plan §2). Quests, scores and records read only this; the
    /// simulation's counters stay as they are and the verification checks that both agree. Rejections that never
    /// reach the simulation (UI block, cooldown, re-tap, inactive object, touch range) leave no event; a game-rule
    /// rejection (out of the stimulus range) does, with its reason.
    /// </summary>
    public enum RoundEventKind
    {
        ScareAccepted,
        ScareIgnored,
        LureAccepted,
        LureIgnored,
        LureExpired,
        ObstacleRegistered,
        RouteChanged,
        FlashUsed,
        Exhausted,
        Emerged,
        Captured,
        Resumed,
        RoundWon,
        RoundLost,

        // Later stages: ObstacleRemoved (1), SensorEntered (4), BiomeEntered (5).
        ObstacleRemoved,
        SensorEntered,
        BiomeEntered,
        SensorPlaced,
        SensorRemoved,
    }

    /// <summary>
    /// Who caused it: the player's voice, a touched object, a registered obstacle, the light, the game itself, or an
    /// item from the bag. An item is not a stimulus: it does not count toward StimulusCount or the object quests.
    /// </summary>
    public enum RoundEventSource
    {
        None,
        Voice,
        Object,
        Obstacle,
        Light,
        System,
        Item,
    }

    public readonly struct RoundEvent
    {
        public readonly int Sequence;
        public readonly string RoundId;

        /// <summary>Simulation time (mole seconds) when it happened.</summary>
        public readonly float Time;
        public readonly RoundEventKind Kind;
        public readonly RoundEventSource Source;

        /// <summary>Installation (obstacle/sensor) index or id this event is about; -1 when none.</summary>
        public readonly int InstallationId;
        public readonly Vector2 Position;

        /// <summary>Short machine-readable detail: one of the RoundEventReason codes, or a biome id.</summary>
        public readonly string Detail;

        public RoundEvent(
            int sequence,
            string roundId,
            float time,
            RoundEventKind kind,
            RoundEventSource source,
            int installationId,
            Vector2 position,
            string detail
        )
        {
            Sequence = sequence;
            RoundId = roundId;
            Time = time;
            Kind = kind;
            Source = source;
            InstallationId = installationId;
            Position = position;
            Detail = detail ?? "";
        }

        public override string ToString() =>
            $"#{Sequence} {Time:F2}s {Kind} {Source}{(InstallationId >= 0 ? " id=" + InstallationId : "")}{(Detail.Length > 0 ? " " + Detail : "")}";
    }

    /// <summary>
    /// The codes an event's Detail carries. Whoever records a reason and whoever reads it name the same constant, so
    /// a misspelt code does not compile. They stay strings because Detail also carries biome ids and hole numbers.
    /// </summary>
    public static class RoundEventReason
    {
        // Why a scare or a lure was ignored.
        public const string Distance = "distance";
        public const string Surfaced = "surfaced";
        public const string Startled = "startled";
        public const string Exhausted = "exhausted";
        public const string NoPath = "no-path";
        public const string Invalid = "invalid";

        // Why a running lure ended.
        public const string Scared = "scared";
        public const string Replaced = "replaced";
        public const string Blocked = "blocked";
        public const string Timeout = "timeout";
        public const string DwellDone = "dwell-done";

        // What an accepted scare, a registered obstacle, the light and a placed sensor led to.
        public const string NoEscape = "no-escape";
        public const string Destination = "destination";
        public const string Route = "route";
        public const string Hit = "hit";
        public const string Miss = "miss";
        public const string Inside = "inside";
        public const string Outside = "outside";

        /// <summary>The hole an event happened at or leads to.</summary>
        public static string Hole(int hole) => "hole:" + hole;
    }

    public sealed class RoundEventLog
    {
        public const string DistanceReason = RoundEventReason.Distance;
        readonly List<RoundEvent> events = new List<RoundEvent>();
        public string RoundId { get; }
        public IReadOnlyList<RoundEvent> Events => events;
        public int Count => events.Count;

        public RoundEventLog(string roundId = "")
        {
            RoundId = roundId ?? "";
        }

        // Inside a simulation tick, events are buffered and published together in time order (review fix: the
        // simulation records exhaustion/emergence before the trackers see the segments that happened earlier).
        readonly List<RoundEvent> pending = new List<RoundEvent>();
        bool buffering;

        public void BeginTick()
        {
            buffering = true;
        }

        /// <summary>Publishes the buffered events sorted by time, then by kind priority, then by the order they were recorded. Sequence numbers are assigned here and never change afterwards.</summary>
        public void Commit()
        {
            buffering = false;
            if (pending.Count == 0)
                return;
            var sorted = new List<(RoundEvent e, int index)>();
            for (int i = 0; i < pending.Count; i++)
                sorted.Add((pending[i], i));
            sorted.Sort(
                (a, b) =>
                {
                    if (Mathf.Abs(a.e.Time - b.e.Time) > .0000001f)
                        return a.e.Time.CompareTo(b.e.Time);
                    int pa = Priority(a.e.Kind),
                        pb = Priority(b.e.Kind);
                    if (pa != pb)
                        return pa.CompareTo(pb);
                    return a.index.CompareTo(b.index);
                }
            );
            foreach (var (e, _) in sorted)
                events.Add(
                    new RoundEvent(
                        events.Count,
                        e.RoundId,
                        e.Time,
                        e.Kind,
                        e.Source,
                        e.InstallationId,
                        e.Position,
                        e.Detail
                    )
                );
            pending.Clear();
        }

        /// <summary>At the same instant: what the mole passed (sensors, biomes) comes before what it became (tired, out, caught), then everything else.</summary>
        public static int Priority(RoundEventKind kind) =>
            kind switch
            {
                RoundEventKind.SensorEntered => 0,
                RoundEventKind.BiomeEntered => 0,
                RoundEventKind.LureExpired => 1,
                RoundEventKind.Exhausted => 1,
                RoundEventKind.Emerged => 1,
                RoundEventKind.Captured => 1,
                _ => 2,
            };

        public RoundEvent Record(
            float time,
            RoundEventKind kind,
            RoundEventSource source = RoundEventSource.System,
            int installationId = -1,
            Vector2 position = default,
            string detail = null
        )
        {
            if (buffering)
            {
                var p = new RoundEvent(-1, RoundId, time, kind, source, installationId, position, detail);
                pending.Add(p);
                return p;
            }
            var e = new RoundEvent(events.Count, RoundId, time, kind, source, installationId, position, detail);
            events.Add(e);
            return e;
        }

        public int CountOf(RoundEventKind kind)
        {
            int n = 0;
            foreach (var e in events)
                if (e.Kind == kind)
                    n++;
            return n;
        }

        public int CountOf(RoundEventKind kind, RoundEventSource source)
        {
            int n = 0;
            foreach (var e in events)
                if (e.Kind == kind && e.Source == source)
                    n++;
            return n;
        }

        public bool Any(RoundEventKind kind)
        {
            foreach (var e in events)
                if (e.Kind == kind)
                    return true;
            return false;
        }

        public RoundEvent? Last(RoundEventKind kind)
        {
            for (int i = events.Count - 1; i >= 0; i--)
                if (events[i].Kind == kind)
                    return events[i];
            return null;
        }

        public List<RoundEvent> Where(Func<RoundEvent, bool> predicate)
        {
            var list = new List<RoundEvent>();
            foreach (var e in events)
                if (predicate(e))
                    list.Add(e);
            return list;
        }

        /// <summary>
        /// The "신중한 몰이" count (plan decision 12): voice and object stimuli that reached the simulation, whether the
        /// mole reacted or was out of range. Other rejections (surfaced, startled) and obstacle/light/sensor events are not counted.
        /// </summary>
        public int StimulusCount()
        {
            int n = 0;
            foreach (var e in events)
            {
                if (e.Source != RoundEventSource.Voice && e.Source != RoundEventSource.Object)
                    continue;
                if (e.Kind == RoundEventKind.ScareAccepted || e.Kind == RoundEventKind.LureAccepted)
                    n++;
                else if (
                    (e.Kind == RoundEventKind.ScareIgnored || e.Kind == RoundEventKind.LureIgnored)
                    && e.Detail == DistanceReason
                )
                    n++;
            }
            return n;
        }

        /// <summary>
        /// Same facts in the same order with the same causes (plan §2): kind, source, installation id and detail per event,
        /// and times within the tolerance. Used to prove that one long tick and many short ticks tell the same story.
        /// </summary>
        public static bool SameStory(RoundEventLog a, RoundEventLog b, float timeTolerance, out string difference)
        {
            difference = null;
            if (a.Count != b.Count)
            {
                difference = $"count {a.Count} vs {b.Count}";
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                var x = a.events[i];
                var y = b.events[i];
                if (
                    x.Kind != y.Kind
                    || x.Source != y.Source
                    || x.InstallationId != y.InstallationId
                    || x.Detail != y.Detail
                )
                {
                    difference = $"#{i}: {x} vs {y}";
                    return false;
                }
                if (Mathf.Abs(x.Time - y.Time) > timeTolerance)
                {
                    difference = $"#{i}: time {x.Time:F4} vs {y.Time:F4}";
                    return false;
                }
            }
            return true;
        }
    }
}
