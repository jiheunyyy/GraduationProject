using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>The player's installations (sensors, obstacles) and the developer's checks.</summary>
    public sealed partial class HuntSession
    {
        public void BeginInstallation(InstallationKind kind) => Tools.BeginPlacement(kind);

        /// <summary>Removes a sensor by id (phone card / PC V key); handled by the round like any other input.</summary>
        public bool ReleaseSensor(int id)
        {
            var sensor = Round?.Detection?.Find(id);
            if (sensor == null || Round.Phase != RoundPhase.Playing)
                return false;
            if (Depth)
                Depth.ForgetOutline(sensor.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(
                HuntInput.ReleaseSensor(
                    Desktop ? HuntInputSource.Desktop : HuntInputSource.PhoneButton,
                    id,
                    pose,
                    Time.realtimeSinceStartupAsDouble
                )
            );
            return true;
        }

        public bool ReleaseNearestSensor()
        {
            if (Round?.Detection == null)
                return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            foreach (var s in Round.Detection.Sensors)
            {
                float d = Vector2.Distance(s.Position, pose.Ground);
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
            var obstacle = Simulation?.Navigation.ObstacleById(installationId);
            if (obstacle == null || Round.Phase != RoundPhase.Playing)
                return false;
            if (Depth)
                Depth.ForgetOutline(obstacle.Value.Position);
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            Inputs.Submit(
                HuntInput.Release(
                    Desktop ? HuntInputSource.Desktop : HuntInputSource.PhoneButton,
                    installationId,
                    pose,
                    Time.realtimeSinceStartupAsDouble
                )
            );
            return true;
        }

        /// <summary>PC: the obstacle nearest the player (X key).</summary>
        public bool ReleaseNearestObstacle()
        {
            if (Simulation == null)
                return false;
            var pose = Desktop ? desktopInput.Pose : arInput.Pose;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            var nav = Simulation.Navigation;
            for (int i = 0; i < nav.Obstacles.Count; i++)
            {
                float d = Vector2.Distance(nav.Obstacles[i], pose.Ground);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = nav.ObstacleIds[i];
                }
            }
            return best >= 0 && ReleaseObstacle(best);
        }

        public void ToggleDebug() => boardView.SetDebug(!boardView.DebugVisible);

        /// <summary>
        /// Debug: what the floor under the crosshair was recognised as. While scanning this is the live camera
        /// probe; once a board exists it is the stored cell the screen centre points at.
        /// </summary>
        public bool TryCrosshairFloor(out Color color, out FloorMaterial material)
        {
            color = Color.clear;
            material = FloorMaterial.Earth;
            if (!Desktop && Simulation == null && FloorScanner.HasProbe)
            {
                color = FloorScanner.ProbeColor;
                material = FloorScanner.ProbeMaterial;
                return true;
            }
            if (Grid == null)
                return false;
            var camera = Desktop ? desktopInput.playerCamera : arInput.playerCamera;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            if (!new Plane(Vector3.up, boardRoot.position).Raycast(ray, out float distance))
                return false;
            var point = Frame.GroundPoint(ray.GetPoint(distance));
            int index = Grid.Index(point);
            if (index < 0 || !Grid[index].Observed)
                return false;
            color = Grid[index].Color;
            material = Grid.MaterialAt(point);
            return true;
        }

        public void TestHaptics(FloorMaterial material)
        {
            Pauses.Set(PauseReason.HapticTest, true);
            DiscardInputs("진동 시험");
            audioOutput.StopMovement();
            Haptics.Test(material);
        }
    }
}
