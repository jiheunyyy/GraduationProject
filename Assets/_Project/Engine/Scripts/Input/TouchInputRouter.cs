using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The one place a tap or left click ends up (plan stage 4): ① blocked by UI? ② hit a touchable object?
    /// ③ PC floor click = obstacle request ④ nothing. Runs its OnGUI after every HUD (it takes the deepest GUI
    /// depth, so input reaches it last), so a MouseDown that is still unused with no hot control, outside every
    /// registered UI area, is a world tap.
    /// State changes happen only in the MouseDown event; Layout/Repaint passes change nothing.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class TouchInputRouter : MonoBehaviour
    {
        public const int ObjectLayer = 8;
        HuntSession app;
        public string LastTap { get; private set; } = "아직 탭 없음";
        public int WorldTaps { get; private set; }
        double lastObjectTap = double.NegativeInfinity;
        int lastObjectIndex = -1;

        public void Initialize(HuntSession owner)
        {
            app = owner;
        }

        /// <summary>Pure gate: every condition a world tap needs (stage 4 list).</summary>
        public static bool WorldTapAllowed(
            bool opening,
            bool settingsOpen,
            bool diagnosticsOpen,
            bool paused,
            bool placingObstacle,
            RoundPhase phase,
            bool ready
        ) =>
            !opening
            && !settingsOpen
            && !diagnosticsOpen
            && !paused
            && !placingObstacle
            && phase == RoundPhase.Playing
            && ready;

        /// <summary>IMGUI mouse positions are top-left; Camera.ScreenPointToRay wants bottom-left.</summary>
        public static Vector2 ToScreenPoint(Vector2 guiMousePosition, float screenHeight) =>
            new Vector2(guiMousePosition.x, screenHeight - guiMousePosition.y);

        void OnGUI()
        {
            // Behind every HUD: input events reach the deepest script last. The script execution order alone does
            // not keep it there - a HUD that is switched off and on again (every return from the menu or a battle)
            // is queued after this router, which then took a press on a HUD button for a tap on the floor.
            GUI.depth = 1000;
            var e = Event.current;
            if (!app || e == null || e.type != EventType.MouseDown || e.button != 0)
                return;
            if (app.FlowHud && app.FlowHud.RecordsOpen)
            {
                LastTap = "기록 화면";
                return;
            }
            if (GUIUtility.hotControl != 0)
                return; // a button owns this pointer
            if (CozyGui.Covers(e.mousePosition))
            {
                LastTap = "UI 영역";
                return;
            }
            if (app.Desktop && app.hud && app.hud.enabled && app.hud.PointerOverPanel)
            {
                LastTap = "PC 패널";
                return;
            }
            if (
                !WorldTapAllowed(
                    app.Opening,
                    app.FlowHud && app.FlowHud.SettingsOpen,
                    app.DiagnosticsOpen,
                    app.GameplayPaused,
                    app.Tools.Mode == ToolMode.Placement,
                    app.Round?.Phase ?? RoundPhase.Ready,
                    app.Ready
                )
            )
            {
                LastTap = "월드 탭 조건 아님";
                return;
            }
            var camera = app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
            if (!camera)
                return;
            // PC look mode (right button held) aims with the screen centre, as the obstacle click did before.
            Vector2 screen =
                app.Desktop && app.desktopInput.Looking
                    ? new Vector2(Screen.width * .5f, Screen.height * .5f)
                    : ToScreenPoint(e.mousePosition, Screen.height);
            var ray = camera.ScreenPointToRay(screen);
            WorldTaps++;
            if (Physics.Raycast(ray, out var hit, 50f, 1 << ObjectLayer))
            {
                var handle = hit.collider.GetComponentInParent<InteractiveObjectHandle>();
                if (handle)
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (handle.Index == lastObjectIndex && now - lastObjectTap < app.settings.objectRetapSeconds)
                    {
                        LastTap = "재탭 무시";
                        e.Use();
                        return;
                    }
                    lastObjectIndex = handle.Index;
                    lastObjectTap = now;
                    LastTap = app.TouchObject(handle.Index, screen);
                    e.Use();
                    return;
                }
            }
            if (app.Desktop)
            {
                LastTap = app.desktopInput.RequestObstacleFromScreen(screen, app.Frame, app.Inputs)
                    ? "바닥 클릭: 물건 등록 요청"
                    : "바닥 클릭: 범위 밖";
                e.Use();
                return;
            }
            LastTap = "빈 곳 탭";
        }
    }

    /// <summary>Marks a touchable object's collider hierarchy with its index in the layout.</summary>
    public sealed class InteractiveObjectHandle : MonoBehaviour
    {
        public int Index;
    }
}
