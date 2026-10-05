using System;
using UnityEngine;

namespace MoleHunt.TrackA
{
    /// <summary>Scene-independent rules. Feed AR-derived hole coordinates here during integration.</summary>
    public sealed class MoleSimulation
    {
        readonly Vector3[] holes;
        readonly System.Random random;
        readonly float speed;
        readonly float dwell;
        float wait;
        public Vector3 Position { get; private set; }
        public int CurrentHole { get; private set; }
        public int Destination { get; private set; }
        public int TrapHole { get; private set; } = -1;
        public float TrapRemaining { get; private set; }
        public int Captures { get; private set; }
        public bool Moving { get; private set; }
        public int Arrivals { get; private set; }

        public MoleSimulation(Vector3[] positions, int seed, float metresPerSecond = 0.65f, float dwellSeconds = 2)
        {
            if (positions == null || positions.Length < 2) throw new ArgumentException("At least two holes are required.");
            if (metresPerSecond <= 0 || dwellSeconds < 0) throw new ArgumentOutOfRangeException();
            holes = (Vector3[])positions.Clone();
            random = new System.Random(seed);
            speed = metresPerSecond;
            dwell = dwellSeconds;
            Reset();
        }

        public void Reset()
        {
            Captures = Arrivals = 0;
            TrapHole = -1;
            TrapRemaining = 0;
            CurrentHole = Destination = 0;
            Position = holes[0];
            Moving = false;
            wait = dwell;
        }

        public void PlaceTrap(int index, float lifetime = 12)
        {
            if (index < 0 || index >= holes.Length || lifetime <= 0) throw new ArgumentOutOfRangeException();
            TrapHole = index;
            TrapRemaining = lifetime;
            // A trap catches on arrival, not when placed on an already occupied hole.
        }

        public void Tick(float dt)
        {
            if (dt <= 0) return;
            // Bounded substeps preserve arrival/expiry ordering even after a slow frame.
            while (dt > 0)
            {
                float step = Mathf.Min(dt, 0.025f);
                Step(step);
                dt -= step;
            }
        }

        void Step(float dt)
        {
            if (TrapHole >= 0)
            {
                TrapRemaining = Mathf.Max(0, TrapRemaining - dt);
                if (TrapRemaining <= 0) TrapHole = -1;
            }
            if (!Moving)
            {
                wait -= dt;
                if (wait > 0) return;
                // Ring neighbours make routes learnable while retaining a prediction choice.
                Destination = (CurrentHole + (random.Next(2) == 0 ? 1 : holes.Length - 1)) % holes.Length;
                Moving = true;
            }
            Position = Vector3.MoveTowards(Position, holes[Destination], speed * dt);
            if ((Position - holes[Destination]).sqrMagnitude > 0.000001f) return;
            CurrentHole = Destination;
            Arrivals++;
            Moving = false;
            wait = dwell;
            if (TrapHole != CurrentHole) return;
            Captures++;
            TrapHole = -1;
            TrapRemaining = 0;
            wait = dwell + 1.5f;
        }
    }
}
