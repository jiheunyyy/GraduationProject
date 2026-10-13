using System;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    /// <summary>Stage-one integration probe, not the final game. Replace this driver in stage two;
    /// keep RouteMotion, floor data and the input/output boundary.</summary>
    public sealed class FoundationSimulation
    {
        readonly PrototypeInputQueue inputs;
        readonly Vector2[] loop;
        public RouteMotion Motion { get; }
        public PlayerPose Player { get; set; }
        public PrototypeInput LastInput { get; private set; }
        public int StompInputs { get; private set; }
        public int ObstacleInputs { get; private set; }
        public int FlashInputs { get; private set; }
        public int InputCount => StompInputs + ObstacleInputs + FlashInputs;
        public float Elapsed { get; private set; }

        public FoundationSimulation(PrototypeInputQueue inputs, Vector2 halfSize)
        {
            this.inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
            if (halfSize.x <= 0 || halfSize.y <= 0) throw new ArgumentOutOfRangeException(nameof(halfSize));
            Vector2 start = new Vector2(-halfSize.x, -halfSize.y);
            loop = new[] { new Vector2(halfSize.x, -halfSize.y), halfSize, new Vector2(-halfSize.x, halfSize.y), start };
            Motion = new RouteMotion(start);
            Motion.Follow(loop);
        }

        public void Tick(float seconds, float speed)
        {
            while (inputs.TryRead(out var input))
            {
                LastInput = input;
                switch (input.Kind)
                {
                    case PrototypeInputKind.Stomp: StompInputs++; break;
                    case PrototypeInputKind.ObstacleRequested: ObstacleInputs++; break;
                    case PrototypeInputKind.FlashRequested: FlashInputs++; break;
                }
            }
            Elapsed += seconds;
            if (!Motion.Moving) Motion.Follow(loop);
            Motion.Tick(seconds, speed);
        }
    }
}
