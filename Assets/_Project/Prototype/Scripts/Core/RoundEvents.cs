using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// What happened in a round, as facts (expansion plan §2). Quests, scores and records read only this; the
    /// simulation's counters stay as they are and the verification checks that both agree. Rejections that never
    /// reach the simulation (UI block, cooldown, re-tap, inactive object, touch range) leave no event; a game-rule
    /// rejection (out of the stimulus range) does, with its reason.
    /// </summary>
    public enum RoundEventKind
    {
        ScareAccepted, ScareIgnored, LureAccepted, LureIgnored, LureExpired,
        ObstacleRegistered, RouteChanged, FlashUsed, Exhausted, Emerged, Captured, Resumed, RoundWon, RoundLost,
        // Later stages: ObstacleRemoved (1), SensorEntered (4), BiomeEntered (5).
        ObstacleRemoved, SensorEntered, BiomeEntered, SensorPlaced, SensorRemoved
    }
    /// <summary>Who caused it: the player's voice, a touched object, a registered obstacle, the light, or the game itself.</summary>
    public enum RoundEventSource { None, Voice, Object, Obstacle, Light, System }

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
        /// <summary>Short machine-readable detail: a rejection reason, "destination"/"route", "hit"/"miss", a biome id.</summary>
        public readonly string Detail;
        public RoundEvent(int sequence, string roundId, float time, RoundEventKind kind, RoundEventSource source, int installationId, Vector2 position, string detail)
        { Sequence = sequence; RoundId = roundId; Time = time; Kind = kind; Source = source; InstallationId = installationId; Position = position; Detail = detail ?? ""; }
        public override string ToString() => $"#{Sequence} {Time:F2}s {Kind} {Source}{(InstallationId >= 0 ? " id=" + InstallationId : "")}{(Detail.Length > 0 ? " " + Detail : "")}";
    }

    public sealed class RoundEventLog
    {
        public const string DistanceReason = "distance";
        readonly List<RoundEvent> events = new List<RoundEvent>();
        public string RoundId { get; }
        public IReadOnlyList<RoundEvent> Events => events;
        public int Count => events.Count;
        public RoundEventLog(string roundId = "") { RoundId = roundId ?? ""; }

        public RoundEvent Record(float time, RoundEventKind kind, RoundEventSource source = RoundEventSource.System, int installationId = -1, Vector2 position = default, string detail = null)
        {
            var e = new RoundEvent(events.Count, RoundId, time, kind, source, installationId, position, detail);
            events.Add(e); return e;
        }
        public int CountOf(RoundEventKind kind) { int n = 0; foreach (var e in events) if (e.Kind == kind) n++; return n; }
        public int CountOf(RoundEventKind kind, RoundEventSource source) { int n = 0; foreach (var e in events) if (e.Kind == kind && e.Source == source) n++; return n; }
        public bool Any(RoundEventKind kind) { foreach (var e in events) if (e.Kind == kind) return true; return false; }
        public RoundEvent? Last(RoundEventKind kind) { for (int i = events.Count - 1; i >= 0; i--) if (events[i].Kind == kind) return events[i]; return null; }
        public List<RoundEvent> Where(Func<RoundEvent, bool> predicate) { var list = new List<RoundEvent>(); foreach (var e in events) if (predicate(e)) list.Add(e); return list; }
        /// <summary>
        /// The "신중한 몰이" count (plan decision 12): voice and object stimuli that reached the simulation, whether the
        /// mole reacted or was out of range. Other rejections (surfaced, startled) and obstacle/light/sensor events are not counted.
        /// </summary>
        public int StimulusCount()
        {
            int n = 0;
            foreach (var e in events)
            {
                if (e.Source != RoundEventSource.Voice && e.Source != RoundEventSource.Object) continue;
                if (e.Kind == RoundEventKind.ScareAccepted || e.Kind == RoundEventKind.LureAccepted) n++;
                else if ((e.Kind == RoundEventKind.ScareIgnored || e.Kind == RoundEventKind.LureIgnored) && e.Detail == DistanceReason) n++;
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
            if (a.Count != b.Count) { difference = $"count {a.Count} vs {b.Count}"; return false; }
            for (int i = 0; i < a.Count; i++)
            {
                var x = a.events[i]; var y = b.events[i];
                if (x.Kind != y.Kind || x.Source != y.Source || x.InstallationId != y.InstallationId || x.Detail != y.Detail)
                { difference = $"#{i}: {x} vs {y}"; return false; }
                if (Mathf.Abs(x.Time - y.Time) > timeTolerance) { difference = $"#{i}: time {x.Time:F4} vs {y.Time:F4}"; return false; }
            }
            return true;
        }
    }
}
