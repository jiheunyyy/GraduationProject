using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    public sealed class DesktopInputAdapter : MonoBehaviour, IInputAdapter
    {
        public Camera playerCamera;
        GameSettings settings;
        internal float yaw,
            pitch;
        bool looking;
        public PlayerPose Pose { get; private set; }
        public Camera Camera => playerCamera;
        public bool Tracking => true;
        public HuntInputSource ButtonSource => HuntInputSource.Desktop;
        public string PlacementHint { get; private set; }

        public void Initialize(GameSettings configuration, BoardFrame frame)
        {
            settings = configuration;
            pitch = settings.desktopInitialPitch;
            playerCamera.transform.SetPositionAndRotation(
                frame.ToWorld(new Vector3(0, settings.desktopEyeHeight, -settings.desktopFloorSize.y * .5f - .4f)),
                frame.Rotation * Quaternion.Euler(pitch, 0, 0)
            );
            UpdatePose(frame);
        }

        public void Poll(BoardFrame frame, bool pointerOverHud, bool allowMovement = true)
        {
            if (!allowMovement)
            {
                ReleasePointer();
                UpdatePose(frame);
                return;
            }
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame && !pointerOverHud)
            {
                looking = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (
                mouse != null && mouse.rightButton.wasReleasedThisFrame
                || keyboard != null && keyboard.escapeKey.wasPressedThisFrame
            )
                ReleasePointer();
            if (looking && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * settings.mouseSensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * settings.mouseSensitivity, -75, 80);
            }
            var local = frame.ToLocal(playerCamera.transform.position);
            if (keyboard != null)
            {
                Vector2 axes = new Vector2(
                    (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)
                );
                local +=
                    Quaternion.Euler(0, yaw, 0)
                    * new Vector3(axes.x, 0, axes.y).normalized
                    * settings.desktopMoveSpeed
                    * Time.deltaTime;
            }
            float margin = settings.walkableDistance;
            local.x = Mathf.Clamp(
                local.x,
                -settings.desktopFloorSize.x * .5f - margin,
                settings.desktopFloorSize.x * .5f + margin
            );
            local.z = Mathf.Clamp(
                local.z,
                -settings.desktopFloorSize.y * .5f - margin,
                settings.desktopFloorSize.y * .5f + margin
            );
            local.y = settings.desktopEyeHeight;
            playerCamera.transform.SetPositionAndRotation(
                frame.ToWorld(local),
                frame.Rotation * Quaternion.Euler(pitch, yaw, 0)
            );
            UpdatePose(frame);
            // Left clicks go through TouchInputRouter (stage 4): UI first, then touchable objects, then the floor.
        }

        public void Submit(DesktopCommand command, BoardFrame frame, IHuntInputSink sink)
        {
            switch (command)
            {
                case DesktopCommand.Stomp:
                    Emit(HuntInputKind.Stomp, Pose.Ground, sink);
                    break;
                case DesktopCommand.Flash:
                    Emit(HuntInputKind.FlashRequested, Pose.Ground, sink);
                    break;
                case DesktopCommand.PlaceObstacle:
                    RequestObstacleAtCentre(frame, sink);
                    break;
                case DesktopCommand.PlaceSensor:
                    RequestSensorAtCentre(frame, sink);
                    break;
            }
        }

        /// <summary>A button of the shared screens: an obstacle is aimed at the screen centre, the rest act where the player stands.</summary>
        public bool Submit(HuntInputKind kind, BoardFrame frame, IHuntInputSink sink)
        {
            if (kind == HuntInputKind.ObstacleRequested)
                return RequestObstacleAtCentre(frame, sink);
            Emit(kind, Pose.Ground, sink);
            return true;
        }

        /// <summary>Right button held: the view turns with the mouse and clicks aim at the screen centre.</summary>
        public bool Looking => looking;

        public bool RequestObstacleFromScreen(Vector2 screen, BoardFrame frame, IHuntInputSink sink) =>
            RequestObstacle(playerCamera.ScreenPointToRay(screen), frame, sink);

        public bool RequestObstacleAtCentre(BoardFrame frame, IHuntInputSink sink)
        {
            UpdatePose(frame);
            return RequestObstacle(playerCamera.ViewportPointToRay(new Vector3(.5f, .5f)), frame, sink);
        }

        public bool RequestSensorAtCentre(BoardFrame frame, IHuntInputSink sink)
        {
            UpdatePose(frame);
            return RequestObstacle(
                playerCamera.ViewportPointToRay(new Vector3(.5f, .5f)),
                frame,
                sink,
                HuntInputKind.SensorRequested
            );
        }

        bool RequestObstacle(
            Ray ray,
            BoardFrame frame,
            IHuntInputSink sink,
            HuntInputKind kind = HuntInputKind.ObstacleRequested
        )
        {
            if (
                !new Plane(Vector3.up, frame.Origin).Raycast(ray, out float distance)
                || distance > settings.desktopReach
            )
            {
                PlacementHint = "물건을 놓을 가까운 바닥을 바라봐 주세요";
                return false;
            }
            PlacementHint = null;
            Emit(kind, frame.GroundPoint(ray.GetPoint(distance)), sink);
            return true;
        }

        void UpdatePose(BoardFrame frame) =>
            Pose = new PlayerPose(
                frame.ToLocal(playerCamera.transform.position),
                frame.LocalRotation(playerCamera.transform.rotation),
                true,
                playerCamera.projectionMatrix
            );

        void Emit(HuntInputKind kind, Vector2 point, IHuntInputSink sink) =>
            sink.Submit(new HuntInput(kind, HuntInputSource.Desktop, point, Pose, Time.realtimeSinceStartupAsDouble));

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                ReleasePointer();
        }

        void OnDisable() => ReleasePointer();

        public void ReleasePointer()
        {
            looking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
