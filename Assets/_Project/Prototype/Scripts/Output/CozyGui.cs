using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Soft, rounded phone UI (cream cards, chunky buttons with a darker underside, pastel accents).
    /// Portrait reference width is 720 units; heights follow the screen aspect. Textures are generated at runtime.
    /// </summary>
    public static class CozyGui
    {
        public static readonly Color Cream = new Color32(255, 248, 228, 245), CreamEdge = new Color32(232, 214, 172, 255);
        public static readonly Color Ink = new Color32(92, 65, 39, 255), InkSoft = new Color32(150, 120, 86, 255);
        public static readonly Color Leaf = new Color32(122, 196, 104, 255), LeafDark = new Color32(84, 150, 72, 255);
        public static readonly Color Sky = new Color32(140, 208, 240, 255), SkyDark = new Color32(92, 160, 200, 255);
        public static readonly Color Sun = new Color32(255, 214, 102, 255), SunDark = new Color32(222, 168, 52, 255);
        public static readonly Color Peach = new Color32(255, 178, 150, 255), PeachDark = new Color32(220, 128, 102, 255);
        public static readonly Color AlertRed = new Color32(232, 72, 64, 255);
        public static readonly Color Disabled = new Color32(222, 214, 196, 255), DisabledDark = new Color32(190, 180, 160, 255);
        static Font font;
        static Texture2D circle;
        static readonly Dictionary<int, GUIStyle> labels = new Dictionary<int, GUIStyle>();
        // Rounded styles for corner radii 4, 8, 16, 30: small bars keep their shape instead of stretching a big corner.
        static readonly int[] Radii = { 4, 8, 16, 30 };
        static GUIStyle[] roundedStyles;
        public const float ReferenceWidth = 720;
        public static float Scale { get; private set; } = 1;
        public static float Width { get; private set; }
        public static float Height { get; private set; }

        /// <summary>Sets the GUI matrix; returns the screen size in reference units (Width × Height).</summary>
        public static void Begin()
        {
            if (!font) font = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
            if (roundedStyles == null || !roundedStyles[0].normal.background)
            {
                roundedStyles = new GUIStyle[Radii.Length];
                for (int i = 0; i < Radii.Length; i++)
                    roundedStyles[i] = new GUIStyle { normal = { background = MakeRounded(Radii[i] * 2 + 8, Radii[i]) }, border = new RectOffset(Radii[i], Radii[i], Radii[i], Radii[i]) };
            }
            if (!circle) circle = MakeRounded(96, 48);
            // Portrait phones use the width; landscape/desktop keeps everything readable by the shorter side.
            Scale = Mathf.Max(.1f, Mathf.Min(Screen.width, Screen.height * .62f) / ReferenceWidth);
            Width = Screen.width / Scale; Height = Screen.height / Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
        }
        public static void End() { DrawMoles(); GUI.matrix = Matrix4x4.identity; }
        public static Vector2 ToGui(Vector2 screen) => new Vector2(screen.x / Scale, (Screen.height - screen.y) / Scale);

        // Anti-aliased rounded square, white, used tinted through GUI.color and 9-sliced.
        static Texture2D MakeRounded(int size, float radius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - (x + .5f), 0, x + .5f - (size - radius));
                float dy = Mathf.Max(radius - (y + .5f), 0, y + .5f - (size - radius));
                float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels); texture.Apply(false, true); return texture;
        }

        public static void Box(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            float limit = Mathf.Min(rect.width, rect.height) * .5f; int pick = 0;
            for (int i = 0; i < Radii.Length; i++) if (Radii[i] <= limit) pick = i;
            var previous = GUI.color; GUI.color = color; roundedStyles[pick].Draw(rect, false, false, false, false); GUI.color = previous;
        }
        public static void Circle(Rect rect, Color color)
        {
            var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, circle); GUI.color = previous;
        }
        /// <summary>Translucent cream panel for overlays that should not hide the camera view (debug).</summary>
        public static void Glass(Rect rect)
        {
            Box(rect, new Color(CreamEdge.r, CreamEdge.g, CreamEdge.b, .75f));
            Box(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6), new Color(1, .97f, .89f, .78f));
        }
        /// <summary>Cream card with a soft shadow and a warm edge.</summary>
        public static void Card(Rect rect)
        {
            Box(new Rect(rect.x, rect.y + 8, rect.width, rect.height), new Color(.35f, .25f, .12f, .18f));
            Box(rect, CreamEdge);
            Box(new Rect(rect.x + 5, rect.y + 5, rect.width - 10, rect.height - 10), Cream);
        }
        public static GUIStyle Style(int size, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false)
        {
            int key = size * 100 + (int)anchor * 2 + (bold ? 1 : 0);
            if (!labels.TryGetValue(key, out var style))
                labels[key] = style = new GUIStyle { font = font, fontSize = size, alignment = anchor, wordWrap = true, richText = true, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            return style;
        }
        public static void Text(Rect rect, string text, int size = 30, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false)
        {
            var style = Style(size, anchor, bold); style.normal.textColor = color ?? Ink;
            GUI.Label(rect, text, style);
        }
        /// <summary>Chunky rounded button with a darker underside; pressed buttons sink. Optional icon left of the label.</summary>
        public static bool Button(Rect rect, string label, Color face, Color shade, bool enabled = true, int size = 36, CozyIcon? icon = null)
        {
            bool clicked = Clickable(rect, enabled, out bool hot);
            if (!enabled) { face = Disabled; shade = DisabledDark; }
            float sink = hot ? 6 : 0;
            Box(new Rect(rect.x, rect.y + 8, rect.width, rect.height), shade);
            var top = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            Box(top, face);
            // Soft shine on the upper part, brown content on light faces (yellow, grey, sky) and white on the rest.
            Box(new Rect(rect.x + 12, top.y + 6, rect.width - 24, rect.height * .3f), new Color(1, 1, 1, .16f));
            Color content = !enabled ? InkSoft : face.grayscale > .72f ? Ink : Color.white;
            if (icon.HasValue && string.IsNullOrEmpty(label))
            { float s = rect.height * .56f; CozyIcons.Draw(new Rect(top.center.x - s * .5f, top.center.y - s * .5f, s, s), icon.Value, content); }
            else if (icon.HasValue)
            {
                float s = rect.height * .5f, textWidth = Style(size, TextAnchor.MiddleLeft, true).CalcSize(new GUIContent(label)).x;
                float start = top.center.x - (s + 10 + textWidth) * .5f;
                CozyIcons.Draw(new Rect(start, top.center.y - s * .5f, s, s), icon.Value, content);
                Text(new Rect(start + s + 10, top.y, textWidth + 4, top.height), label, size, content, TextAnchor.MiddleLeft, true);
            }
            else Text(top, label, size, content, TextAnchor.MiddleCenter, true);
            return clicked;
        }
        /// <summary>Round button holding one icon (tools, cancel, light…).</summary>
        public static bool IconButton(Rect rect, CozyIcon icon, Color face, Color shade, bool enabled = true)
        {
            bool clicked = Clickable(rect, enabled, out bool hot);
            if (!enabled) { face = Disabled; shade = DisabledDark; }
            float sink = hot ? 5 : 0;
            Circle(new Rect(rect.x, rect.y + 6, rect.width, rect.height), shade);
            var top = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            Circle(top, face);
            float s = rect.width * .56f;
            CozyIcons.Draw(new Rect(top.center.x - s * .5f, top.center.y - s * .5f, s, s), icon, !enabled ? InkSoft : face.grayscale > .72f ? Ink : Color.white);
            return clicked;
        }
        static bool Clickable(Rect rect, bool enabled, out bool hot)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            hot = enabled && GUIUtility.hotControl == id;
            if (!enabled) return false;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (rect.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); return rect.Contains(e.mousePosition); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) e.Use();
                    break;
            }
            return false;
        }
        /// <summary>Small rounded chip: icon + short value, centred together in the chip.</summary>
        public static void Chip(Rect rect, CozyIcon icon, string value)
        {
            Box(rect, new Color32(246, 234, 204, 255));
            float s = rect.height * .62f, gap = 8;
            var style = Style((int)(rect.height * .5f), TextAnchor.MiddleLeft, true);
            float textWidth = style.CalcSize(new GUIContent(value)).x;
            float start = rect.center.x - (s + gap + textWidth) * .5f;
            CozyIcons.Draw(new Rect(start, rect.center.y - s * .5f, s, s), icon, InkSoft);
            Text(new Rect(start + s + gap, rect.y, textWidth + 4, rect.height), value, (int)(rect.height * .5f), Ink, TextAnchor.MiddleLeft, true);
        }
        public static bool Primary(Rect rect, string label, bool enabled = true, CozyIcon? icon = null) => Button(rect, label, Leaf, LeafDark, enabled, 34, icon);
        public static bool Secondary(Rect rect, string label, bool enabled = true, CozyIcon? icon = null) => Button(rect, label, Sky, SkyDark, enabled, 26, icon);
        public static bool Warm(Rect rect, string label, bool enabled = true, CozyIcon? icon = null) => Button(rect, label, Sun, SunDark, enabled, 34, icon);

        /// <summary>One-row progress: icon, rounded bar, value text on the right.</summary>
        public static void Progress(Rect rect, CozyIcon icon, float value, string valueText, Color fill)
        {
            float s = rect.height;
            CozyIcons.Draw(new Rect(rect.x, rect.y, s, s), icon, InkSoft);
            float valueWidth = 120;
            var bar = new Rect(rect.x + s + 12, rect.center.y - 12, rect.width - s - 24 - valueWidth, 24);
            Box(bar, new Color32(236, 224, 196, 255));
            float v = Mathf.Clamp01(value);
            if (v > 0) Box(new Rect(bar.x, bar.y, Mathf.Max(24, bar.width * v), bar.height), v >= 1 ? Leaf : fill);
            Text(new Rect(rect.xMax - valueWidth, rect.y, valueWidth, rect.height), valueText, 24, v >= 1 ? LeafDark : InkSoft, TextAnchor.MiddleRight, true);
        }
        /// <summary>Compact step dots: done steps green with a tick, current step yellow, names under the dots.</summary>
        public static void Steps(Rect rect, string[] names, int current)
        {
            float w = rect.width / names.Length, d = 40;
            for (int i = 0; i < names.Length; i++)
            {
                var c = new Rect(rect.x + i * w + w * .5f - d * .5f, rect.y, d, d);
                if (i < names.Length - 1) Box(new Rect(c.xMax + 6, c.center.y - 3, w - d - 12, 6), i < current ? Leaf : CreamEdge);
                Circle(c, i < current ? Leaf : i == current ? Sun : Disabled);
                if (i < current) CozyIcons.Draw(new Rect(c.x + 8, c.y + 8, d - 16, d - 16), CozyIcon.Check, Color.white);
                else Text(c, (i + 1).ToString(), 22, i == current ? Ink : InkSoft, TextAnchor.MiddleCenter, true);
                Text(new Rect(rect.x + i * w, c.yMax + 2, w, 30), names[i], 20, i == current ? Ink : InkSoft, TextAnchor.UpperCenter, i == current);
            }
        }
        static readonly List<Rect> moles = new List<Rect>();
        /// <summary>
        /// The game's mole model at a fixed size: the body fills `rect`, arms may reach past it.
        /// Drawn at End(), above every other element of this UI.
        /// </summary>
        public static void Mole(Rect rect) { if (Event.current.type == EventType.Repaint) moles.Add(rect); }
        static void DrawMoles()
        {
            var portrait = MolePortrait.Instance;
            if (portrait && portrait.Texture)
                foreach (var rect in moles)
                {
                    float s = rect.width * MolePortrait.Spread;
                    GUI.DrawTexture(new Rect(rect.center.x - s * .5f, rect.center.y - s * .5f, s, s), portrait.Use(), ScaleMode.ScaleToFit, true);
                }
            moles.Clear();
        }
    }
}
