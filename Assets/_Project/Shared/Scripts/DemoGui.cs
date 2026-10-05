using UnityEngine;

namespace MoleHunt.Shared
{
    /// <summary>Small, resolution-independent prototype HUD; English labels avoid device font dependencies.</summary>
    public static class DemoGui
    {
        public static float Begin(float referenceWidth, float referenceHeight)
        {
            float scale = Mathf.Min(Screen.width / referenceWidth, Screen.height / referenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.skin.label.fontSize = 18;
            GUI.skin.button.fontSize = 18;
            GUI.skin.box.fontSize = 18;
            GUI.contentColor = Color.white;
            return scale;
        }

        public static void Panel(Rect rect)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.025f, 0.045f, 0.065f, 0.94f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Label(Rect rect, string text, int size = 18, Color? color = null)
        {
            GUI.Label(rect, text, new GUIStyle(GUI.skin.label)
            {
                fontSize = size, wordWrap = true,
                normal = { textColor = color ?? Color.white }
            });
        }

        public static void End() { GUI.matrix = Matrix4x4.identity; }
    }
}
