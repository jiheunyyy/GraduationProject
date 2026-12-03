using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public enum ToolMode
    {
        None,
        Menu,
        Placement,
        Release,
        Inventory,
    }

    public readonly struct ToolContext
    {
        public readonly HuntRound Round;
        public readonly PlayerPose Pose;
        public readonly Camera Camera;
        public readonly BoardFrame Frame;
        public readonly bool Available;
        public readonly float Range,
            ObstacleRadius;

        /// <summary>Where a button press of this device is said to come from.</summary>
        public readonly HuntInputSource Source;

        public ToolContext(
            HuntRound round,
            PlayerPose pose,
            Camera camera,
            BoardFrame frame,
            bool available,
            float range,
            float obstacleRadius,
            HuntInputSource source
        )
        {
            Source = source;
            Round = round;
            Pose = pose;
            Camera = camera;
            Frame = frame;
            Available = available;
            Range = range;
            ObstacleRadius = obstacleRadius;
        }
    }

    /// <summary>Owns all mutually exclusive hunt tools. Views and depth acquisition cannot own game pause.</summary>
    public sealed class ToolController
    {
        readonly Func<ToolContext> context;
        readonly HuntInputQueue inputs;
        readonly Func<Vector2, Vector2[]> measureOutline;
        readonly Action<Vector2, Vector2[]> rememberOutline;
        readonly Action<Vector2> forgetOutline;
        readonly Func<double> depthTimestamp;
        readonly Action<string> discard;
        readonly Func<UiText> text;
        readonly List<string> log = new List<string>();
        long pendingRequest;
        int generation;
        double nextPlacementCheck,
            outlineDepthTimestamp = double.NegativeInfinity;
        Vector2 outlinePoint;
        bool outlineMeasured;

        /// <summary>An item took effect in this round (round, item ID). The product decides what that costs.</summary>
        public Action<HuntRound, string> ItemUsed;
        public ToolMode Mode { get; private set; }
        public InstallationKind Installation { get; private set; } = InstallationKind.Obstacle;
        public bool Paused => Mode != ToolMode.None && context().Round?.Phase == RoundPhase.Playing;
        public bool CanDeliver => context().Available && context().Round?.Phase == RoundPhase.Playing;
        public bool RegistrationPending => pendingRequest != 0;
        public bool HasPlacementPreview { get; private set; }
        public bool PlacementValid { get; private set; }
        public Vector2 PlacementPoint { get; private set; }
        public Vector2[] PlacementOutline { get; private set; }
        public string PlacementHint { get; private set; }
        public string Feedback { get; private set; }
        public double FeedbackUntil { get; private set; }
        public string Delivery { get; private set; } = "물건은 상자 버튼으로 직접 등록해요.";
        public int Requests { get; private set; }
        public IReadOnlyList<string> Log => log;

        public ToolController(
            Func<ToolContext> context,
            HuntInputQueue inputs,
            Func<Vector2, Vector2[]> measureOutline,
            Action<Vector2, Vector2[]> rememberOutline,
            Action<Vector2> forgetOutline,
            Func<double> depthTimestamp,
            Action<string> discard,
            Func<UiText> text
        )
        {
            this.text = text;
            this.context = context;
            this.inputs = inputs;
            this.measureOutline = measureOutline;
            this.rememberOutline = rememberOutline;
            this.forgetOutline = forgetOutline;
            this.depthTimestamp = depthTimestamp;
            this.discard = discard;
        }

        public void SetMode(ToolMode mode, bool enabled)
        {
            if (!enabled)
            {
                if (Mode == mode && !RegistrationPending)
                    Close();
                return;
            }
            if (!CanDeliver || RegistrationPending)
                return;
            discard("도구 사용 시작");
            Mode = mode;
            Feedback = null;
            if (mode == ToolMode.Placement)
                RefreshPlacement(true);
        }

        public void BeginPlacement(InstallationKind kind)
        {
            if (!CanDeliver || RegistrationPending)
                return;
            Installation = kind;
            SetMode(ToolMode.Placement, true);
        }

        /// <summary>Removes a sensor by id (phone card / PC V key); handled by the round like any other input.</summary>
        public bool ReleaseSensor(int id)
        {
            var current = context();
            var sensor = current.Round?.Detection?.Find(id);
            if (sensor == null || current.Round.Phase != RoundPhase.Playing)
                return false;
            forgetOutline(sensor.Position);
            inputs.Submit(
                HuntInput.ReleaseSensor(current.Source, id, current.Pose, Time.realtimeSinceStartupAsDouble)
            );
            return true;
        }

        /// <summary>PC: the sensor nearest the player (V key).</summary>
        public bool ReleaseNearestSensor()
        {
            var current = context();
            if (current.Round?.Detection == null)
                return false;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            foreach (var s in current.Round.Detection.Sensors)
            {
                float d = Vector2.Distance(s.Position, current.Pose.Ground);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = s.Id;
                }
            }
            return best >= 0 && ReleaseSensor(best);
        }

        /// <summary>Asks the round to unregister an obstacle (stage 1); handled in the simulation like any other input.</summary>
        public bool ReleaseObstacle(int installationId)
        {
            var current = context();
            var obstacle = current.Round?.Simulation?.Navigation.ObstacleById(installationId);
            if (obstacle == null || current.Round.Phase != RoundPhase.Playing)
                return false;
            forgetOutline(obstacle.Value.Position);
            inputs.Submit(
                HuntInput.Release(current.Source, installationId, current.Pose, Time.realtimeSinceStartupAsDouble)
            );
            return true;
        }

        /// <summary>PC: the obstacle nearest the player (X key).</summary>
        public bool ReleaseNearestObstacle()
        {
            var current = context();
            var nav = current.Round?.Simulation?.Navigation;
            if (nav == null)
                return false;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < nav.Obstacles.Count; i++)
            {
                float d = Vector2.Distance(nav.Obstacles[i], current.Pose.Ground);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = nav.ObstacleIds[i];
                }
            }
            return best >= 0 && ReleaseObstacle(best);
        }

        void Close()
        {
            Mode = ToolMode.None;
            HasPlacementPreview = PlacementValid = false;
            PlacementOutline = null;
            Feedback = null;
            outlineMeasured = false;
            outlineDepthTimestamp = double.NegativeInfinity;
            nextPlacementCheck = 0;
        }

        public void Reset()
        {
            inputs.Cancel(pendingRequest, "도구 초기화");
            generation++;
            pendingRequest = 0;
            Close();
            Requests = 0;
            log.Clear();
        }

        public void Tick()
        {
            if (context().Round?.Phase != RoundPhase.Playing)
            {
                if (Mode != ToolMode.None)
                    Reset();
                return;
            }
            RefreshPlacement();
        }

        public bool UseItem(string id)
        {
            var round = context().Round;
            if (Mode != ToolMode.Inventory || !CanDeliver || !round.TryUseItem(id))
                return false;
            Close();
            // Spent with nothing to show for it (a lure no monster heard): said once the bag has closed.
            string note = text().inventory.Note(round.Inventory.LastNote);
            if (note != null)
            {
                Feedback = note;
                FeedbackUntil = Time.realtimeSinceStartupAsDouble + 3;
            }
            try
            {
                ItemUsed?.Invoke(round, id);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            return true;
        }

        public void RefreshPlacement(bool force = false)
        {
            if (Mode != ToolMode.Placement || !CanDeliver)
            {
                HasPlacementPreview = PlacementValid = false;
                return;
            }
            if (RegistrationPending)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && now < nextPlacementCheck)
                return;
            nextPlacementCheck = now + .15;
            var current = context();
            HasPlacementPreview = PlacementValid = false;
            var ray = current.Camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var plane = new Plane(Vector3.up, current.Frame.Origin);
            if (!plane.Raycast(ray, out float distance) || distance > current.Range)
            {
                PlacementHint = string.Format(text().tools.aimWithin, current.Range);
                return;
            }
            PlacementPoint = current.Frame.GroundPoint(ray.GetPoint(distance));
            HasPlacementPreview = true;
            double timestamp = depthTimestamp();
            if (
                !outlineMeasured
                || timestamp != outlineDepthTimestamp
                || (PlacementPoint - outlinePoint).sqrMagnitude > .0025f
            )
            {
                PlacementOutline = measureOutline(PlacementPoint);
                outlineDepthTimestamp = timestamp;
                outlinePoint = PlacementPoint;
                outlineMeasured = true;
            }
            string issue = Issue(current.Round, PlacementPoint);
            PlacementValid = issue == null;
            PlacementHint =
                issue ?? (PlacementOutline != null ? text().tools.confirmOutline : text().tools.checkingOutline);
        }

        // The sentence for why the spot cannot take what is being installed, or null when it can.
        string Issue(HuntRound round, Vector2 point)
        {
            int number = 0;
            var reason =
                Installation == InstallationKind.Sensor
                    ? round.SensorPlacementReason(point, out number)
                    : round.Simulation.ObstaclePlacementReason(point);
            return reason == InputReason.None ? null : text().inputResult.Reason(reason, number);
        }

        public bool CorrectAtCentre()
        {
            if (Mode != ToolMode.Placement || !CanDeliver || RegistrationPending)
                return false;
            var current = context();
            if (HasPlacementPreview)
            {
                string issue = Issue(current.Round, PlacementPoint);
                PlacementValid = issue == null;
                if (issue != null)
                    PlacementHint = issue;
            }
            if (!HasPlacementPreview || !PlacementValid)
            {
                Manual(PlacementHint, "거부: " + PlacementHint);
                return false;
            }
            var kind =
                Installation == InstallationKind.Sensor
                    ? HuntInputKind.SensorRequested
                    : HuntInputKind.ObstacleRequested;
            var point = PlacementPoint;
            var outline = PlacementOutline;
            int version = generation;
            pendingRequest = inputs.SubmitTracked(
                new HuntInput(
                    kind,
                    HuntInputSource.TouchCorrection,
                    point,
                    current.Pose,
                    Time.realtimeSinceStartupAsDouble
                ),
                result =>
                {
                    if (version != generation || result.RequestId != pendingRequest)
                        return;
                    pendingRequest = 0;
                    if (result.Accepted)
                    {
                        if (outline != null)
                            rememberOutline(point, outline);
                        Close();
                    }
                    string message =
                        result.Outcome == InputOutcome.Cancelled ? text().tools.registrationCancelled
                        : result.Accepted && outline == null ? text().tools.registeredNoOutline
                        : text().inputResult.Reason(result.Reason, result.Number);
                    Manual(message, $"요청 #{result.RequestId}: {result.Outcome} · {result.Message}");
                }
            );
            Requests++;
            Manual(text().tools.confirming, $"요청 #{pendingRequest} ({point.x:F2}, {point.y:F2})");
            return true;
        }

        public int FindReleaseTarget(out bool sensor, out string name)
        {
            var current = context();
            sensor = false;
            name = null;
            if (current.Round?.Simulation == null || !current.Pose.Tracked)
                return -1;
            var camera = current.Camera;
            if (!camera)
                return -1;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var plane = new Plane(Vector3.up, current.Frame.Origin);
            if (!plane.Raycast(ray, out float distance) || distance > current.Range)
                return -1;
            var point = current.Frame.GroundPoint(ray.GetPoint(distance));
            float best = current.ObstacleRadius;
            int target = -1;
            var nav = current.Round.Simulation.Navigation;
            for (int i = 0; i < nav.Obstacles.Count; i++)
            {
                float d = Vector2.Distance(point, nav.Obstacles[i]);
                if (d > best)
                    continue;
                best = d;
                target = nav.ObstacleIds[i];
                name = string.Format(text().tools.obstacleNamed, target);
            }
            if (current.Round.Detection != null)
                foreach (var item in current.Round.Detection.Sensors)
                {
                    float d = Vector2.Distance(point, item.Position);
                    if (d > best)
                        continue;
                    best = d;
                    target = item.Id;
                    sensor = true;
                    name = string.Format(text().tools.sensorNamed, item.DisplayNumber);
                }
            return target;
        }

        void Manual(string feedback, string detail)
        {
            Feedback = Delivery = feedback;
            FeedbackUntil = Time.realtimeSinceStartupAsDouble + 3;
            log.Add(detail);
            if (log.Count > 6)
                log.RemoveAt(0);
            Debug.Log("[Installation] " + detail);
        }
    }
}
