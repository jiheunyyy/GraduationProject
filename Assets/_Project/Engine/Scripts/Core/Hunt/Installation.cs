using UnityEngine;

namespace ArHunt.Core
{
    /// <summary>
    /// Something the player placed in the real world and registered (expansion plan stage 1): an obstacle, which
    /// shapes the mole's routes, or (stage 4) a detection sensor, which never does. Ids are unique for the life of the
    /// navigation they belong to and never reused, so a removed-and-replaced installation is a different one.
    /// </summary>
    public enum InstallationKind
    {
        Obstacle,
        Sensor,
    }

    public readonly struct Installation
    {
        public readonly int Id;
        public readonly InstallationKind Kind;
        public readonly Vector2 Position;

        public Installation(int id, InstallationKind kind, Vector2 position)
        {
            Id = id;
            Kind = kind;
            Position = position;
        }

        public override string ToString() => $"{Kind} #{Id} @ ({Position.x:F2}, {Position.y:F2})";
    }
}
