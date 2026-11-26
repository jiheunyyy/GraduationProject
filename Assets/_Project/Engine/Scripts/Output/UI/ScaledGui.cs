using UnityEngine;

namespace ArHunt
{
    /// <summary>Resolution-independent HUD with a bundled Korean font for desktop and Android.</summary>
    public static class ScaledGui
    {
        static Font koreanFont;

        public static string OnOff(bool value) => value ? "켜짐" : "꺼짐";

        public static float Begin(float referenceWidth, float referenceHeight)
        {
            if (!koreanFont)
                koreanFont = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
            if (koreanFont)
                GUI.skin.font = koreanFont;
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
            GUI.Label(
                rect,
                text,
                new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    wordWrap = true,
                    normal = { textColor = color ?? Color.white },
                }
            );
        }

        public static void End()
        {
            GUI.matrix = Matrix4x4.identity;
        }
    }
}
