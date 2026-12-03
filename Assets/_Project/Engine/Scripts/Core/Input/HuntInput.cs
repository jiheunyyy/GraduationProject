using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Stomp = the player's own scare (voice; "Stomp" is the historical name), measured from the player.
    /// ScareAt / LureAt = a touched object's stimulus, measured from the object (stage 4).
    /// </summary>
    /// <summary>ObstacleReleaseRequested = the player unregistered an obstacle by id (stage 1); no scare, no forced re-choice.</summary>
    /// <summary>SensorRequested / SensorReleaseRequested = a detection sensor placed or removed (stage 4); never a stimulus.</summary>
    public enum HuntInputKind
    {
        Stomp,
        ObstacleRequested,
        FlashRequested,
        ScareAt,
        LureAt,
        ObstacleReleaseRequested,
        SensorRequested,
        SensorReleaseRequested,
    }

    public enum HuntInputSource
    {
        Desktop,
        PhoneButton,
        Voice,
        Depth,
        TouchCorrection,
        Object,
    }

    public readonly struct PlayerPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool Tracked;
        public readonly Matrix4x4 Projection;
        public Vector2 Ground => new Vector2(Position.x, Position.z);

        public PlayerPose(Vector3 position, Quaternion rotation, bool tracked, Matrix4x4? projection = null)
        {
            Position = position;
            Rotation = rotation;
            Tracked = tracked;
            Projection = projection ?? Matrix4x4.Perspective(60, 16f / 9, .01f, 100);
        }
    }

    public readonly struct HuntInput
    {
        internal readonly InputResponse Response;
        public long RequestId => Response?.Id ?? 0;

        internal HuntInput WithResponse(InputResponse response) =>
            new HuntInput(
                Kind,
                Source,
                GroundPosition,
                Player,
                Timestamp,
                Radius,
                Duration,
                InstallationId,
                LureDwell,
                response
            );

        internal void Complete(
            bool accepted,
            string message,
            InputReason reason = InputReason.None,
            int number = 0
        ) =>
            Response?.Complete(
                new HuntInputResult(
                    this,
                    accepted ? InputOutcome.Accepted : InputOutcome.Rejected,
                    message,
                    reason,
                    number
                )
            );

        internal void Cancel(string reason) =>
            Response?.Complete(new HuntInputResult(this, InputOutcome.Cancelled, reason, InputReason.Cancelled));

        public readonly HuntInputKind Kind;
        public readonly HuntInputSource Source;
        public readonly Vector2 GroundPosition;
        public readonly PlayerPose Player;
        public readonly double Timestamp;

        /// <summary>Effect radius of an object stimulus (m); 0 for the other kinds.</summary>
        public readonly float Radius;

        /// <summary>How long a lure keeps steering the mole (s); 0 for the other kinds.</summary>
        public readonly float Duration;

        /// <summary>The installation an ObstacleReleaseRequested names; -1 for the other kinds.</summary>
        public readonly int InstallationId;

        /// <summary>How long a lured mole stays at the lure spot once it gets there (s); the default when a sender does not say.</summary>
        public const float DefaultLureDwellSeconds = 3f;

        /// <summary>How long a lured mole stays at the object before roaming again (s); DefaultLureDwellSeconds unless given.</summary>
        public readonly float LureDwell;

        public HuntInput(
            HuntInputKind kind,
            HuntInputSource source,
            Vector2 groundPosition,
            PlayerPose player,
            double timestamp
        )
            : this(kind, source, groundPosition, player, timestamp, 0, 0, -1) { }

        public HuntInput(
            HuntInputKind kind,
            HuntInputSource source,
            Vector2 groundPosition,
            PlayerPose player,
            double timestamp,
            float radius,
            float duration
        )
            : this(kind, source, groundPosition, player, timestamp, radius, duration, -1) { }

        public HuntInput(
            HuntInputKind kind,
            HuntInputSource source,
            Vector2 groundPosition,
            PlayerPose player,
            double timestamp,
            float radius,
            float duration,
            int installationId,
            float lureDwell = DefaultLureDwellSeconds
        )
            : this(kind, source, groundPosition, player, timestamp, radius, duration, installationId, lureDwell, null)
        { }

        HuntInput(
            HuntInputKind kind,
            HuntInputSource source,
            Vector2 groundPosition,
            PlayerPose player,
            double timestamp,
            float radius,
            float duration,
            int installationId,
            float lureDwell,
            InputResponse response
        )
        {
            Response = response;
            Kind = kind;
            Source = source;
            GroundPosition = groundPosition;
            Player = player;
            Timestamp = timestamp;
            Radius = radius;
            Duration = duration;
            InstallationId = installationId;
            LureDwell = lureDwell;
        }

        public static HuntInput Release(
            HuntInputSource source,
            int installationId,
            PlayerPose player,
            double timestamp
        ) =>
            new HuntInput(
                HuntInputKind.ObstacleReleaseRequested,
                source,
                player.Ground,
                player,
                timestamp,
                0,
                0,
                installationId
            );

        public static HuntInput ReleaseSensor(
            HuntInputSource source,
            int installationId,
            PlayerPose player,
            double timestamp
        ) =>
            new HuntInput(
                HuntInputKind.SensorReleaseRequested,
                source,
                player.Ground,
                player,
                timestamp,
                0,
                0,
                installationId
            );
    }

    public interface IHuntInputSink
    {
        void Submit(HuntInput input);
    }

    /// <summary>One ordered input boundary for keyboard, touch and future sensor adapters.</summary>
    public sealed class HuntInputQueue : IHuntInputSink
    {
        readonly Queue<HuntInput> pending = new Queue<HuntInput>();
        public int Count => pending.Count;

        public void Submit(HuntInput input) => pending.Enqueue(input);

        public long SubmitTracked(HuntInput input, Action<HuntInputResult> completed)
        {
            var response = new InputResponse(completed);
            pending.Enqueue(input.WithResponse(response));
            return response.Id;
        }

        public bool TryRead(out HuntInput input)
        {
            if (pending.Count == 0)
            {
                input = default;
                return false;
            }
            input = pending.Dequeue();
            return true;
        }

        public bool Cancel(long requestId, string reason)
        {
            if (requestId == 0)
                return false;
            HuntInput? cancelled = null;
            int count = pending.Count;
            for (int i = 0; i < count; i++)
            {
                var input = pending.Dequeue();
                if (input.RequestId == requestId)
                    cancelled = input;
                else
                    pending.Enqueue(input);
            }
            if (!cancelled.HasValue)
                return false;
            cancelled.Value.Cancel(reason);
            return true;
        }

        public void Clear(string reason = "입력 취소")
        {
            // Detach first: a completion callback may enqueue new work.
            var discarded = pending.ToArray();
            pending.Clear();
            foreach (var input in discarded)
                input.Cancel(reason);
        }
    }
}
