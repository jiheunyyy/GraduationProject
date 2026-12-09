using UnityEngine;

namespace ArHunt
{
    // The PC stand-in: how the player moves and looks without a phone, and the floor it lays out in place of a scan.
    public sealed partial class GameSettings
    {
        [Header("PC 조작 / 확인 화면")]
        public float desktopMoveSpeed = 1.5f;
        public float desktopEyeHeight = 1.2f;

        [Range(-75, 80)]
        public float desktopInitialPitch = 15;
        public float mouseSensitivity = 0.12f;
        public float desktopReach = 7;
        public Vector2 desktopFloorSize = new Vector2(6, 6);
        public bool desktopMaterialZones = true;
    }
}
