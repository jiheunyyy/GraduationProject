using System;
using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>Metres in a horizontal board frame. AR translation/yaw never changes game distances.</summary>
    public readonly struct BoardFrame
    {
        public readonly Vector3 Origin;
        public readonly Quaternion Rotation;

        public BoardFrame(Vector3 origin, float yawDegrees)
        {
            Origin = origin;
            Rotation = Quaternion.Euler(0, yawDegrees, 0);
        }

        public Vector3 ToWorld(Vector3 boardPoint) => Origin + Rotation * boardPoint;

        public Vector3 ToLocal(Vector3 worldPoint) => Quaternion.Inverse(Rotation) * (worldPoint - Origin);

        public Vector3 ToWorld(Vector2 groundPoint, float height = 0) =>
            ToWorld(new Vector3(groundPoint.x, height, groundPoint.y));

        public Vector2 GroundPoint(Vector3 worldPoint)
        {
            Vector3 local = ToLocal(worldPoint);
            return new Vector2(local.x, local.z);
        }

        public Quaternion LocalRotation(Quaternion worldRotation) => Quaternion.Inverse(Rotation) * worldRotation;
    }
}
