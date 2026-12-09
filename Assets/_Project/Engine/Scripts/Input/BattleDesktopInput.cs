using ArHunt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArHunt
{
    public static class BattleDesktopInput
    {
        public static void Poll(BossBattleController controller, float sensitivity)
        {
            var k = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * sensitivity;
                var angles = controller.Camera.transform.eulerAngles;
                float pitch = Mathf.DeltaAngle(0, angles.x);
                controller.Camera.transform.rotation = Quaternion.Euler(
                    Mathf.Clamp(pitch - delta.y, -75, 75),
                    angles.y + delta.x,
                    0
                );
            }
            if (k == null)
                return;
            if (k.digit1Key.wasPressedThisFrame)
                controller.Recognize(HandSign.Scissors);
            if (k.digit2Key.wasPressedThisFrame)
                controller.Recognize(HandSign.Rock);
            if (k.digit3Key.wasPressedThisFrame)
                controller.Recognize(HandSign.Paper);
            if (k.spaceKey.wasPressedThisFrame)
                controller.Attack();
        }
    }
}
