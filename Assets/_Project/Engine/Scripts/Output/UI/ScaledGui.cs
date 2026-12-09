using UnityEngine;

namespace ArHunt
{
    /// <summary>Resolution-independent HUD with a bundled Korean font for desktop and Android.</summary>
    public static class ScaledGui
    {
        // The dark face of the test screens' panels.
        static readonly Color PanelFace = new Color(0.025f, 0.045f, 0.065f, 0.94f);

        /// <summary>The space every ScaledGui screen is laid out in; the real screen's tighter side sets the scale.</summary>
        public const float ReferenceWidth = 1000,
            ReferenceHeight = 700;

        /// <summary>A test screen's button in its top right corner that changes the screen: the one against the edge,
        /// or one <paramref name="fromRight"/> places to its left.</summary>
        public static Rect TabButton(float width, int fromRight = 0) =>
            new Rect(width - (152 + 132 * fromRight), 23, 120, 38);

        /// <summary>Real pixels per unit of the reference space on the current screen.</summary>
        public static float Scale => Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);

        static Font koreanFont;

        public static string OnOff(bool value) => value ? "켜짐" : "꺼짐";

        public static float Begin()
        {
            if (!koreanFont)
                koreanFont = Resources.Load<Font>(EngineResources.NumberFont);
            if (koreanFont)
                GUI.skin.font = koreanFont;
            float scale = Scale;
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
            GUI.color = PanelFace;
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
