using System;
using System.Collections.Generic;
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
        readonly BurrowNavigation navigation;
        List<Vector3> path = new List<Vector3>();
        int waypoint;
        int plannedRevision;
        int avoidedDestination = -1;
        float totalWait;
        float wait;
        public Vector3 Position { get; private set; }
        public int CurrentHole { get; private set; }
        public int Destination { get; private set; }
        public int TrapHole { get; private set; } = -1;
        public float TrapRemaining { get; private set; }
        public int Captures { get; private set; }
        public bool Moving { get; private set; }
        public int Arrivals { get; private set; }
        public int ReachableHoles { get; private set; }
        public bool Blocked { get; private set; }
        public IReadOnlyList<Vector3> Path => path;
        public int Waypoint => waypoint;
        public float SurfaceProgress => Moving || Blocked || Arrivals == 0 || totalWait <= 0
            ? 0 : Mathf.Clamp01(1 - wait / totalWait);
        public float Emergence
        {
            get
            {
                if (Moving || Blocked || Arrivals == 0 || totalWait <= 0) return 0;
                float t = SurfaceProgress;
                return Mathf.SmoothStep(0, 1, Mathf.Min(t / 0.25f, (1 - t) / 0.25f));
            }
        }

        // The surface cycle is 25% rising, 50% resting, 25% descending: 1.2 / 2.4 / 1.2 seconds.
        public MoleSimulation(Vector3[] positions, int seed, float metresPerSecond = 0.5f, float dwellSeconds = 4.8f, BurrowNavigation navigation = null)
        {
            if (positions == null || positions.Length < 2) throw new ArgumentException("At least two holes are required.");
            if (metresPerSecond <= 0 || dwellSeconds < 0) throw new ArgumentOutOfRangeException();
            holes = (Vector3[])positions.Clone();
            random = new System.Random(seed);
            speed = metresPerSecond;
            dwell = dwellSeconds;
            this.navigation = navigation;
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
            Blocked = false;
            path.Clear(); waypoint = 0;
            ReachableHoles = 0;
            avoidedDestination = -1;
            plannedRevision = navigation?.Revision ?? 0;
            totalWait = wait = dwell;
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
            if (navigation != null && plannedRevision != navigation.Revision)
            {
                plannedRevision = navigation.Revision;
                if (Moving && !RemainingPathClear())
                {
                    // A new obstruction changes the target, even if a detour to it still exists.
                    avoidedDestination = Destination;
                    PlanRoute();
                }
                else if (Blocked) PlanRoute();
            }
            if (Blocked) return;
            if (!Moving)
            {
                wait -= dt;
                if (wait > 0) return;
                PlanRoute();
                if (!Moving) return;
            }
            float budget = speed * dt;
            while (waypoint < path.Count)
            {
                float distance = Vector3.Distance(Position, path[waypoint]);
                if (distance > budget) { Position = Vector3.MoveTowards(Position, path[waypoint], budget); return; }
                Position = path[waypoint++]; budget -= distance;
            }
            CurrentHole = Destination;
            avoidedDestination = -1;
            Arrivals++;
            Moving = false;
            totalWait = wait = dwell;
            if (TrapHole != CurrentHole) return;
            Captures++;
            TrapHole = -1;
            TrapRemaining = 0;
            totalWait = wait = dwell + 1.5f;
        }

        bool RemainingPathClear()
        {
            Vector3 previous = Position;
            for (int i = waypoint; i < path.Count; i++)
            {
                if (!navigation.SegmentClear(previous, path[i])) return false;
                previous = path[i];
            }
            return true;
        }

        void PlanRoute()
        {
            var destinations = new List<int>();
            var routes = new List<List<Vector3>>();
            for (int i = 0; i < holes.Length; i++)
            {
                // During redirection, returning to the departure burrow is also a valid alternative.
                if (i == avoidedDestination || (avoidedDestination < 0 && i == CurrentHole)) continue;
                var route = navigation == null ? new List<Vector3> { holes[i] } : navigation.FindPath(Position, holes[i]);
                if (route == null) continue;
                destinations.Add(i); routes.Add(route);
            }
            ReachableHoles = destinations.Count;
            if (destinations.Count == 0)
            {
                Moving = false; Blocked = true; path.Clear(); waypoint = 0;
                return;
            }
            int choice = random.Next(destinations.Count);
            Destination = destinations[choice]; path = routes[choice]; waypoint = 0;
            Moving = true; Blocked = false;
        }
    }
}
