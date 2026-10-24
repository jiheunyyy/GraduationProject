using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>
    /// Stomp = the player's own scare (voice; "Stomp" is the historical name), measured from the player.
    /// ScareAt / LureAt = a touched object's stimulus, measured from the object (stage 4).
    /// </summary>
    public enum PrototypeInputKind { Stomp, ObstacleRequested, FlashRequested, ScareAt, LureAt }
    public enum PrototypeInputSource { Desktop, PhoneButton, Voice, Depth, TouchCorrection, Object }

    public readonly struct PlayerPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool Tracked;
        public readonly Matrix4x4 Projection;
        public Vector2 Ground => new Vector2(Position.x, Position.z);
        public PlayerPose(Vector3 position, Quaternion rotation, bool tracked, Matrix4x4? projection = null)
        { Position = position; Rotation = rotation; Tracked = tracked;
            Projection = projection ?? Matrix4x4.Perspective(60, 16f / 9, .01f, 100); }
    }

    public readonly struct PrototypeInput
    {
        public readonly PrototypeInputKind Kind;
        public readonly PrototypeInputSource Source;
        public readonly Vector2 GroundPosition;
        public readonly PlayerPose Player;
        public readonly double Timestamp;
        /// <summary>Effect radius of an object stimulus (m); 0 for the other kinds.</summary>
        public readonly float Radius;
        /// <summary>How long a lure keeps steering the mole (s); 0 for the other kinds.</summary>
        public readonly float Duration;
        public PrototypeInput(PrototypeInputKind kind, PrototypeInputSource source, Vector2 groundPosition,
            PlayerPose player, double timestamp) : this(kind, source, groundPosition, player, timestamp, 0, 0) { }
        public PrototypeInput(PrototypeInputKind kind, PrototypeInputSource source, Vector2 groundPosition,
            PlayerPose player, double timestamp, float radius, float duration)
        { Kind = kind; Source = source; GroundPosition = groundPosition; Player = player; Timestamp = timestamp; Radius = radius; Duration = duration; }
    }

    public interface IPrototypeInputSink { void Submit(PrototypeInput input); }

    /// <summary>One ordered input boundary for keyboard, touch and future sensor adapters.</summary>
    public sealed class PrototypeInputQueue : IPrototypeInputSink
    {
        readonly Queue<PrototypeInput> pending = new Queue<PrototypeInput>();
        public int Count => pending.Count;
        public void Submit(PrototypeInput input) => pending.Enqueue(input);
        public bool TryRead(out PrototypeInput input)
        {
            if (pending.Count == 0) { input = default; return false; }
            input = pending.Dequeue(); return true;
        }
        public void Clear() => pending.Clear();
    }
}
