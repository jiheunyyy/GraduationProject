using UnityEngine;
using UnityEngine.InputSystem;

namespace MoleHunt.TrackA
{
    [DefaultExecutionOrder(-100)]
    public sealed class DesktopExplorer : MonoBehaviour
    {
        public float speed = 2.3f;
        public float mouseSensitivity = 0.12f;
        public float floorHalfSize = 4.6f;
        float yaw;
        float pitch;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;
        public bool CapturedThisFrame { get; private set; }

        void Start()
        {
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
        }

        void Update()
        {
            CapturedThisFrame = false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                QuitGame();
                return;
            }
            if (keyboard == null || mouse == null) return;
            if (!Captured && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                CapturedThisFrame = true;
            }
            if (!Captured) return;
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -70, 75);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector2 input = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y).normalized;
            Vector3 position = transform.position + move * speed * Time.deltaTime;
            transform.position = new Vector3(Mathf.Clamp(position.x, -floorHalfSize, floorHalfSize), 1.6f,
                Mathf.Clamp(position.z, -floorHalfSize, floorHalfSize));
        }

        public void QuitGame()
        {
            Release();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnApplicationFocus(bool focus) { if (!focus) Release(); }
        void OnDisable() { Release(); }
        void Release() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
